using System.Text.Json;
using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.PBIR;

/// <summary>
/// PBIR engine implementation for reading and generating report pages.
/// </summary>
public class PbirEngine : IPbirEngine
{
    private static readonly string[] ReadOnlyFiles = {
        "definition.pbir", "mobileState.json", "semanticModelDiagramLayout.json"
    };

    /// <inheritdoc />
    public async Task<ReportSummary> DescribeReportAsync(ProjectManifest manifest)
    {
        if (manifest.Report == null)
        {
            throw new AgentException("PBI-PBIR-001",
                "No report found in project manifest");
        }

        var reportPath = Path.Combine(manifest.ProjectRoot, manifest.Report.Path);
        var summary = new ReportSummary { Format = manifest.Report.Format };

        // Read theme
        if (manifest.Report.ThemePath != null)
        {
            var themePath = Path.Combine(reportPath, manifest.Report.ThemePath);
            if (File.Exists(themePath))
            {
                try
                {
                    var themeJson = JsonSerializer.Deserialize<JsonElement>(await File.ReadAllTextAsync(themePath));
                    if (themeJson.TryGetProperty("name", out var name))
                        summary.ThemeName = name.GetString();
                }
                catch { /* ignore */ }
            }
        }

        // Read pages
        var pagesDir = Path.Combine(reportPath, "definition", "pages");
        if (Directory.Exists(pagesDir))
        {
            foreach (var pageDir in Directory.GetDirectories(pagesDir))
            {
                var pageSummary = ReadPage(pageDir);
                if (pageSummary != null)
                    summary.Pages.Add(pageSummary);
            }
        }

        return summary;
    }

    /// <inheritdoc />
    public Task<PatchSet> GeneratePageAsync(string projectRoot, string pageName, string layout, List<VisualSpec> visuals)
        => GeneratePageAsync(projectRoot, pageName, layout, visuals, applyToDisk: true);

    /// <summary>Generates a page. When applyToDisk is false, returns the PatchSet without writing files.</summary>
    public async Task<PatchSet> GeneratePageAsync(string projectRoot, string pageName, string layout, List<VisualSpec> visuals, bool applyToDisk)
    {
        // Find report directory
        var reportDirs = Directory.GetDirectories(projectRoot, "*.Report");
        if (reportDirs.Length == 0)
            throw new AgentException("PBI-PBIR-001", "No Report directory found");

        var reportDir = reportDirs[0];
        var pagesDir = Path.Combine(reportDir, "definition", "pages");
        if (applyToDisk)
            Directory.CreateDirectory(pagesDir);

        // Check for duplicate page name
        if (Directory.Exists(pagesDir))
        {
            foreach (var existing in Directory.GetDirectories(pagesDir))
            {
                var pageJsonPath = Path.Combine(existing, "page.json");
                if (File.Exists(pageJsonPath))
                {
                    try
                    {
                        var pj = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(pageJsonPath));
                        if (pj.TryGetProperty("name", out var n) && n.GetString() == pageName)
                        {
                            throw new AgentException("PBI-PBIR-003",
                                $"Duplicate page name: {pageName}");
                        }
                    }
                    catch (AgentException) { throw; }
                    catch { /* ignore parse errors */ }
                }
            }
        }

        // Detect schema versions from existing project files
        var visualContainerSchema = DetectVisualContainerSchema(pagesDir);
        var pageSchema = DetectPageSchema(pagesDir);

        var pageId = $"page-{Guid.NewGuid().ToString("N")[..6]}";
        var pageDir = Path.Combine(pagesDir, pageId);
        var visualsDir = Path.Combine(pageDir, "visuals");
        if (applyToDisk)
            Directory.CreateDirectory(visualsDir);

        var patchSet = new PatchSet
        {
            GeneratedBy = "pbir-engine",
            TargetFormatVersion = "4.0"
        };

        // Generate page.json (PBIR-conformant with $schema and displayName)
        var pageJsonObj = new Dictionary<string, object>
        {
            ["$schema"] = pageSchema,
            ["name"] = pageId,
            ["displayName"] = pageName,
            ["displayOption"] = "FitToPage",
            ["height"] = 720,
            ["width"] = 1280
        };
        var pageJson = JsonSerializer.Serialize(pageJsonObj, new JsonSerializerOptions { WriteIndented = true });

        var pageJsonFile = Path.Combine(pageDir, "page.json");
        if (applyToDisk)
            await File.WriteAllTextAsync(pageJsonFile, pageJson);

        var pageRelPath = GetRelativePath(projectRoot, pageJsonFile);
        patchSet.TargetFiles.Add(new TargetFile
        {
            RelativePath = pageRelPath,
            Action = "create",
            ContentAfter = pageJson
        });

        // Layout engine: compute positions
        var positions = ComputeLayout(layout, visuals.Count);

