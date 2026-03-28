using PowerBIAgent.Runtime.ProjectModel;
using PowerBIAgent.Runtime.Validation;
using Xunit;

namespace PowerBIAgent.Tests.Unit;

public class ValidationOrchestratorTests
{
    private readonly ValidationOrchestrator _orchestrator;

    public ValidationOrchestratorTests()
    {
        // Use the direct validation method that doesn't need sessions
        _orchestrator = new ValidationOrchestrator(null!);
    }

    [Fact]
    public void ValidateSimpleSales_Passes()
    {
        var manifest = new ProjectScanner().ScanAsync(GetSamplesPath("simple-sales")).Result;
        var result = _orchestrator.ValidateProject(manifest, "standard");

        Assert.True(result.Passed);
        Assert.Empty(result.Issues.Where(i => i.Severity == "error"));
    }

    [Fact]
    public void ValidateBrokenFields_FailsWithFieldReferenceError()
    {
        var manifest = new ProjectScanner().ScanAsync(GetSamplesPath("broken-fields")).Result;
        var result = _orchestrator.ValidateProject(manifest, "standard");

        Assert.False(result.Passed);
        Assert.Contains(result.Issues,
            i => i.RuleId == "PBI-VALD-002" && i.Message.Contains("NonExistent"));
    }

    [Fact]
    public void ValidateAfterCreatingValidMeasure_Passes()
    {
        var testDir = Path.Combine(Path.GetTempPath(), $"pbi-val-{Guid.NewGuid():N}");
        CopyDirectory(GetSamplesPath("simple-sales"), testDir);

        try
        {
            // Create a valid measure
            var engine = new Runtime.TMDL.TmdlEngine();
            engine.CreateMeasureAsync(testDir, "Sales", new Runtime.TMDL.MeasureDefinition
            {
                Name = "Average Revenue",
                Expression = "AVERAGE(Sales[Revenue])"
            }).Wait();

            var manifest = new ProjectScanner().ScanAsync(testDir).Result;
            var result = _orchestrator.ValidateProject(manifest, "standard");

            Assert.True(result.Passed);
        }
        finally
        {
            try { Directory.Delete(testDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ValidateWithQuickProfile_SchemaOnly()
    {
        // broken-fields has a semantic error but no schema error
        var manifest = new ProjectScanner().ScanAsync(GetSamplesPath("broken-fields")).Result;
        var result = _orchestrator.ValidateProject(manifest, "quick");

        // Quick only does schema validation — the broken field reference is a semantic issue
        Assert.True(result.Passed);
    }

    private static string GetSamplesPath(string sample)
    {
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
            dir = Directory.GetParent(dir)?.FullName;
        return Path.Combine(dir!, "powerbi-agent-samples", sample);
    }

    [Fact]
    public void ValidatePbirVisualWithoutTopLevelType_Passes()
    {
        // Simulates a Desktop-authored PBIR visual that has visual.visualType but no top-level type
        var testDir = Path.Combine(Path.GetTempPath(), $"pbi-val-pbir-{Guid.NewGuid():N}");
        CopyDirectory(GetSamplesPath("simple-sales"), testDir);

        try
        {
            var manifest = new ProjectScanner().ScanAsync(testDir).Result;
            var result = _orchestrator.ValidateProject(manifest, "standard");

            // Sample visuals now use pure PBIR format (no top-level type) — must pass
            Assert.True(result.Passed, $"Validation failed with {result.Issues.Count} issues: " +
                string.Join("; ", result.Issues.Select(i => $"{i.RuleId}: {i.Message}")));
            Assert.DoesNotContain(result.Issues, i => i.RuleId == "PBI-VALD-004");
        }
        finally
        {
            try { Directory.Delete(testDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ValidateAiUsageSample_DesktopAuthored_Passes()
    {
        // Real Desktop-authored PBIR project with ~80+ visuals, mobile.json files, no SemanticModel
        var manifest = new ProjectScanner().ScanAsync(GetSamplesPath("ai-usage")).Result;
        var result = _orchestrator.ValidateProject(manifest, "standard");

        Assert.True(result.Passed, $"Validation failed with {result.Issues.Count} issues: " +
            string.Join("; ", result.Issues.Take(10).Select(i => $"{i.RuleId}: {i.Message} ({i.File})")));
        Assert.DoesNotContain(result.Issues, i => i.RuleId == "PBI-VALD-004");
    }

    [Fact]
    public void ValidatePbirVisualMissingBothTypeFormats_Fails()
    {
        // A visual with neither top-level type nor visual.visualType should fail
        var testDir = Path.Combine(Path.GetTempPath(), $"pbi-val-notype-{Guid.NewGuid():N}");
        CopyDirectory(GetSamplesPath("simple-sales"), testDir);

        try
        {
            // Overwrite the visual with a JSON that has position but no type at all
            var visualDirs = Directory.GetDirectories(
                Path.Combine(testDir, "SalesAnalytics.Report", "definition", "pages", "page-001", "visuals"));
            var visualFile = Path.Combine(visualDirs[0], "visual.json");
            File.WriteAllText(visualFile, "{\"position\": {\"x\": 0, \"y\": 0, \"width\": 100, \"height\": 100}}");

            var manifest = new ProjectScanner().ScanAsync(testDir).Result;
            var result = _orchestrator.ValidateProject(manifest, "quick");

            Assert.False(result.Passed);
            Assert.Contains(result.Issues, i => i.RuleId == "PBI-VALD-004");
        }
        finally
        {
            try { Directory.Delete(testDir, recursive: true); } catch { }
        }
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
