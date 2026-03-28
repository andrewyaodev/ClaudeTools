using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.TMDL;

/// <summary>
/// TMDL engine implementation for reading and creating measures.
/// </summary>
public class TmdlEngine : ITmdlEngine
{
    /// <inheritdoc />
    public async Task<ModelSummary> DescribeModelAsync(ProjectManifest manifest)
    {
        if (manifest.Model == null)
        {
            throw new AgentException("PBI-TMDL-003",
                "No semantic model found in project manifest");
        }

        var modelPath = Path.Combine(manifest.ProjectRoot, manifest.Model.Path);
        var tablesDir = Path.Combine(modelPath, "definition", "tables");
        var summary = new ModelSummary();

        // Parse tables
        if (Directory.Exists(tablesDir))
        {
            foreach (var tmdlFile in Directory.GetFiles(tablesDir, "*.tmdl"))
            {
                var content = await File.ReadAllTextAsync(tmdlFile);
                var tableDef = TmdlParser.ParseTable(content, Path.GetFileName(tmdlFile));

                // Skip auto date/time tables
                if (tableDef.Name.StartsWith("LocalDateTable_") || tableDef.Name.StartsWith("DateTableTemplate_"))
                    continue;

                var tableSummary = new TableSummary { Name = tableDef.Name };

                foreach (var col in tableDef.Columns)
                {
                    tableSummary.Columns.Add(new ColumnSummary
                    {
                        Name = col.Name,
                        DataType = col.DataType
                    });
                }

                foreach (var msr in tableDef.Measures)
                {
                    tableSummary.Measures.Add(new MeasureSummary
                    {
                        Name = msr.Name,
                        Expression = msr.Expression,
                        FormatString = msr.FormatString
                    });
                }

                summary.Tables.Add(tableSummary);
            }
        }

        // Parse relationships
        var relsFile = Path.Combine(modelPath, "definition", "relationships.tmdl");
        if (File.Exists(relsFile))
        {
            var relsContent = await File.ReadAllTextAsync(relsFile);
            var rels = TmdlParser.ParseRelationships(relsContent);
            foreach (var rel in rels)
            {
                summary.Relationships.Add(new RelationshipSummary
                {
                    FromColumn = rel.FromColumn,
                    ToColumn = rel.ToColumn
                });
            }
        }

        return summary;
    }

    /// <inheritdoc />
    public Task<PatchSet> CreateMeasureAsync(string projectRoot, string tableName, MeasureDefinition measure)
        => CreateMeasureAsync(projectRoot, tableName, measure, applyToDisk: true);

    /// <summary>Creates a measure. When applyToDisk is false, returns the PatchSet without writing files.</summary>
    public async Task<PatchSet> CreateMeasureAsync(string projectRoot, string tableName, MeasureDefinition measure, bool applyToDisk)
    {
        // Find table file
        var tablesDir = FindTablesDir(projectRoot);
        var tableFile = Path.Combine(tablesDir, $"{tableName}.tmdl");

        if (!File.Exists(tableFile))
        {
            throw new AgentException("PBI-TMDL-003",
                $"Table not found: {tableName}");
        }

        var content = await File.ReadAllTextAsync(tableFile);

        // Check for duplicate measure name
        var tableDef = TmdlParser.ParseTable(content, $"{tableName}.tmdl");
        if (tableDef.Measures.Any(m => m.Name == measure.Name))
        {
            throw new AgentException("PBI-TMDL-002",
                $"Duplicate measure name: {measure.Name} in table {tableName}");
        }

        // Generate lineage tag
        var lineageTag = $"msr-{Guid.NewGuid().ToString("N")[..8]}";

        // Build measure TMDL block
        var measureBlock = $"\n\tmeasure '{measure.Name}' = {measure.Expression}";
        if (!string.IsNullOrEmpty(measure.FormatString))
            measureBlock += $"\n\t\tformatString: {measure.FormatString}";
        if (!string.IsNullOrEmpty(measure.DisplayFolder))
            measureBlock += $"\n\t\tdisplayFolder: \"{measure.DisplayFolder}\"";
        if (!string.IsNullOrEmpty(measure.Description))
            measureBlock += $"\n\t\tdescription: \"{measure.Description}\"";
        measureBlock += $"\n\t\tlineageTag: {lineageTag}";
        measureBlock += "\n";

        var newContent = content.TrimEnd() + "\n" + measureBlock;

        var relativePath = GetRelativePath(projectRoot, tableFile);

        var patchSet = new PatchSet
        {
            TaskId = "",
            PlanStepId = "",
            GeneratedBy = "tmdl-engine",
            TargetFiles = new List<TargetFile>
            {
                new TargetFile
                {
                    RelativePath = relativePath,
                    Action = "modify",
                    ContentBefore = content,
                    ContentAfter = newContent
                }
            }
        };

        // Write the file only if not dry-run
        if (applyToDisk)
        {
            await File.WriteAllTextAsync(tableFile, newContent);
        }

        return patchSet;
    }

    private static string FindTablesDir(string projectRoot)
    {
        // Find .SemanticModel directory
        var dirs = Directory.GetDirectories(projectRoot, "*.SemanticModel");
        if (dirs.Length == 0)
        {
            throw new AgentException("PBI-TMDL-003",
                "No SemanticModel directory found");
        }

        var tablesDir = Path.Combine(dirs[0], "definition", "tables");
        if (!Directory.Exists(tablesDir))
        {
            throw new AgentException("PBI-TMDL-003",
                "No tables directory found in SemanticModel");
        }

        return tablesDir;
    }

    private static string GetRelativePath(string basePath, string fullPath)
    {
        var baseUri = new Uri(basePath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
        var fullUri = new Uri(fullPath);
        return Uri.UnescapeDataString(baseUri.MakeRelativeUri(fullUri).ToString().Replace('/', Path.DirectorySeparatorChar));
    }
}