        // Generate visuals in PBIR visualContainer format
        for (int i = 0; i < visuals.Count; i++)
        {
            var spec = visuals[i];
            var pos = positions[i];
            var visualId = $"visual-{Guid.NewGuid().ToString("N")[..6]}";

            // Build PBIR query state from field bindings
            var queryState = new Dictionary<string, object>();
            foreach (var field in spec.Fields)
            {
                // Parse "Table.Column" format
                var parts = field.Value.Split('.', 2);
                var entity = parts.Length > 1 ? parts[0] : "";
                var property = parts.Length > 1 ? parts[1] : field.Value;

                // Normalize role name to PBIR standard casing
                var roleName = NormalizePbirRoleName(field.Key);

                // Use Measure wrapper for value/measure roles, Column for dimension/category roles
                var isValueRole = IsValueRole(roleName);
                object fieldRef = isValueRole
                    ? (object)new { Measure = new { Expression = new { SourceRef = new { Entity = entity } }, Property = property } }
                    : (object)new { Column = new { Expression = new { SourceRef = new { Entity = entity } }, Property = property } };

                queryState[roleName] = new
                {
                    projections = new[]
                    {
                        new
                        {
                            field = fieldRef,
                            queryRef = field.Value,
                            active = true
                        }
                    }
                };
            }

            var titleText = spec.Title ?? "";
            var visualDict = new Dictionary<string, object>
            {
                ["visualType"] = spec.Type,
                ["query"] = new { queryState },
                ["visualContainerObjects"] = new
                {
                    title = new[]
                    {
                        new
                        {
                            properties = new
                            {
                                text = new { expr = new { Literal = new { Value = $"'{titleText}'" } } },
                                show = new { expr = new { Literal = new { Value = "true" } } }
                            }
                        }
                    }
                }
            };

            // Chart visuals support drill-through cross-filtering
            if (spec.Type != "card" && spec.Type != "multiRowCard")
                visualDict["drillFilterOtherVisuals"] = true;

            var visualObj = new Dictionary<string, object>
            {
                ["$schema"] = visualContainerSchema,
                ["name"] = visualId,
                ["position"] = new { x = pos.X, y = pos.Y, z = 0.0, width = pos.Width, height = pos.Height, tabOrder = i },
                ["visual"] = visualDict
            };

            var visualJson = JsonSerializer.Serialize(visualObj, new JsonSerializerOptions { WriteIndented = true });
            var visualDir = Path.Combine(visualsDir, visualId);
            if (applyToDisk)
                Directory.CreateDirectory(visualDir);
            var visualFile = Path.Combine(visualDir, "visual.json");
            if (applyToDisk)
                await File.WriteAllTextAsync(visualFile, visualJson);

            patchSet.TargetFiles.Add(new TargetFile
            {
                RelativePath = GetRelativePath(projectRoot, visualFile),
                Action = "create",
                ContentAfter = visualJson
            });
        }

