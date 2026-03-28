using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.Core;

/// <summary>
/// Manages session lifecycle including locking, backup, and rollback.
/// </summary>
public interface ISessionManager
{
    /// <summary>Creates a new session for the given project path.</summary>
    Task<Session> CreateSessionAsync(string projectPath);

    /// <summary>Gets an existing session by ID.</summary>
    Task<Session?> GetSessionAsync(string sessionId);

    /// <summary>Creates a backup of the current project state.</summary>
    Task<string> CreateBackupAsync(string sessionId);

    /// <summary>Rolls back to a previous backup.</summary>
    Task RollbackAsync(string sessionId, string backupId);

    /// <summary>Closes a session and releases its lock.</summary>
    Task CloseSessionAsync(string sessionId);
}

/// <summary>
/// Represents an active agent session.
/// </summary>
public class Session
{
    /// <summary>Unique session identifier.</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Path to the project root.</summary>
    public string ProjectPath { get; set; } = string.Empty;

    /// <summary>Current session state.</summary>
    public SessionState State { get; set; } = SessionState.Created;

    /// <summary>The project manifest loaded at session creation.</summary>
    public ProjectManifest? Manifest { get; set; }

    /// <summary>When the session was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Last activity timestamp.</summary>
    public DateTime LastActivity { get; set; } = DateTime.UtcNow;

    /// <summary>Whether this session was opened in read-only mode.</summary>
    public bool ReadOnly { get; set; }
}

/// <summary>
/// Session lifecycle states.
/// </summary>
public enum SessionState
{
    /// <summary>Session created but not yet active.</summary>
    Created,
    /// <summary>Session is active and accepting operations.</summary>
    Active,
    /// <summary>Session is running validation.</summary>
    Validating,
    /// <summary>Session is publishing.</summary>
    Publishing,
    /// <summary>Session has been closed normally.</summary>
    Closed,
    /// <summary>Session has failed.</summary>
    Failed
}
