using System.Collections.Concurrent;
using PowerBIAgent.Runtime.Audit;
using PowerBIAgent.Runtime.Config;
using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.Core;

/// <summary>
/// Manages session lifecycle, locking, backup, and rollback.
/// </summary>
public class SessionManager : ISessionManager
{
    private readonly IProjectScanner _scanner;
    private readonly IAuditLogger _auditLogger;
    private readonly IConfigReader _configReader;
    private readonly ConcurrentDictionary<string, Session> _sessions = new();
    private readonly ConcurrentDictionary<string, string> _projectLocks = new(); // projectPath → sessionId

    /// <summary>Creates a new SessionManager.</summary>
    public SessionManager(IProjectScanner scanner, IAuditLogger auditLogger, IConfigReader configReader)
    {
        _scanner = scanner;
        _auditLogger = auditLogger;
        _configReader = configReader;
    }

    /// <inheritdoc />
    public async Task<Session> CreateSessionAsync(string projectPath)
    {
        var normalizedPath = Path.GetFullPath(projectPath);
        var sessionId = $"sess-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6]}";

        // If a session already exists for this project, auto-close it first
        if (!_projectLocks.TryAdd(normalizedPath, sessionId))
        {
            if (_projectLocks.TryGetValue(normalizedPath, out var existingSessionId))
            {
                await CloseSessionAsync(existingSessionId);
            }
            // Retry after closing the stale session
            if (!_projectLocks.TryAdd(normalizedPath, sessionId))
            {
                throw new AgentException("PBI-PROJ-003",
                    $"A session is already active for project: {normalizedPath}");
            }
        }

        try
        {
            // Write lock file (remove stale lock file from previous server instance if present)
            var agentDir = Path.Combine(normalizedPath, ".agent");
            Directory.CreateDirectory(agentDir);
            var lockFilePath = Path.Combine(agentDir, "session.lock");
            if (File.Exists(lockFilePath))
                File.Delete(lockFilePath);
            await File.WriteAllTextAsync(lockFilePath, sessionId);

            // Scan project
            var manifest = await _scanner.ScanAsync(normalizedPath);

            // Create session directory
            var sessionDir = Path.Combine(agentDir, "sessions", sessionId);
            Directory.CreateDirectory(sessionDir);

            var session = new Session
            {
                SessionId = sessionId,
                ProjectPath = normalizedPath,
                State = SessionState.Active,
                Manifest = manifest,
                CreatedAt = DateTime.UtcNow,
                LastActivity = DateTime.UtcNow
            };

            _sessions[sessionId] = session;

            // Audit log
            await _auditLogger.LogAsync(new AuditEvent
            {
                Actor = "system",
                Action = "session.create",
                Target = normalizedPath,
                Outcome = "success",
                SessionId = sessionId,
                RiskLevel = "low"
            });

            return session;
        }
        catch
        {
            _projectLocks.TryRemove(normalizedPath, out _);
            throw;
        }
    }

    /// <inheritdoc />
    public Task<Session?> GetSessionAsync(string sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
            return Task.FromResult<Session?>(null);

        // Enforce session timeout
        var timeoutMinutes = _configReader.GetSessionTimeoutMinutes();
        if ((DateTime.UtcNow - session.LastActivity).TotalMinutes > timeoutMinutes)
        {
            // Auto-close timed-out session
            _sessions.TryRemove(sessionId, out _);
            _projectLocks.TryRemove(session.ProjectPath, out _);
            session.State = SessionState.Closed;
            return Task.FromResult<Session?>(null);
        }

        session.LastActivity = DateTime.UtcNow;
        return Task.FromResult<Session?>(session);
    }

    /// <inheritdoc />
    public async Task<string> CreateBackupAsync(string sessionId)
    {
        var session = await GetSessionOrThrowAsync(sessionId);
        var backupId = $"backup-{DateTime.UtcNow:yyyyMMddHHmmss}";
        var backupDir = Path.Combine(session.ProjectPath, ".agent", "sessions", sessionId, backupId);
        Directory.CreateDirectory(backupDir);

        // Copy all project files (excluding .agent directory)
        CopyDirectory(session.ProjectPath, backupDir, excludeDirs: new[] { ".agent" });

        session.LastActivity = DateTime.UtcNow;
        return backupId;
    }

    /// <inheritdoc />
    public async Task RollbackAsync(string sessionId, string backupId)
    {
        var session = await GetSessionOrThrowAsync(sessionId);
        var backupDir = Path.Combine(session.ProjectPath, ".agent", "sessions", sessionId, backupId);

        if (!Directory.Exists(backupDir))
        {
            throw new AgentException("PBI-SESS-001",
                $"Backup not found: {backupId}");
        }

        // Remove files in project that don't exist in backup (newly created files)
        CleanNewFiles(session.ProjectPath, backupDir, excludeDirs: new[] { ".agent" });

        // Restore files from backup (excluding .agent directory)
        CopyDirectory(backupDir, session.ProjectPath, excludeDirs: new[] { ".agent" });
        session.LastActivity = DateTime.UtcNow;
    }

    /// <inheritdoc />
    public async Task CloseSessionAsync(string sessionId)
    {
        if (!_sessions.TryRemove(sessionId, out var session))
        {
            return;
        }

        session.State = SessionState.Closed;

        // Remove lock
        _projectLocks.TryRemove(session.ProjectPath, out _);

        // Remove lock file
        var lockFilePath = Path.Combine(session.ProjectPath, ".agent", "session.lock");
        if (File.Exists(lockFilePath))
        {
            File.Delete(lockFilePath);
        }

        // Audit log
        await _auditLogger.LogAsync(new AuditEvent
        {
            Actor = "system",
            Action = "session.close",
            Target = session.ProjectPath,
            Outcome = "success",
            SessionId = sessionId,
            RiskLevel = "low"
        });
    }

    private Task<Session> GetSessionOrThrowAsync(string sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            throw new AgentException("PBI-SESS-002",
                $"Session not found: {sessionId}");
        }
        return Task.FromResult(session);
    }

    private static void CopyDirectory(string source, string destination, string[]? excludeDirs = null)
    {
        foreach (var dir in Directory.GetDirectories(source))
        {
            var dirName = Path.GetFileName(dir);
            if (excludeDirs != null && excludeDirs.Contains(dirName))
                continue;

            var destDir = Path.Combine(destination, dirName);
            Directory.CreateDirectory(destDir);
            CopyDirectory(dir, destDir, excludeDirs);
        }

        foreach (var file in Directory.GetFiles(source))
        {
            var destFile = Path.Combine(destination, Path.GetFileName(file));
            File.Copy(file, destFile, overwrite: true);
        }
    }

    /// <summary>Removes files and directories in current that don't exist in backup (newly created since backup).</summary>
    private static void CleanNewFiles(string current, string backup, string[]? excludeDirs = null)
    {
        foreach (var file in Directory.GetFiles(current))
        {
            var fileName = Path.GetFileName(file);
            var backupFile = Path.Combine(backup, fileName);
            if (!File.Exists(backupFile))
                File.Delete(file);
        }

        foreach (var dir in Directory.GetDirectories(current))
        {
            var dirName = Path.GetFileName(dir);
            if (excludeDirs != null && excludeDirs.Contains(dirName))
                continue;

            var backupSubDir = Path.Combine(backup, dirName);
            if (!Directory.Exists(backupSubDir))
            {
                Directory.Delete(dir, recursive: true);
            }
            else
            {
                CleanNewFiles(dir, backupSubDir, excludeDirs);
            }
        }
    }
}
