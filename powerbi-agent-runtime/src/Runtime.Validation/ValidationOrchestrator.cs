using System.Text.Json;
using System.Text.RegularExpressions;
using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.ProjectModel;
using PowerBIAgent.Runtime.TMDL;

namespace PowerBIAgent.Runtime.Validation;

/// <summary>
/// Orchestrates schema, semantic, and rules validation.
/// </summary>
public class ValidationOrchestrator : IValidationOrchestrator
{
    private readonly ISessionManager _sessionManager;

    /// <summary>Creates a new ValidationOrchestrator.</summary>
    public ValidationOrchestrator(ISessionManager sessionManager)
    {
        _sessionManager = sessionManager;
    }

    /// <inheritdoc />
    public async Task<ValidationResult> ValidateAsync(string sessionId, string profile, string? scope = null)
    {
        var session = await _sessionManager.GetSessionAsync(sessionId);
        if (session?.Manifest == null)
        {
            throw new AgentException("PBI-VALD-001",
                $"Session not found or has no manifest: {sessionId}");
        }

        return ValidateProject(session.Manifest, profile);
    }

    /// <summary>Validates a project directly from its manifest (for testing without sessions).</summary>
    public ValidationResult ValidateProject(ProjectManifest manifest, string profile)
    {
        var result = new ValidationResult { Profile = profile };

        // Quick profile: schema validation only
        ValidateSchema(manifest, result);

        // Standard profile: schema + semantic
        if (profile is "standard" or "strict" or "publish-ready")
        {
            ValidateSemantic(manifest, result);
        }

        result.Passed = !result.Issues.Any(i => i.Severity == "error");
        return result;
    }

    private void ValidateSchema(ProjectManifest manifest, ValidationResult result)
    {
        var projectRoot = manifest.ProjectRoot;

        // Validate PBIR JSON files
        if (manifest.Report != null)
        {
            var reportPath = Path.Combine(projectRoot, manifest.Report.Path);

            // Validate page.json files
            var pagesDir = Path.Combine(reportPath, "definition", "pages");
            if (Directory.Exists(pagesDir))
            {
                foreach (var pageDir in Directory.GetDirectories(pagesDir))
                {
                    var pageJson = Path.Combine(pageDir, "page.json");
                    if (File.Exists(pageJson))
                    {
                        ValidateJsonFile(pageJson, projectRoot, result, requiredFields: new[] { "name" });
                    }

                    var visualsDir = Path.Combine(pageDir, "visuals");
                    if (Directory.Exists(visualsDir))
                    {
                        foreach (var visualFile in Directory.GetFiles(visualsDir, "*.json"))
                        {
                            ValidateVisualFile(visualFile, projectRoot, result);
                        }
                        foreach (var vDir in Directory.GetDirectories(visualsDir))
                        {
                            var vFile = Path.Combine(vDir, "visual.json");
                            if (File.Exists(vFile))
                                ValidateVisualFile(vFile, projectRoot, result);
                        }
                    }
                }
            }
        }

        // Validate TMDL syntax
        if (manifest.Model != null)
        {
            var modelPath = Path.Combine(projectRoot, manifest.Model.Path);
            var tablesDir = Path.Combine(modelPath, "definition", "tables");
            if (Directory.Exists(tablesDir))
            {
                foreach (var tmdlFile in Directory.GetFiles(tablesDir, "*.tmdl"))
                {
                    ValidateTmdlSyntax(tmdlFile, projectRoot, result);
                }
            }
        }
    }

