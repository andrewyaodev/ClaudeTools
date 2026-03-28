using PowerBIAgent.Runtime.Audit;
using PowerBIAgent.Runtime.Config;
using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.ProjectModel;
using Xunit;

namespace PowerBIAgent.Tests.Unit;

public class SessionManagerTests : IDisposable
{
    private readonly SessionManager _sessionManager;
    private readonly string _testDir;

    public SessionManagerTests()
    {
        _sessionManager = new SessionManager(
            new ProjectScanner(),
            new AuditLoggerStub(),
            new ConfigReader());

        // Copy simple-sales to a temp directory for testing
        _testDir = Path.Combine(Path.GetTempPath(), $"pbi-test-{Guid.NewGuid():N}");
        var samplesDir = GetSamplesPath("simple-sales");
        CopyDirectory(samplesDir, _testDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    [Fact]
    public async Task CreateSession_StateIsActive_LockFileExists()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);

        Assert.Equal(SessionState.Active, session.State);
        Assert.NotEmpty(session.SessionId);
        Assert.NotNull(session.Manifest);
        Assert.True(File.Exists(Path.Combine(_testDir, ".agent", "session.lock")));
    }

    [Fact]
    public async Task CreateBackup_BackupDirectoryExists()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);
        var backupId = await _sessionManager.CreateBackupAsync(session.SessionId);

        var backupDir = Path.Combine(_testDir, ".agent", "sessions", session.SessionId, backupId);
        Assert.True(Directory.Exists(backupDir));
        // Verify a known file was copied
        Assert.True(File.Exists(Path.Combine(backupDir, "SalesAnalytics.pbip")));
    }

    [Fact]
    public async Task Rollback_RestoresOriginalContent()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);
        var backupId = await _sessionManager.CreateBackupAsync(session.SessionId);

        // Modify a file
        var salesTmdl = Path.Combine(_testDir, "SalesAnalytics.SemanticModel", "definition", "tables", "Sales.tmdl");
        var originalContent = await File.ReadAllTextAsync(salesTmdl);
        await File.WriteAllTextAsync(salesTmdl, "MODIFIED CONTENT");

        // Rollback
        await _sessionManager.RollbackAsync(session.SessionId, backupId);

        var restoredContent = await File.ReadAllTextAsync(salesTmdl);
        Assert.Equal(originalContent, restoredContent);
    }

    [Fact]
    public async Task Close_LockFileRemoved()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);
        await _sessionManager.CloseSessionAsync(session.SessionId);

        Assert.False(File.Exists(Path.Combine(_testDir, ".agent", "session.lock")));
    }

    [Fact]
    public async Task ConcurrentSession_AutoClosesStaleAndReopens()
    {
        var firstSession = await _sessionManager.CreateSessionAsync(_testDir);
        var secondSession = await _sessionManager.CreateSessionAsync(_testDir);

        // First session should be closed, second should be active
        Assert.NotEqual(firstSession.SessionId, secondSession.SessionId);
        Assert.Equal(SessionState.Active, secondSession.State);
        Assert.Equal(SessionState.Closed, firstSession.State);
        Assert.True(File.Exists(Path.Combine(_testDir, ".agent", "session.lock")));
    }

    private static string GetSamplesPath(string sample)
    {
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
        {
            dir = Directory.GetParent(dir)?.FullName;
        }
        return Path.Combine(dir!, "powerbi-agent-samples", sample);
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var dir in Directory.GetDirectories(source))
        {
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
        }
        foreach (var file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }
    }

    /// <summary>Stub audit logger for testing.</summary>
    private class AuditLoggerStub : IAuditLogger
    {
        public Task LogAsync(AuditEvent auditEvent) => Task.CompletedTask;
        public Task<IReadOnlyList<AuditEvent>> ExportAuditBundleAsync(string sessionId)
            => Task.FromResult<IReadOnlyList<AuditEvent>>(Array.Empty<AuditEvent>());
    }
}
