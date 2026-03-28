using System.Text.Json;
using PowerBIAgent.Runtime.Audit;
using PowerBIAgent.Runtime.Config;
using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.PBIR;
using PowerBIAgent.Runtime.ProjectModel;
using PowerBIAgent.Runtime.TMDL;
using PowerBIAgent.Runtime.Validation;
using Xunit;

namespace PowerBIAgent.Tests.Integration;

/// <summary>
/// Tests for host-level behaviors: session readOnly, dryRun,
/// post-write validation gate, rollback, and audit persistence.
/// </summary>
public class HostBehaviorTests : IDisposable
{
    private readonly string _testDir;
    private readonly SessionManager _sessionManager;
    private readonly TmdlEngine _tmdlEngine;
    private readonly PbirEngine _pbirEngine;
    private readonly ValidationOrchestrator _validator;
    private readonly PatchSetApplier _applier;
    private readonly ProjectScanner _scanner;
    private readonly AuditLogger _auditLogger;

    public HostBehaviorTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"pbi-host-{Guid.NewGuid():N}");
        CopyDirectory(GetSamplesPath("simple-sales"), _testDir);

        _auditLogger = new AuditLogger(_testDir);
        _sessionManager = new SessionManager(
            new ProjectScanner(), _auditLogger, new ConfigReader());
        _tmdlEngine = new TmdlEngine();
        _pbirEngine = new PbirEngine();
        _validator = new ValidationOrchestrator(_sessionManager);
        _applier = new PatchSetApplier();
        _scanner = new ProjectScanner();
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    // ── Session-level readOnly ──

    [Fact]
    public async Task SessionReadOnly_IsStoredOnSession()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);
        Assert.False(session.ReadOnly);

        session.ReadOnly = true;
        var retrieved = await _sessionManager.GetSessionAsync(session.SessionId);
        Assert.True(retrieved!.ReadOnly);

        await _sessionManager.CloseSessionAsync(session.SessionId);
    }

    // ── dryRun ──

    [Fact]
    public async Task DryRun_CreateMeasure_DoesNotWriteToDisk()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);

        // Generate patchset without applying to disk (simulates dryRun path)
        var patchSet = await _tmdlEngine.CreateMeasureAsync(_testDir, "Sales", new MeasureDefinition
        {
            Name = "DryRunMeasure",
            Expression = "SUM(Sales[Revenue])",
            FormatString = "#,##0"
        }, applyToDisk: false);

        Assert.Single(patchSet.TargetFiles);
        Assert.Equal("tmdl-engine", patchSet.GeneratedBy);

        // Verify the measure was NOT written to disk
        var salesFile = Path.Combine(_testDir, "SalesAnalytics.SemanticModel", "definition", "tables", "Sales.tmdl");
        var content = await File.ReadAllTextAsync(salesFile);
        Assert.DoesNotContain("DryRunMeasure", content);

        await _sessionManager.CloseSessionAsync(session.SessionId);
    }

    [Fact]
    public async Task DryRun_GeneratePage_DoesNotWriteToDisk()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);

        var patchSet = await _pbirEngine.GeneratePageAsync(_testDir, "DryRunPage", "dashboard",
            new List<VisualSpec>
            {
                new VisualSpec { Type = "card", Title = "Test Card" }
            }, applyToDisk: false);

        Assert.NotEmpty(patchSet.TargetFiles);

        // Verify the page was NOT written to disk
        var pagesDir = Path.Combine(_testDir, "SalesAnalytics.Report", "definition", "pages");
        var pageDirs = Directory.GetDirectories(pagesDir);
        Assert.DoesNotContain(pageDirs, d =>
        {
            var pageJson = Path.Combine(d, "page.json");
            if (!File.Exists(pageJson)) return false;
            return File.ReadAllText(pageJson).Contains("DryRunPage");
        });

        await _sessionManager.CloseSessionAsync(session.SessionId);
    }

    // ── Post-write validation gate ──

    [Fact]
    public async Task ValidationGate_ValidMeasure_AppliedSuccessfully()
    {
        // Simulate the host's apply→validate flow for a valid measure
        var patchSet = await _tmdlEngine.CreateMeasureAsync(_testDir, "Sales", new MeasureDefinition
        {
            Name = "Avg Revenue",
            Expression = "AVERAGE(Sales[Revenue])",
            FormatString = "#,##0.00"
        }, applyToDisk: false);

        // Apply to disk
        await _applier.ApplyAsync(_testDir, patchSet);

        // Re-scan and validate post-mutation state
        var updatedManifest = await _scanner.ScanAsync(_testDir);
        var validationResult = _validator.ValidateProject(updatedManifest, "standard");

        Assert.True(validationResult.Passed,
            $"Validation failed: {string.Join(", ", validationResult.Issues.Select(i => $"{i.RuleId}: {i.Message}"))}");

        // Verify measure is on disk
        var salesFile = Path.Combine(_testDir, "SalesAnalytics.SemanticModel", "definition", "tables", "Sales.tmdl");
        var content = await File.ReadAllTextAsync(salesFile);
        Assert.Contains("measure 'Avg Revenue'", content);
    }

    [Fact]
    public async Task ValidationGate_InvalidContent_RolledBack()
    {
        // Create a patchset that writes invalid TMDL (missing expression)
        var salesFile = Path.Combine(_testDir, "SalesAnalytics.SemanticModel", "definition", "tables", "Sales.tmdl");
        var originalContent = await File.ReadAllTextAsync(salesFile);

        var badPatchSet = new PatchSet
        {
            GeneratedBy = "test",
            TargetFiles = new List<TargetFile>
            {
                new TargetFile
                {
                    RelativePath = Path.Combine("SalesAnalytics.SemanticModel", "definition", "tables", "Sales.tmdl"),
                    Action = "modify",
                    ContentBefore = originalContent,
                    ContentAfter = "this is not valid TMDL content at all {"
                }
            }
        };

        // Apply the bad patch
        await _applier.ApplyAsync(_testDir, badPatchSet);

        // Verify the bad content is on disk
        var afterApply = await File.ReadAllTextAsync(salesFile);
        Assert.Equal("this is not valid TMDL content at all {", afterApply);

        // Re-scan and validate — should fail
        var updatedManifest = await _scanner.ScanAsync(_testDir);
        var validationResult = _validator.ValidateProject(updatedManifest, "standard");
        Assert.False(validationResult.Passed);

        // Rollback
        await _applier.RollbackAsync(_testDir, badPatchSet);

        // Verify original content is restored
        var afterRollback = await File.ReadAllTextAsync(salesFile);
        Assert.Equal(originalContent, afterRollback);
    }

    // ── PatchSet rollback ──

    [Fact]
    public async Task Rollback_CreateAction_DeletesCreatedFile()
    {
        var newFilePath = Path.Combine("SalesAnalytics.Report", "definition", "pages", "test-rollback", "page.json");
        var patchSet = new PatchSet
        {
            GeneratedBy = "test",
            TargetFiles = new List<TargetFile>
            {
                new TargetFile
                {
                    RelativePath = newFilePath,
                    Action = "create",
                    ContentBefore = "",
                    ContentAfter = "{\"name\": \"test\"}"
                }
            }
        };

        // Apply — file should exist
        await _applier.ApplyAsync(_testDir, patchSet);
        Assert.True(File.Exists(Path.Combine(_testDir, newFilePath)));

        // Rollback — file should be gone
        await _applier.RollbackAsync(_testDir, patchSet);
        Assert.False(File.Exists(Path.Combine(_testDir, newFilePath)));
    }

    [Fact]
    public async Task Rollback_ModifyAction_RestoresOriginalContent()
    {
        var salesFile = Path.Combine("SalesAnalytics.SemanticModel", "definition", "tables", "Sales.tmdl");
        var originalContent = await File.ReadAllTextAsync(Path.Combine(_testDir, salesFile));

        var patchSet = new PatchSet
        {
            GeneratedBy = "test",
            TargetFiles = new List<TargetFile>
            {
                new TargetFile
                {
                    RelativePath = salesFile,
                    Action = "modify",
                    ContentBefore = originalContent,
                    ContentAfter = originalContent + "\n\tmeasure 'Test' = 1"
                }
            }
        };

        await _applier.ApplyAsync(_testDir, patchSet);
        var modified = await File.ReadAllTextAsync(Path.Combine(_testDir, salesFile));
        Assert.Contains("measure 'Test'", modified);

        await _applier.RollbackAsync(_testDir, patchSet);
        var restored = await File.ReadAllTextAsync(Path.Combine(_testDir, salesFile));
        Assert.Equal(originalContent, restored);
    }

    // ── Audit persistence via ProjectPath ──

    [Fact]
    public async Task AuditPersistence_WritesJsonlToProjectDir()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);

        await _auditLogger.LogAsync(new AuditEvent
        {
            Actor = "agent",
            Action = "test.auditPersistence",
            Target = "Sales.TestMeasure",
            Outcome = "success",
            SessionId = session.SessionId,
            ProjectPath = _testDir,
            RiskLevel = "low"
        });

        // Verify JSONL file exists in .agent/audits/
        var auditsDir = Path.Combine(_testDir, ".agent", "audits");
        Assert.True(Directory.Exists(auditsDir), "Audits directory should exist");

        var jsonlFiles = Directory.GetFiles(auditsDir, "*.jsonl");
        Assert.NotEmpty(jsonlFiles);

        var lastLine = (await File.ReadAllLinesAsync(jsonlFiles[0])).Last();
        var parsed = JsonSerializer.Deserialize<JsonElement>(lastLine);
        Assert.Equal("test.auditPersistence", parsed.GetProperty("action").GetString());
        Assert.Equal("success", parsed.GetProperty("outcome").GetString());

        await _sessionManager.CloseSessionAsync(session.SessionId);
    }

    [Fact]
    public async Task AuditPersistence_SessionCreateEventWritten()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);

        // SessionManager logs a session.create event with ProjectPath
        var bundle = await _auditLogger.ExportAuditBundleAsync(session.SessionId);
        Assert.Contains(bundle, e => e.Action == "session.create");

        // Verify it's also on disk
        var auditsDir = Path.Combine(_testDir, ".agent", "audits");
        Assert.True(Directory.Exists(auditsDir));

        var jsonlFiles = Directory.GetFiles(auditsDir, "*.jsonl");
        Assert.NotEmpty(jsonlFiles);

        var lines = await File.ReadAllLinesAsync(jsonlFiles[0]);
        Assert.Contains(lines, l => l.Contains("session.create"));

        await _sessionManager.CloseSessionAsync(session.SessionId);
    }

    // ── Helpers ──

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
