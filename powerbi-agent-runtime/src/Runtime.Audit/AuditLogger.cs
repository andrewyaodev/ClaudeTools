using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PowerBIAgent.Runtime.Audit;

/// <summary>
/// Default implementation of IAuditLogger writing JSONL files to .agent/audits/.
/// </summary>
public class AuditLogger : IAuditLogger
{
    private readonly ConcurrentBag<AuditEvent> _events = new();
    private readonly string? _baseDir;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>Creates an AuditLogger with optional base directory override.</summary>
    public AuditLogger(string? baseDir = null)
    {
        _baseDir = baseDir;
    }

    /// <inheritdoc />
    public async Task LogAsync(AuditEvent auditEvent)
    {
        _events.Add(auditEvent);

        // Write to JSONL file if we know where to write
        var dir = ResolveAuditDir(auditEvent);
        if (dir != null)
        {
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"{auditEvent.Timestamp:yyyy-MM-dd}.jsonl");
            var line = JsonSerializer.Serialize(auditEvent, JsonOpts);
            await File.AppendAllTextAsync(file, line + "\n");
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditEvent>> ExportAuditBundleAsync(string sessionId)
    {
        var events = _events
            .Where(e => e.SessionId == sessionId)
            .OrderBy(e => e.Timestamp)
            .ToList();
        return Task.FromResult<IReadOnlyList<AuditEvent>>(events);
    }

    private string? ResolveAuditDir(AuditEvent evt)
    {
        if (_baseDir != null)
            return Path.Combine(_baseDir, ".agent", "audits");

        // Use explicit ProjectPath if set (preferred for non-session events)
        if (!string.IsNullOrEmpty(evt.ProjectPath) && Directory.Exists(evt.ProjectPath))
            return Path.Combine(evt.ProjectPath, ".agent", "audits");

        // Fallback: derive from target if it's a directory path
        if (!string.IsNullOrEmpty(evt.Target) && Directory.Exists(evt.Target))
            return Path.Combine(evt.Target, ".agent", "audits");

        return null;
    }
}
