namespace PowerBIAgent.Runtime.ProjectModel;

/// <summary>
/// Scans a PBIP project directory and returns its manifest.
/// </summary>
public interface IProjectScanner
{
    /// <summary>Scans a directory and returns the project manifest.</summary>
    Task<ProjectManifest> ScanAsync(string projectPath);
}

/// <summary>
/// Describes the structure and capabilities of a scanned PBIP project.
/// </summary>
public class ProjectManifest
{
    /// <summary>Root directory of the project.</summary>
    public string ProjectRoot { get; set; } = string.Empty;

    /// <summary>Name of the .pbip file.</summary>
    public string PbipFile { get; set; } = string.Empty;

    /// <summary>Report metadata.</summary>
    public ReportInfo? Report { get; set; }

    /// <summary>Semantic model metadata.</summary>
    public ModelInfo? Model { get; set; }

    /// <summary>Feature flags from agent.config.json.</summary>
    public FeatureFlagsInfo? FeatureFlags { get; set; }

    /// <summary>Warnings encountered during scanning.</summary>
    public List<string> Warnings { get; set; } = new();
}

/// <summary>Report section of the manifest.</summary>
public class ReportInfo
{
    /// <summary>Path to the report folder.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Report format: PBIR or LEGACY.</summary>
    public string Format { get; set; } = "PBIR";

    /// <summary>Definition file name.</summary>
    public string DefinitionFile { get; set; } = string.Empty;

    /// <summary>Pages directory relative path.</summary>
    public string? PagesDir { get; set; }

    /// <summary>List of pages found.</summary>
    public List<PageInfo> Pages { get; set; } = new();

    /// <summary>Bookmarks directory.</summary>
    public string? BookmarksDir { get; set; }

    /// <summary>Theme file path.</summary>
    public string? ThemePath { get; set; }

    /// <summary>Schema version.</summary>
    public string? SchemaVersion { get; set; }
}

/// <summary>Page metadata.</summary>
public class PageInfo
{
    /// <summary>Page directory ID.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Page display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Path to the page directory.</summary>
    public string Path { get; set; } = string.Empty;
}

/// <summary>Semantic model section of the manifest.</summary>
public class ModelInfo
{
    /// <summary>Path to the semantic model folder.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Model format: TMDL or BIM.</summary>
    public string Format { get; set; } = "TMDL";

    /// <summary>Definition file name.</summary>
    public string DefinitionFile { get; set; } = string.Empty;

    /// <summary>Tables directory.</summary>
    public string? TablesDir { get; set; }

    /// <summary>List of table names.</summary>
    public List<string> Tables { get; set; } = new();

    /// <summary>Measures found in the model.</summary>
    public List<MeasureInfo> Measures { get; set; } = new();

    /// <summary>Schema version.</summary>
    public string? SchemaVersion { get; set; }
}

/// <summary>Measure metadata.</summary>
public class MeasureInfo
{
    /// <summary>Measure name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Table the measure belongs to.</summary>
    public string Table { get; set; } = string.Empty;

    /// <summary>DAX expression.</summary>
    public string Expression { get; set; } = string.Empty;
}

/// <summary>Feature flags from agent.config.json.</summary>
public class FeatureFlagsInfo
{
    /// <summary>PBIR editing enabled.</summary>
    public bool PbirEnabled { get; set; } = true;

    /// <summary>TMDL editing enabled.</summary>
    public bool TmdlEnabled { get; set; } = true;

    /// <summary>Desktop fallback enabled.</summary>
    public bool DesktopFallbackEnabled { get; set; } = false;
}