    private void ValidateSemantic(ProjectManifest manifest, ValidationResult result)
    {
        if (manifest.Report == null || manifest.Model == null) return;

        // Build model field index
        var modelFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var modelPath = Path.Combine(manifest.ProjectRoot, manifest.Model.Path);
        var tablesDir = Path.Combine(modelPath, "definition", "tables");

        if (Directory.Exists(tablesDir))
        {
            foreach (var tmdlFile in Directory.GetFiles(tablesDir, "*.tmdl"))
            {
                try
                {
                    var content = File.ReadAllText(tmdlFile);
                    var tableDef = TmdlParser.ParseTable(content, Path.GetFileName(tmdlFile));

                    foreach (var col in tableDef.Columns)
                        modelFields.Add($"{tableDef.Name}.{col.Name}");
                    foreach (var msr in tableDef.Measures)
                        modelFields.Add($"{tableDef.Name}.{msr.Name}");
                }
                catch { /* skip unparseable files */ }
            }
        }

        // Check visual field references
        var reportPath = Path.Combine(manifest.ProjectRoot, manifest.Report.Path);
        var pagesDir = Path.Combine(reportPath, "definition", "pages");
        if (Directory.Exists(pagesDir))
        {
            foreach (var pageDir in Directory.GetDirectories(pagesDir))
            {
                var visualsDir = Path.Combine(pageDir, "visuals");
                if (!Directory.Exists(visualsDir)) continue;

                foreach (var visualFile in Directory.GetFiles(visualsDir, "*.json"))
                {
                    CheckFieldReferences(visualFile, manifest.ProjectRoot, modelFields, result);
                }
                foreach (var vDir in Directory.GetDirectories(visualsDir))
                {
                    var vFile = Path.Combine(vDir, "visual.json");
                    if (File.Exists(vFile))
                        CheckFieldReferences(vFile, manifest.ProjectRoot, modelFields, result);
                }
            }
        }

        // Check for duplicate measure names
        CheckDuplicateMeasures(manifest, result);
    }

