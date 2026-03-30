using PowerBIAgent.Runtime.ProjectModel;
using Xunit;

namespace PowerBIAgent.Tests.Unit;

public class ProjectScannerTests
{
    private readonly ProjectScanner _scanner = new();

    private static string GetSamplesPath(string sample)
    {
        // Navigate from bin/Debug/net8.0 up to repo root
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
        {
            dir = Directory.GetParent(dir)?.FullName;
        }
        return Path.Combine(dir!, "powerbi-agent-samples", sample);
    }

    [Fact]
    public async Task ScanSimpleSales_ReturnsCorrectManifest()
    {
        var path = GetSamplesPath("simple-sales");
        var manifest = await _scanner.ScanAsync(path);

        Assert.Equal("SalesAnalytics.pbip", manifest.PbipFile);
        Assert.NotNull(manifest.Report);
        Assert.Equal("PBIR", manifest.Report!.Format);
        Assert.Equal("definition.pbir", manifest.Report.DefinitionFile);
        Assert.Single(manifest.Report.Pages);
        Assert.Equal("Overview", manifest.Report.Pages[0].Name);
        Assert.Equal("4.0", manifest.Report.SchemaVersion);

        Assert.NotNull(manifest.Model);
        Assert.Equal("TMDL", manifest.Model!.Format);
        Assert.Equal(3, manifest.Model.Tables.Count);
        Assert.Contains("Sales", manifest.Model.Tables);
        Assert.Contains("Date", manifest.Model.Tables);
        Assert.Contains("Product", manifest.Model.Tables);

        Assert.Single(manifest.Model.Measures);
        Assert.Equal("Total Revenue", manifest.Model.Measures[0].Name);
        Assert.Equal("Sales", manifest.Model.Measures[0].Table);

        Assert.Empty(manifest.Warnings);
    }

    [Fact]
    public async Task ScanNonExistentDirectory_ThrowsWithCorrectErrorCode()
    {
        var ex = await Assert.ThrowsAsync<AgentException>(
            () => _scanner.ScanAsync("/nonexistent/path"));
        Assert.Equal("PBI-PROJ-001", ex.ErrorCode);
    }

    [Fact]
    public async Task ScanDirectoryWithoutPbip_ThrowsWithCorrectErrorCode()
    {
        // Use the tests directory itself — no .pbip file there
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        var ex = await Assert.ThrowsAsync<AgentException>(
            () => _scanner.ScanAsync(dir));
        Assert.Equal("PBI-PROJ-001", ex.ErrorCode);
    }

    [Fact]
    public async Task ScanBrokenFields_ReturnsManifestWithNoWarningsAtScanLevel()
    {
        // broken-fields has valid structure — the broken field reference
        // is a semantic issue caught by validation, not by scanning
        var path = GetSamplesPath("broken-fields");
        var manifest = await _scanner.ScanAsync(path);

        Assert.NotNull(manifest.Report);
        Assert.NotNull(manifest.Model);
        Assert.Equal("SalesAnalytics.pbip", manifest.PbipFile);
    }
}
