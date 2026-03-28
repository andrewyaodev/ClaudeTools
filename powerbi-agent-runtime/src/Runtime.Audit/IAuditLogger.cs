namespace PowerBIAgent.Runtime.Audit;

/// <summary>
/// Logs structured audit events for all agent operations.
/// </summary>
public interface IAuditLogger
{
    /// <summary>Logs a single audit event.</summary>
    Task LogAsync(AuditEvent auditEvent);

    /// <summary>Exports all audit events for a session as a bundle.</summary>
    Task<IReadOnlyList<AuditEvent>> ExportAuditBundleAsync(string sessionId);
}

/// <summary>
/// A single audit event recording an action taken by the Power BI Agent.
/// </summary>
public class AuditEvent
{
    /// <summary>Unique event identifier.</summary>
    public string EventId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>UTC timestamp of the event.</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>Who performed the action: user, agent, system, or hook.</summary>
    public string Actor { get; set; } = "system";

    /// <summary>The action performed.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>The target of the action.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>Outcome: success, failure, rolled_back, blocked, or skipped.</summary>
    public string Outcome { get; set; } = "success";

    /// <summary>Associated session identifier.</summary>
    public string? SessionId { get; set; }

    /// <summary>Associated task identifier.</summary>
    public string? TaskId { get; set; }

    /// <summary>Risk level: low, medium, or high.</summary>
    public string? RiskLevel { get; set; }

    /// <summary>Structured error code if applicable.</summary>
    public string? ErrorCode { get; set; }

    /// <summary>Duration in milliseconds.</summary>
    public int? DurationMs { get; set; }

    /// <summary>Additional details.</summary>
    public Dictionary<string, object>? Details { get; set; }

    /// <summary>Project path for audit directory resolution. Not serialized to JSONL.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ProjectPath { get; set; }
}
