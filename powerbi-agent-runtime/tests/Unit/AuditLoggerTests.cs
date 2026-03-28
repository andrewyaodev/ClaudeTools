using System.Text.Json;
using PowerBIAgent.Runtime.Audit;
using PowerBIAgent.Runtime.Config;
using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.ProjectModel;
using Xunit;

namespace PowerBIAgent.Tests.Unit;

public class AuditLoggerTests : IDisposable
{
    private readonly string _testDir;

    public AuditLoggerTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"pbi-audit-{Guid.NewGuid():N}");
        CopyDirectory(GetSamplesPath("simple-sales"), _testDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    [Fact]
    public async Task LogAsync_WritesJsonlFile()
    {
        var logger = new AuditLogger(_testDir);
        var evt = new AuditEvent
        {
            Actor = "agent",
            Action = "test.action",
            Target = _testDir,
            Outcome = "success",
            SessionId = "sess-test-001"
        };

        await logger.LogAsync(evt);

        var auditDir = Path.Combine(_testDir, ".agent", "audits");
        Assert.True(Directory.Exists(auditDir));

        var files = Directory.GetFiles(auditDir, "*.jsonl");
        Assert.Single(files);

        var line = File.ReadAllLines(files[0])[0];
        var parsed = JsonSerializer.Deserialize<JsonElement>(line);
        Assert.Equal("test.action", parsed.GetProperty("action").GetString());
        Assert.Equal("success", parsed.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task AuditEventMatchesContractSchema()
    {
        var logger = new AuditLogger(_testDir);
        var evt = new AuditEvent
        {
            Actor = "user",
            Action = "session.create",
            Target = _testDir,
            Outcome = "success",
            SessionId = "sess-test-002",
            RiskLevel = "low",
            DurationMs = 150,
            Details = new Dictionary<string, object> { ["format"] = "PBIR" }
        };

        await logger.LogAsync(evt);

        var files = Directory.GetFiles(Path.Combine(_testDir, ".agent", "audits"), "*.jsonl");
        var line = File.ReadAllLines(files[0])[0];
        var parsed = JsonSerializer.Deserialize<JsonElement>(line);

        // Verify all required fields present
        Assert.True(parsed.TryGetProperty("eventId", out _));
        Assert.True(parsed.TryGetProperty("timestamp", out _));
        Assert.Equal("user", parsed.GetProperty("actor").GetString());
        Assert.Equal("session.create", parsed.GetProperty("action").GetString());
        Assert.Equal("success", parsed.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task ExportAuditBundle_ReturnsCorrectEventsForSession()
    {
        var logger = new AuditLogger(_testDir);

        await logger.LogAsync(new AuditEvent { SessionId = "sess-A", Action = "a1", Target = _testDir });
        await logger.LogAsync(new AuditEvent { SessionId = "sess-B", Action = "b1", Target = _testDir });
        await logger.LogAsync(new AuditEvent { SessionId = "sess-A", Action = "a2", Target = _testDir });

        var bundle = await logger.ExportAuditBundleAsync("sess-A");
        Assert.Equal(2, bundle.Count);
        Assert.All(bundle, e => Assert.Equal("sess-A", e.SessionId));
    }

    [Fact]
    public async Task CreateSession_GeneratesAuditEvent()
    {
        var logger = new AuditLogger(_testDir);
        var sessionManager = new SessionManager(
            new ProjectScanner(), logger, new ConfigReader());

        var session = await sessionManager.CreateSessionAsync(_testDir);

        var bundle = await logger.ExportAuditBundleAsync(session.SessionId);
        Assert.Single(bundle);
        Assert.Equal("session.create", bundle[0].Action);
        Assert.Equal("success", bundle[0].Outcome);
    }

    private static string GetSamplesPath(string sample)
    {
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
            dir = Directory.GetParent(dir)?.FullName;
        return Path.Combine(dir!, "powerbi-agent-samples", sample);
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var dir in Directory.GetDirectories(source))
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
    }
}