    private void CheckFieldReferences(string visualFile, string projectRoot, HashSet<string> modelFields, ValidationResult result)
    {
        try
        {
            var json = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(visualFile));

            // Simplified dataRoles format: field references are exact Table.Column matches
            if (json.TryGetProperty("dataRoles", out var dataRoles))
            {
                foreach (var role in dataRoles.EnumerateObject())
                {
                    if (role.Value.TryGetProperty("source", out var source))
                    {
                        var field = source.GetString();
                        if (string.IsNullOrEmpty(field))
                        {
                            result.Issues.Add(new ValidationIssue
                            {
                                RuleId = "PBI-VALD-002",
                                Severity = "warning",
                                Message = $"Visual has null or empty field reference in data role '{role.Name}'",
                                File = GetRelativePath(projectRoot, visualFile)
                            });
                        }
                        else if (!modelFields.Contains(field))
                        {
                            result.Issues.Add(new ValidationIssue
                            {
                                RuleId = "PBI-VALD-002",
                                Severity = "error",
                                Message = $"Visual references non-existent field '{field}'",
                                File = GetRelativePath(projectRoot, visualFile)
                            });
                        }
                    }
                }
            }

            // PBIR queryState: queryRef values are internal aliases that may not match
            // TMDL column names exactly (e.g. pre-rename names, aggregates, hierarchies).
            // Report as warnings, not errors.
            if (json.TryGetProperty("visual", out var visual)
                && visual.TryGetProperty("query", out var query)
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
                                var field = queryRef.GetString();
                                if (!string.IsNullOrEmpty(field) && !modelFields.Contains(field))
                                {
                                    result.Issues.Add(new ValidationIssue
                                    {
                                        RuleId = "PBI-VALD-002",
                                        Severity = "warning",
                                        Message = $"Visual queryRef '{field}' does not match a known model field",
                                        File = GetRelativePath(projectRoot, visualFile)
                                    });
                                }
                            }
                        }
                    }
                }
            }
        }
        catch { /* skip invalid files */ }
    }

    private void CheckDuplicateMeasures(ProjectManifest manifest, ValidationResult result)
    {
        if (manifest.Model == null) return;

        var measureNames = new Dictionary<string, string>();
        var modelPath = Path.Combine(manifest.ProjectRoot, manifest.Model.Path);
        var tablesDir = Path.Combine(modelPath, "definition", "tables");

        if (!Directory.Exists(tablesDir)) return;

        foreach (var tmdlFile in Directory.GetFiles(tablesDir, "*.tmdl"))
        {
            try
            {
                var content = File.ReadAllText(tmdlFile);
                var tableDef = TmdlParser.ParseTable(content, Path.GetFileName(tmdlFile));
                foreach (var msr in tableDef.Measures)
                {
                    if (measureNames.ContainsKey(msr.Name))
                    {
                        result.Issues.Add(new ValidationIssue
                        {
                            RuleId = "PBI-VALD-003",
                            Severity = "error",
                            Message = $"Duplicate measure name '{msr.Name}' (also in {measureNames[msr.Name]})",
                            File = GetRelativePath(manifest.ProjectRoot, tmdlFile)
                        });
                    }
                    else
                    {
                        measureNames[msr.Name] = Path.GetFileNameWithoutExtension(tmdlFile);
                    }
                }
            }
            catch { /* skip */ }
        }
    }

    private void ValidateVisualFile(string filePath, string projectRoot, ValidationResult result)
    {
        try
        {
            var content = File.ReadAllText(filePath);
            var json = JsonSerializer.Deserialize<JsonElement>(content);

            // Require position at top level
            if (!json.TryGetProperty("position", out _))
            {
                result.Issues.Add(new ValidationIssue
                {
                    RuleId = "PBI-VALD-004",
                    Severity = "error",
                    Message = "Missing required field 'position'",
                    File = GetRelativePath(projectRoot, filePath)
                });
            }

            // Visual groups (layout containers) are valid without a visual type
            if (json.TryGetProperty("visualGroup", out _))
            {
                return;
            }

            // Accept either top-level "type" or PBIR nested "visual.visualType"
            bool hasTopLevelType = json.TryGetProperty("type", out _);
            bool hasPbirVisualType = json.TryGetProperty("visual", out var visualProp)
                && visualProp.ValueKind == JsonValueKind.Object
                && visualProp.TryGetProperty("visualType", out _);

            if (!hasTopLevelType && !hasPbirVisualType)
            {
                result.Issues.Add(new ValidationIssue
                {
                    RuleId = "PBI-VALD-004",
                    Severity = "error",
                    Message = "Missing required field 'type' (expected top-level 'type' or nested 'visual.visualType')",
                    File = GetRelativePath(projectRoot, filePath)
                });
            }
        }
        catch (JsonException ex)
        {
            result.Issues.Add(new ValidationIssue
            {
                RuleId = "PBI-VALD-005",
                Severity = "error",
                Message = $"Invalid JSON: {ex.Message}",
                File = GetRelativePath(projectRoot, filePath)
            });
        }
    }

    private void ValidateJsonFile(string filePath, string projectRoot, ValidationResult result, string[]? requiredFields = null)
    {
        try
        {
            var content = File.ReadAllText(filePath);
            var json = JsonSerializer.Deserialize<JsonElement>(content);

            if (requiredFields != null)
            {
                foreach (var field in requiredFields)
                {
                    if (!json.TryGetProperty(field, out _))
                    {
                        result.Issues.Add(new ValidationIssue
                        {
                            RuleId = "PBI-VALD-004",
                            Severity = "error",
                            Message = $"Missing required field '{field}'",
                            File = GetRelativePath(projectRoot, filePath)
                        });
                    }
                }
            }
        }
        catch (JsonException ex)
        {
            result.Issues.Add(new ValidationIssue
            {
                RuleId = "PBI-VALD-005",
                Severity = "error",
                Message = $"Invalid JSON: {ex.Message}",
                File = GetRelativePath(projectRoot, filePath)
            });
        }
    }

    private void ValidateTmdlSyntax(string filePath, string projectRoot, ValidationResult result)
    {
        try
        {
            var content = File.ReadAllText(filePath);
            TmdlParser.ParseTable(content, Path.GetFileName(filePath));
        }
        catch (TmdlParseException ex)
        {
            result.Issues.Add(new ValidationIssue
            {
                RuleId = "PBI-VALD-006",
                Severity = "error",
                Message = ex.Message,
                File = GetRelativePath(projectRoot, filePath)
            });
        }
    }

    private static string GetRelativePath(string basePath, string fullPath)
    {
        var baseUri = new Uri(basePath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
        var fullUri = new Uri(fullPath);
        return Uri.UnescapeDataString(baseUri.MakeRelativeUri(fullUri).ToString().Replace('/', Path.DirectorySeparatorChar));
    }
}
