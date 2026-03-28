using PowerBIAgent.Runtime.ProjectModel;
using PowerBIAgent.Runtime.TMDL;
using Xunit;

namespace PowerBIAgent.Tests.Unit;

public class TmdlEngineTests : IDisposable
{
    private readonly TmdlEngine _engine = new();
    private readonly string _testDir;
    private readonly ProjectManifest _manifest;

    public TmdlEngineTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"pbi-tmdl-{Guid.NewGuid():N}");
        CopyDirectory(GetSamplesPath("simple-sales"), _testDir);

        var scanner = new ProjectScanner();
        _manifest = scanner.ScanAsync(_testDir).Result;
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    [Fact]
    public void ParseSalesTmdl_CorrectColumnsAndMeasures()
    {
        var salesFile = Path.Combine(_testDir, "SalesAnalytics.SemanticModel", "definition", "tables", "Sales.tmdl");
        var content = File.ReadAllText(salesFile);
        var table = TmdlParser.ParseTable(content, "Sales.tmdl");

        Assert.Equal("Sales", table.Name);
        Assert.Equal(4, table.Columns.Count);
        Assert.Contains(table.Columns, c => c.Name == "OrderDate" && c.DataType == "dateTime");
        Assert.Contains(table.Columns, c => c.Name == "Revenue" && c.DataType == "double");
        Assert.Contains(table.Columns, c => c.Name == "Quantity" && c.DataType == "int64");
        Assert.Single(table.Measures);
        Assert.Equal("Total Revenue", table.Measures[0].Name);
        Assert.Equal("SUM(Sales[Revenue])", table.Measures[0].Expression);
    }

    [Fact]
    public async Task CreateMeasure_ValidTmdlOutput()
    {
        var patchSet = await _engine.CreateMeasureAsync(_testDir, "Sales", new MeasureDefinition
        {
            Name = "YoY Growth",
            Expression = "DIVIDE([Total Revenue], CALCULATE([Total Revenue], SAMEPERIODLASTYEAR(Date[Date])))",
            FormatString = "0.00%"
        });

        Assert.Single(patchSet.TargetFiles);
        Assert.Equal("modify", patchSet.TargetFiles[0].Action);
        Assert.Equal("tmdl-engine", patchSet.GeneratedBy);

        // Verify the file on disk
        var salesFile = Path.Combine(_testDir, "SalesAnalytics.SemanticModel", "definition", "tables", "Sales.tmdl");
        var content = File.ReadAllText(salesFile);
        Assert.Contains("measure 'YoY Growth'", content);
        Assert.Contains("lineageTag: msr-", content);
        Assert.Contains("formatString: 0.00%", content);
    }

    [Fact]
    public async Task CreateDuplicateMeasure_ThrowsPbiTmdl002()
    {
        var ex = await Assert.ThrowsAsync<AgentException>(
            () => _engine.CreateMeasureAsync(_testDir, "Sales", new MeasureDefinition
            {
                Name = "Total Revenue",
                Expression = "SUM(Sales[Revenue])"
            }));
        Assert.Equal("PBI-TMDL-002", ex.ErrorCode);
    }

    [Fact]
    public async Task CreateMeasureOnNonExistentTable_ThrowsPbiTmdl003()
    {
        var ex = await Assert.ThrowsAsync<AgentException>(
            () => _engine.CreateMeasureAsync(_testDir, "NonExistentTable", new MeasureDefinition
            {
                Name = "Test",
                Expression = "1"
            }));
        Assert.Equal("PBI-TMDL-003", ex.ErrorCode);
    }

    [Fact]
    public async Task DescribeModel_AllTablesAndMeasures()
    {
        var summary = await _engine.DescribeModelAsync(_manifest);

        Assert.Equal(3, summary.Tables.Count);
        Assert.Contains(summary.Tables, t => t.Name == "Sales");
        Assert.Contains(summary.Tables, t => t.Name == "Date");
        Assert.Contains(summary.Tables, t => t.Name == "Product");

        var salesTable = summary.Tables.First(t => t.Name == "Sales");
        Assert.Single(salesTable.Measures);
        Assert.Equal("Total Revenue", salesTable.Measures[0].Name);
        Assert.Equal(4, salesTable.Columns.Count);

        Assert.Equal(2, summary.Relationships.Count);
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
