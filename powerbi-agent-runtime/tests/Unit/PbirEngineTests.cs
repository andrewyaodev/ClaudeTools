using System.Text.Json;
using PowerBIAgent.Runtime.PBIR;
using PowerBIAgent.Runtime.ProjectModel;
using Xunit;

namespace PowerBIAgent.Tests.Unit;

public class PbirEngineTests : IDisposable
{
    private readonly PbirEngine _engine = new();
    private readonly string _testDir;
    private readonly ProjectManifest _manifest;

    public PbirEngineTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"pbi-pbir-{Guid.NewGuid():N}");
        CopyDirectory(GetSamplesPath("simple-sales"), _testDir);

        var scanner = new ProjectScanner();
        _manifest = scanner.ScanAsync(_testDir).Result;
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    [Fact]
    public async Task DescribeReport_CorrectPageAndVisualCount()
    {
        var summary = await _engine.DescribeReportAsync(_manifest);

        Assert.Equal("PBIR", summary.Format);
        Assert.Single(summary.Pages);
        Assert.Equal("Overview", summary.Pages[0].Name);
        Assert.Single(summary.Pages[0].Visuals);
        Assert.Equal("clusteredBarChart", summary.Pages[0].Visuals[0].Type);
        Assert.Equal("Corporate Blue", summary.ThemeName);
    }

    [Fact]
    public async Task DescribeReport_ReadsPbirVisualType()
    {
        // The sample visuals use PBIR format (visual.visualType) — reader must extract type correctly
        var summary = await _engine.DescribeReportAsync(_manifest);
        var visual = summary.Pages[0].Visuals[0];

        Assert.Equal("clusteredBarChart", visual.Type);
        Assert.NotEmpty(visual.FieldBindings);
        Assert.Contains("Category", visual.FieldBindings.Keys);
    }

    [Fact]
    public async Task GeneratePage_DashboardLayout_NoOverlaps()
    {
        var visuals = new List<VisualSpec>
        {
            new() { Type = "card", Title = "Revenue", Fields = new() { ["value"] = "Sales.TotalRevenue" } },
            new() { Type = "card", Title = "Orders", Fields = new() { ["value"] = "Sales.OrderCount" } },
            new() { Type = "clusteredBarChart", Title = "By Category", Fields = new() { ["category"] = "Product.Category", ["value"] = "Sales.Revenue" } },
            new() { Type = "lineChart", Title = "Trend", Fields = new() { ["axis"] = "Date.Month", ["value"] = "Sales.Revenue" } }
        };

        var patchSet = await _engine.GeneratePageAsync(_testDir, "Dashboard", "dashboard", visuals);

        // 1 page.json + 4 visual JSONs
        Assert.Equal(5, patchSet.TargetFiles.Count);
        Assert.Equal("pbir-engine", patchSet.GeneratedBy);

        // All files are create actions
        Assert.All(patchSet.TargetFiles, f => Assert.Equal("create", f.Action));

        // Generator now outputs PBIR-conformant visuals with visual.visualType
        foreach (var tf in patchSet.TargetFiles.Where(f => f.RelativePath.Contains("visual.json")))
        {
            var json = JsonSerializer.Deserialize<JsonElement>(tf.ContentAfter);
            Assert.True(json.TryGetProperty("visual", out var visualProp));
            Assert.True(visualProp.TryGetProperty("visualType", out _));
        }

        // Validate no overlaps
        var positions = new List<(double x, double y, double w, double h)>();
        foreach (var tf in patchSet.TargetFiles.Where(f => f.RelativePath.Contains("visuals")))
        {
            var json = JsonSerializer.Deserialize<JsonElement>(tf.ContentAfter);
            var pos = json.GetProperty("position");
            var rect = (
                x: pos.GetProperty("x").GetDouble(),
                y: pos.GetProperty("y").GetDouble(),
                w: pos.GetProperty("width").GetDouble(),
                h: pos.GetProperty("height").GetDouble()
            );
            positions.Add(rect);

            // Within canvas
            Assert.True(rect.x >= 0 && rect.x + rect.w <= 1280,
                $"Visual out of horizontal bounds: x={rect.x}, w={rect.w}");
            Assert.True(rect.y >= 0 && rect.y + rect.h <= 720,
                $"Visual out of vertical bounds: y={rect.y}, h={rect.h}");
        }

        // Check no overlaps
        for (int i = 0; i < positions.Count; i++)
        {
            for (int j = i + 1; j < positions.Count; j++)
            {
                var a = positions[i];
                var b = positions[j];
                bool overlaps = a.x < b.x + b.w && a.x + a.w > b.x &&
                                a.y < b.y + b.h && a.y + a.h > b.y;
                Assert.False(overlaps, $"Visuals {i} and {j} overlap");
            }
        }
    }

    [Fact]
    public async Task GeneratePage_AllJsonValid()
    {
        var visuals = new List<VisualSpec>
        {
            new() { Type = "card", Title = "Test", Fields = new() { ["value"] = "Sales.Revenue" } }
        };

        var patchSet = await _engine.GeneratePageAsync(_testDir, "TestPage", "dashboard", visuals);

        foreach (var tf in patchSet.TargetFiles)
        {
            // Should not throw
            JsonSerializer.Deserialize<JsonElement>(tf.ContentAfter);
        }
    }

    [Fact]
    public void PatchReadOnlyFile_ThrowsPbiPbir004()
    {
        var ex = Assert.Throws<AgentException>(
            () => PbirEngine.AssertNotReadOnly("SalesAnalytics.Report/definition.pbir"));
        Assert.Equal("PBI-PBIR-004", ex.ErrorCode);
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
