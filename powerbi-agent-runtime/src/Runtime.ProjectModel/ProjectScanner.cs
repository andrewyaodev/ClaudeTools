using System.Text.Json;
using System.Text.RegularExpressions;

namespace PowerBIAgent.Runtime.ProjectModel;

/// <summary>
/// Scans a PBIP project directory and produces a ProjectManifest.
/// </summary>
public class ProjectScanner : IProjectScanner
{
    /// <inheritdoc />
    public Task<ProjectManifest> ScanAsync(string projectPath)
    {
        if (!Directory.Exists(projectPath))
        {
            throw new AgentException("PBI-PROJ-001",
                $"Project directory not found: {projectPath}");
        }

        var pbipFiles = Directory.GetFiles(projectPath, "*.pbip");
        if (pbipFiles.Length == 0)
        {
            throw new AgentException("PBI-PROJ-001",
                $"No .pbip file found in: {projectPath}");
        }

        var pbipFile = Path.GetFileName(pbipFiles[0]);
        var projectName = Path.GetFileNameWithoutExtension(pbipFile);

        var manifest = new ProjectManifest
        {
            ProjectRoot = projectPath,
            PbipFile = pbipFile
        };

        // Scan report
        var reportDir = Path.Combine(projectPath, $"{projectName}.Report");
        if (Directory.Exists(reportDir))
        {
            manifest.Report = ScanReport(reportDir, projectName);
        }
        else
        {
            manifest.Warnings.Add("No Report folder found");
        }

        // Scan semantic model
        var modelDir = Path.Combine(projectPath, $"{projectName}.SemanticModel");
        if (Directory.Exists(modelDir))
        {
            manifest.Model = ScanModel(modelDir, projectName);
        }
        else
        {
            manifest.Warnings.Add("No SemanticModel folder found");
        }

        // Scan feature flags from .agent/agent.config.json (preferred) or root agent.config.json (fallback)
        var configPath = Path.Combine(projectPath, ".agent", "agent.config.json");
        if (!File.Exists(configPath))
            configPath = Path.Combine(projectPath, "agent.config.json");
        if (File.Exists(configPath))
        {
            manifest.FeatureFlags = ScanFeatureFlags(configPath);
        }

        return Task.FromResult(manifest);
    }

    private ReportInfo ScanReport(string reportDir, string projectName)
    {
        var report = new ReportInfo
        {
            Path = $"{projectName}.Report"
        };

        // Check for PBIR or LEGACY format
        var pbirPath = Path.Combine(reportDir, "definition.pbir");
        var legacyPath = Path.Combine(reportDir, "report.json");

        if (File.Exists(pbirPath))
        {
            report.Format = "PBIR";
            report.DefinitionFile = "definition.pbir";
        }
        else if (File.Exists(legacyPath))
        {
            report.Format = "LEGACY";
            report.DefinitionFile = "report.json";
        }

        // Read version.json
        var versionPath = Path.Combine(reportDir, "definition", "version.json");
        if (File.Exists(versionPath))
        {
            try
            {
                var versionJson = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(versionPath));
                if (versionJson.TryGetProperty("version", out var ver))
                {
                    report.SchemaVersion = ver.GetString();
                }
            }
            catch { /* ignore parse errors */ }
        }