        return patchSet;
    }

    /// <summary>Checks if a file is read-only in PBIR.</summary>
    public static void AssertNotReadOnly(string relativePath)
    {
        var fileName = Path.GetFileName(relativePath);
        if (ReadOnlyFiles.Contains(fileName))
        {
            throw new AgentException("PBI-PBIR-004",
                $"File is read-only: {relativePath}");
        }
    }

    private static List<VisualPosition> ComputeLayout(string layout, int count)
    {
        const int canvasWidth = 1280;
        const int canvasHeight = 720;
        const int margin = 20;
        const int gap = 10;

        if (layout == "dashboard")
        {
            return ComputeDashboardLayout(count, canvasWidth, canvasHeight, margin, gap);
        }

        // Default: simple grid
        return ComputeGridLayout(count, canvasWidth, canvasHeight, margin, gap);
    }

    private static List<VisualPosition> ComputeDashboardLayout(int count, int width, int height, int margin, int gap)
    {
        var positions = new List<VisualPosition>();

        // KPI row: y=20, height=100
        int kpiRowY = margin;
        int kpiRowHeight = 100;
        int mainGridY = kpiRowY + kpiRowHeight + gap; // 130
        int mainGridHeight = height - mainGridY - margin; // 720 - 130 - 20 = 570

        if (count <= 2)
        {
            // Everything in KPI row
            int kpiWidth = (width - 2 * margin - (count - 1) * gap) / Math.Max(count, 1);
            for (int i = 0; i < count; i++)
            {
                positions.Add(new VisualPosition
                {
                    X = margin + i * (kpiWidth + gap),
                    Y = kpiRowY,
                    Width = kpiWidth,
                    Height = kpiRowHeight
                });
            }
        }
        else
        {
            // First 2 in KPI row (or fewer if count=3)
            int kpiCount = Math.Min(2, count);
            int kpiWidth = (width - 2 * margin - (kpiCount - 1) * gap) / kpiCount;
            for (int i = 0; i < kpiCount; i++)
            {
                positions.Add(new VisualPosition
                {
                    X = margin + i * (kpiWidth + gap),
                    Y = kpiRowY,
                    Width = kpiWidth,
                    Height = kpiRowHeight
                });
            }

            // Remaining in 2x2 grid (main area)
            int remaining = count - kpiCount;
            int cols = Math.Min(2, remaining);
            int rows = (remaining + 1) / 2;
            int cellWidth = (width - 2 * margin - (cols - 1) * gap) / cols;
            int cellHeight = (mainGridHeight - (rows - 1) * gap) / rows;

            for (int i = 0; i < remaining; i++)
            {
                int col = i % 2;
                int row = i / 2;
                positions.Add(new VisualPosition
                {
                    X = margin + col * (cellWidth + gap),
                    Y = mainGridY + row * (cellHeight + gap),
                    Width = cellWidth,
                    Height = cellHeight
                });
            }
        }

        return positions;
    }

    private static string DetectVisualContainerSchema(string pagesDir)
    {
        const string fallback = "https://developer.microsoft.com/json-schemas/fabric/item/report/definition/visualContainer/2.8.0/schema.json";
        try
        {
            foreach (var pageDir in Directory.GetDirectories(pagesDir))
            {
                var visualsDir = Path.Combine(pageDir, "visuals");
                if (!Directory.Exists(visualsDir)) continue;
                foreach (var vDir in Directory.GetDirectories(visualsDir))
                {
                    var vFile = Path.Combine(vDir, "visual.json");
                    if (!File.Exists(vFile)) continue;
                    var json = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(vFile));
                    if (json.TryGetProperty("$schema", out var schema))
                        return schema.GetString() ?? fallback;
                }
            }
        }
        catch { /* ignore */ }
        return fallback;
    }

    private static string DetectPageSchema(string pagesDir)
    {
        const string fallback = "https://developer.microsoft.com/json-schemas/fabric/item/report/definition/page/2.1.0/schema.json";
        try
        {
            foreach (var pageDir in Directory.GetDirectories(pagesDir))
            {
                var pageFile = Path.Combine(pageDir, "page.json");
                if (!File.Exists(pageFile)) continue;
                var json = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(pageFile));
                if (json.TryGetProperty("$schema", out var schema))
                    return schema.GetString() ?? fallback;
            }
        }
        catch { /* ignore */ }
        return fallback;
    }

    private static List<VisualPosition> ComputeGridLayout(int count, int width, int height, int margin, int gap)
    {
        var positions = new List<VisualPosition>();
        int cols = (int)Math.Ceiling(Math.Sqrt(count));
        int rows = (count + cols - 1) / cols;
        int cellWidth = (width - 2 * margin - (cols - 1) * gap) / cols;
        int cellHeight = (height - 2 * margin - (rows - 1) * gap) / rows;

        for (int i = 0; i < count; i++)
        {
            int col = i % cols;
            int row = i / cols;
            positions.Add(new VisualPosition
            {
                X = margin + col * (cellWidth + gap),
                Y = margin + row * (cellHeight + gap),
                Width = cellWidth,
                Height = cellHeight
            });
        }

        return positions;
    }

    private PageSummary? ReadPage(string pageDir)
    {
        var pageJsonPath = Path.Combine(pageDir, "page.json");
        if (!File.Exists(pageJsonPath)) return null;

        var pageSummary = new PageSummary
        {
            Id = Path.GetFileName(pageDir)
        };

        try
        {
            var json = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(pageJsonPath));
            // Prefer displayName (PBIR standard), fallback to name
            if (json.TryGetProperty("displayName", out var displayName))
                pageSummary.Name = displayName.GetString() ?? pageSummary.Id;
            else if (json.TryGetProperty("name", out var name))
                pageSummary.Name = name.GetString() ?? pageSummary.Id;
        }
        catch { pageSummary.Name = pageSummary.Id; }

        // Read visuals — supports both flat files (*.json) and PBIR subfolders (*/visual.json)
        var visualsDir = Path.Combine(pageDir, "visuals");
        if (Directory.Exists(visualsDir))
        {
            // Flat files: visuals/*.json
            foreach (var visualFile in Directory.GetFiles(visualsDir, "*.json"))
            {
                var visual = ReadVisual(visualFile);
                if (visual != null)
                    pageSummary.Visuals.Add(visual);
            }

            // PBIR subfolder format: visuals/{id}/visual.json
            foreach (var visualDir in Directory.GetDirectories(visualsDir))
            {
                var visualFile = Path.Combine(visualDir, "visual.json");
                if (File.Exists(visualFile))
                {
                    var visual = ReadVisual(visualFile);
                    if (visual != null)
                        pageSummary.Visuals.Add(visual);
                }
            }
        }

        return pageSummary;
    }

    private VisualSummary? ReadVisual(string visualFile)
    {
        try
        {
            var json = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(visualFile));

            // Visual groups are layout containers, not data visuals — skip them
            if (json.TryGetProperty("visualGroup", out _))
            {
                return null;
            }

            var visual = new VisualSummary
            {
                Id = Path.GetFileNameWithoutExtension(visualFile)
            };

            // Read visual type: prefer PBIR nested visual.visualType, fallback to top-level type
            if (json.TryGetProperty("visual", out var visualProp)
                && visualProp.TryGetProperty("visualType", out var visualType))
            {
                visual.Type = visualType.GetString() ?? "";
            }
            else if (json.TryGetProperty("type", out var type))
            {
                visual.Type = type.GetString() ?? "";
            }

            // Read title: check top-level, then visual.visualContainerObjects.title, then vcObjects
            if (json.TryGetProperty("title", out var title))
            {
                visual.Title = title.GetString();
            }
            else
            {
                visual.Title = ExtractTitleFromVisual(json, "visual", "visualContainerObjects")
                    ?? ExtractTitleFromVisual(json, "visual", "vcObjects");
            }

            if (json.TryGetProperty("position", out var pos))
            {
                visual.Position = new VisualPosition
                {
                    X = pos.TryGetProperty("x", out var x) ? x.GetDouble() : 0,
                    Y = pos.TryGetProperty("y", out var y) ? y.GetDouble() : 0,
                    Width = pos.TryGetProperty("width", out var w) ? w.GetDouble() : 0,
                    Height = pos.TryGetProperty("height", out var h) ? h.GetDouble() : 0
                };
            }

            // Read field bindings: prefer PBIR visual.query.queryState, fallback to top-level dataRoles
            if (json.TryGetProperty("visual", out var vizForQuery)
                && vizForQuery.TryGetProperty("query", out var query)
                && query.TryGetProperty("queryState", out var queryState))
            {
                foreach (var role in queryState.EnumerateObject())
                {
                    if (role.Value.TryGetProperty("projections", out var projections)
                        && projections.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var proj in projections.EnumerateArray())
                        {
                            if (proj.TryGetProperty("queryRef", out var queryRef))
                            {
                                visual.FieldBindings[role.Name] = queryRef.GetString() ?? "";
                            }
                        }
                    }
                }
            }
            else if (json.TryGetProperty("dataRoles", out var dataRoles))
            {
                foreach (var role in dataRoles.EnumerateObject())
                {
                    if (role.Value.TryGetProperty("source", out var source))
                    {
                        visual.FieldBindings[role.Name] = source.GetString() ?? "";
                    }
                }
            }

            return visual;
        }
        catch
        {
            return null;
        }
    }

    private static string? ExtractTitleFromVisual(JsonElement json, string visualProp, string containerObjProp)
    {
        try
        {
            if (json.TryGetProperty(visualProp, out var viz)
                && viz.TryGetProperty(containerObjProp, out var containerObjs)
                && containerObjs.TryGetProperty("title", out var titleArr)
                && titleArr.ValueKind == JsonValueKind.Array
                && titleArr.GetArrayLength() > 0)
            {
                var textExpr = titleArr[0].GetProperty("properties").GetProperty("text")
                    .GetProperty("expr").GetProperty("Literal").GetProperty("Value").GetString();
                if (textExpr != null)
                    return textExpr.Trim('\'');
            }
        }
        catch { /* ignore */ }
        return null;
    }

    /// <summary>Maps caller-provided role names to PBIR standard role names.</summary>
    private static string NormalizePbirRoleName(string role)
    {
        return role.ToLowerInvariant() switch
        {
            "category" => "Category",
            "axis" => "Category",
            "value" => "Y",
            "values" => "Values",
            "y" => "Y",
            "rows" => "Rows",
            "columns" => "Columns",
            "legend" => "Series",
            "series" => "Series",
            "details" => "Details",
            "tooltips" => "Tooltips",
            _ => role  // pass through unknown roles as-is
        };
    }

    /// <summary>Returns true if the role is a value/measure role (uses Measure wrapper).</summary>
    private static bool IsValueRole(string normalizedRole)
    {
        return normalizedRole is "Y" or "Values" or "Rows" or "Size" or "Tooltips";
    }

    private static string GetRelativePath(string basePath, string fullPath)
    {
        var baseUri = new Uri(basePath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
        var fullUri = new Uri(fullPath);
        return Uri.UnescapeDataString(baseUri.MakeRelativeUri(fullUri).ToString().Replace('/', Path.DirectorySeparatorChar));
    }
}
