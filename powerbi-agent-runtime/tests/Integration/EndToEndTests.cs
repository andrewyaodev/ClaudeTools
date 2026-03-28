using PowerBIAgent.Runtime.Audit;
using PowerBIAgent.Runtime.Config;
using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.PBIR;
using PowerBIAgent.Runtime.ProjectModel;
using PowerBIAgent.Runtime.TMDL;
using PowerBIAgent.Runtime.Validation;
using Xunit;

namespace PowerBIAgent.Tests.Integration;

public class EndToEndTests : IDisposable
{
    private readonly string _testDir;
    private readonly SessionManager _sessionManager;
    private readonly TmdlEngine _tmdlEngine;
    private readonly PbirEngine _pbirEngine;
    private readonly ValidationOrchestrator _validator;
    private readonly AuditLogger _auditLogger;

    public EndToEndTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"pbi-e2e-{Guid.NewGuid():N}");
        CopyDirectory(GetSamplesPath("simple-sales"), _testDir);

        _auditLogger = new AuditLogger(_testDir);
        _sessionManager = new SessionManager(
            new ProjectScanner(), _auditLogger, new ConfigReader());
        _tmdlEngine = new TmdlEngine();
        _pbirEngine = new PbirEngine();
        _validator = new ValidationOrchestrator(_sessionManager);
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    [Fact]
    public async Task FullChain_OpenDescribeCreateMeasureValidateClose()
    {
        // 1. Open project
        var session = await _sessionManager.CreateSessionAsync(_testDir);
        Assert.Equal(SessionState.Active, session.State);
        Assert.NotNull(session.Manifest);

        // 2. Describe model
        var modelSummary = await _tmdlEngine.DescribeModelAsync(session.Manifest!);
        Assert.Equal(3, modelSummary.Tables.Count);
        Assert.Contains(modelSummary.Tables, t => t.Name == "Sales");
        var salesTable = modelSummary.Tables.First(t => t.Name == "Sales");
        Assert.Single(salesTable.Measures);
        Assert.Equal("Total Revenue", salesTable.Measures[0].Name);

        // 3. Create a "YoY Growth" measure
        var patchSet = await _tmdlEngine.CreateMeasureAsync(_testDir, "Sales", new MeasureDefinition
        {
            Name = "YoY Growth",
            Expression = "DIVIDE([Total Revenue] - CALCULATE([Total Revenue], SAMEPERIODLASTYEAR(Date[Date])), CALCULATE([Total Revenue], SAMEPERIODLASTYEAR(Date[Date])))",
            FormatString = "0.00%"
        });

        Assert.Single(patchSet.TargetFiles);
        Assert.Equal("tmdl-engine", patchSet.GeneratedBy);

        // 4. Verify the TMDL file on disk
        var salesFile = Path.Combine(_testDir, "SalesAnalytics.SemanticModel", "definition", "tables", "Sales.tmdl");
        var tmdlContent = await File.ReadAllTextAsync(salesFile);
        Assert.Contains("measure 'YoY Growth'", tmdlContent);
        Assert.Contains("lineageTag: msr-", tmdlContent);
        Assert.Contains("formatString: 0.00%", tmdlContent);

        // 5. Validate with standard profile — should pass
        var validationResult = _validator.ValidateProject(session.Manifest!, "standard");
        // Re-scan to pick up the new measure
        var updatedManifest = await new ProjectScanner().ScanAsync(_testDir);
        validationResult = _validator.ValidateProject(updatedManifest, "standard");
        Assert.True(validationResult.Passed,
            $"Validation failed: {string.Join(", ", validationResult.Issues.Select(i => $"{i.RuleId}: {i.Message}"))}");

        // 6. Verify audit log contains events
        var auditBundle = await _auditLogger.ExportAuditBundleAsync(session.SessionId);
        Assert.Contains(auditBundle, e => e.Action == "session.create");

        // 7. Close session
        await _sessionManager.CloseSessionAsync(session.SessionId);
        var closed = await _sessionManager.GetSessionAsync(session.SessionId);
        Assert.Null(closed);
    }

    [Fact]
    public async Task ErrorScenario_DuplicateMeasure()
    {
        var session = await _sessionManager.CreateSessionAsync(_testDir);

        var ex = await Assert.ThrowsAsync<AgentException>(
            () => _tmdlEngine.CreateMeasureAsync(_testDir, "Sales", new MeasureDefinition
            {
                Name = "Total Revenue",
                Expression = "SUM(Sales[Revenue])"
            }));

        Assert.Equal("PBI-TMDL-002", ex.ErrorCode);
        await _sessionManager.CloseSessionAsync(session.SessionId);
    }

    [Fact]
    public async Task ErrorScenario_NonExistentProject()
    {
        var ex = await Assert.ThrowsAsync<AgentException>(
            () => _sessionManager.CreateSessionAsync("/nonexistent/project/path"));

        Assert.Equal("PBI-PROJ-001", ex.ErrorCode);
    }

    [Fact]
    public async Task AiUsage_CreatePageWith3Charts_ValidateAndSave()
    {
        // Setup: copy ai-usage sample to temp dir
        var aiTestDir = Path.Combine(Path.GetTempPath(), $"pbi-e2e-ai-{Guid.NewGuid():N}");
        CopyDirectory(GetSamplesPath("ai-usage"), aiTestDir);

        try
        {
            var scanner = new ProjectScanner();
            var manifest = await scanner.ScanAsync(aiTestDir);
            var pbirEngine = new PbirEngine();
            var validator = new ValidationOrchestrator(null!);

            // 1. Describe existing report
            var reportBefore = await pbirEngine.DescribeReportAsync(manifest);
            var pageCountBefore = reportBefore.Pages.Count;

            // 2. Generate a new page with 3 charts
            var visuals = new List<VisualSpec>
            {
                new()
                {
                    Type = "card",
                    Title = "Revenue Won",
                    Fields = new() { ["value"] = "Opportunities.Revenue Won" }
                },
                new()
                {
                    Type = "clusteredBarChart",
                    Title = "Revenue by Product Category",
                    Fields = new()
                    {
                        ["category"] = "Products.Product category",
                        ["value"] = "Opportunities.Revenue Won"
                    }
                },
                new()
                {
                    Type = "lineChart",
                    Title = "Forecast vs Goal",
                    Fields = new()
                    {
                        ["axis"] = "Owners.Sales owner",
                        ["value"] = "Opportunities.Forecast"
                    }
                }
            };

            var patchSet = await pbirEngine.GeneratePageAsync(
                aiTestDir, "AI Summary Dashboard", "dashboard", visuals);

            // 3. Verify patchSet: 1 page.json + 3 visual.json files
            Assert.Equal(4, patchSet.TargetFiles.Count);
            Assert.Equal("pbir-engine", patchSet.GeneratedBy);
            Assert.All(patchSet.TargetFiles, f => Assert.Equal("create", f.Action));

            // 4. Verify generated visuals are PBIR-conformant
            foreach (var tf in patchSet.TargetFiles.Where(f => f.RelativePath.Contains("visual.json")))
            {
                var json = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(tf.ContentAfter);
                // Must have PBIR visual.visualType
                Assert.True(json.TryGetProperty("visual", out var vizProp), "Missing 'visual' property");
                Assert.True(vizProp.TryGetProperty("visualType", out _), "Missing 'visual.visualType'");
                // Must have position
                Assert.True(json.TryGetProperty("position", out _), "Missing 'position'");
            }

            // 5. Re-scan and validate the entire project (standard profile)
            var updatedManifest = await scanner.ScanAsync(aiTestDir);
            var validationResult = validator.ValidateProject(updatedManifest, "standard");

            Assert.True(validationResult.Passed,
                $"Validation failed with {validationResult.Issues.Count(i => i.Severity == "error")} errors: " +
                string.Join("; ", validationResult.Issues
                    .Where(i => i.Severity == "error")
                    .Take(10)
                    .Select(i => $"{i.RuleId}: {i.Message} ({i.File})")));

            // 6. Verify the new page exists on disk
            var reportAfter = await pbirEngine.DescribeReportAsync(updatedManifest);
            Assert.Equal(pageCountBefore + 1, reportAfter.Pages.Count);

            var newPage = reportAfter.Pages.FirstOrDefault(p => p.Name == "AI Summary Dashboard");
            Assert.NotNull(newPage);
            Assert.Equal(3, newPage!.Visuals.Count);

            // 7. Verify visual types are correct
            Assert.Contains(newPage.Visuals, v => v.Type == "card");
            Assert.Contains(newPage.Visuals, v => v.Type == "clusteredBarChart");
            Assert.Contains(newPage.Visuals, v => v.Type == "lineChart");
        }
        finally
        {
            try { Directory.Delete(aiTestDir, recursive: true); } catch { }
        }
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