        // Enumerate pages
        var pagesDir = Path.Combine(reportDir, "definition", "pages");
        if (Directory.Exists(pagesDir))
        {
            report.PagesDir = "definition/pages";
            foreach (var pageDir in Directory.GetDirectories(pagesDir))
            {
                var pageDirName = Path.GetFileName(pageDir);
                var pageJsonPath = Path.Combine(pageDir, "page.json");
                var pageName = pageDirName;

                if (File.Exists(pageJsonPath))
                {
                    try
                    {
                        var pageJson = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(pageJsonPath));
                        // Prefer displayName (PBIR standard), fallback to name
                        if (pageJson.TryGetProperty("displayName", out var displayName))
                            pageName = displayName.GetString() ?? pageDirName;
                        else if (pageJson.TryGetProperty("name", out var name))
                            pageName = name.GetString() ?? pageDirName;
                    }
                    catch { /* ignore */ }
                }

                report.Pages.Add(new PageInfo
                {
                    Id = pageDirName,
                    Name = pageName,
                    Path = $"definition/pages/{pageDirName}"
                });
            }
        }

        // Bookmarks
        var bookmarksDir = Path.Combine(reportDir, "definition", "bookmarks");
        if (Directory.Exists(bookmarksDir))
        {
            report.BookmarksDir = "definition/bookmarks";
        }

        // Theme
        var themePath = Path.Combine(reportDir, "StaticResources", "SharedResources", "BaseThemes", "theme.json");
        if (File.Exists(themePath))
        {
            report.ThemePath = "StaticResources/SharedResources/BaseThemes/theme.json";
        }

        return report;
    }

    private ModelInfo ScanModel(string modelDir, string projectName)
    {
        var model = new ModelInfo
        {
            Path = $"{projectName}.SemanticModel"
        };

        // Check for TMDL or BIM format
        var tmdlPath = Path.Combine(modelDir, "definition", "model.tmdl");
        var bimPath = Path.Combine(modelDir, "model.bim");

        if (File.Exists(tmdlPath))
        {
            model.Format = "TMDL";
            model.DefinitionFile = "definition/model.tmdl";
        }
        else if (File.Exists(bimPath))
        {
            model.Format = "BIM";
            model.DefinitionFile = "model.bim";
        }

        // Enumerate tables
        var tablesDir = Path.Combine(modelDir, "definition", "tables");
        if (Directory.Exists(tablesDir))
        {
            model.TablesDir = "definition/tables";
            foreach (var tmdlFile in Directory.GetFiles(tablesDir, "*.tmdl"))
            {
                var tableName = Path.GetFileNameWithoutExtension(tmdlFile);
                model.Tables.Add(tableName);

                // Parse measures from .tmdl file
                var content = File.ReadAllText(tmdlFile);
                ParseMeasures(content, tableName, model.Measures);
            }
        }

        return model;
    }

    private static void ParseMeasures(string tmdlContent, string tableName, List<MeasureInfo> measures)
    {
        var lines = tmdlContent.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            var match = Regex.Match(line, @"^\tmeasure\s+'([^']+)'\s*=\s*(.*)$");
            if (match.Success)
            {
                var measureName = match.Groups[1].Value;
                var expression = match.Groups[2].Value.Trim();

                // Check for multi-line expression (next lines indented with \t\t)
                var exprLines = new List<string> { expression };
                int j = i + 1;
                while (j < lines.Length)
                {
                    var nextLine = lines[j].TrimEnd('\r');
                    if (nextLine.StartsWith("\t\t") && !nextLine.TrimStart().StartsWith("formatString:") &&
                        !nextLine.TrimStart().StartsWith("lineageTag:") &&
                        !nextLine.TrimStart().StartsWith("displayFolder:") &&
                        !nextLine.TrimStart().StartsWith("description:"))
                    {
                        exprLines.Add(nextLine.TrimStart());
                        j++;
                    }
                    else
                    {
                        break;
                    }
                }

                measures.Add(new MeasureInfo
                {
                    Name = measureName,
                    Table = tableName,
                    Expression = string.Join(" ", exprLines)
                });
            }
        }
    }

    private static FeatureFlagsInfo? ScanFeatureFlags(string configPath)
    {
        try
        {
            var json = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(configPath));
            var flags = new FeatureFlagsInfo();

            if (json.TryGetProperty("pbirEnabled", out var pbir))
                flags.PbirEnabled = pbir.GetBoolean();
            if (json.TryGetProperty("tmdlEnabled", out var tmdl))
                flags.TmdlEnabled = tmdl.GetBoolean();
            if (json.TryGetProperty("desktopFallbackEnabled", out var desktop))
                flags.DesktopFallbackEnabled = desktop.GetBoolean();

            return flags;
        }
        catch
        {
            return null;
        }
    }
}
