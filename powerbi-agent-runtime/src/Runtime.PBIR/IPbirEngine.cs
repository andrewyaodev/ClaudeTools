using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.PBIR;

/// <summary>
/// Engine for reading and modifying PBIR report definitions.
/// </summary>
public interface IPbirEngine
{
    /// <summary>Returns a structured summary of the report.</summary>
    Task<ReportSummary> DescribeReportAsync(ProjectManifest manifest);

    /// <summary>Generates a new page with the specified layout and visuals.</summary>
    Task<PatchSet> GeneratePageAsync(string projectRoot, string pageName, string layout, List<VisualSpec> visuals);

    /// <summary>Generates a new page, optionally skipping the disk write.</summary>
    Task<PatchSet> GeneratePageAsync(string projectRoot, string pageName, string layout, List<VisualSpec> visuals, bool applyToDisk);
}

/// <summary>
/// Summary of a Power BI report's structure.
/// </summary>
public class ReportSummary
{
    /// <summary>Report format.</summary>
    public string Format { get; set; } = "PBIR";

    /// <summary>Pages in the report.</summary>
    public List<PageSummary> Pages { get; set; } = new();

    /// <summary>Theme information.</summary>
    public string? ThemeName { get; set; }
}

/// <summary>
/// Summary of a single report page.
/// </summary>
public class PageSummary
{
    /// <summary>Page identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Page display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Visuals on this page.</summary>
    public List<VisualSummary> Visuals { get; set; } = new();
}

/// <summary>
/// Summary of a single visual.
/// </summary>
public class VisualSummary
{
    /// <summary>Visual identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Visual type (e.g., clusteredBarChart, card).</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Visual title.</summary>
    public string? Title { get; set; }

    /// <summary>Position and size.</summary>
    public VisualPosition? Position { get; set; }

    /// <summary>Field bindings.</summary>
    public Dictionary<string, string> FieldBindings { get; set; } = new();
}

/// <summary>
/// Visual position on the canvas.
/// </summary>
public class VisualPosition
{
    /// <summary>X coordinate.</summary>
    public double X { get; set; }
    /// <summary>Y coordinate.</summary>
    public double Y { get; set; }
    /// <summary>Width.</summary>
    public double Width { get; set; }
    /// <summary>Height.</summary>
    public double Height { get; set; }
}

/// <summary>
/// Specification for a visual to be created.
/// </summary>
public class VisualSpec
{
    /// <summary>Visual type.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Visual title.</summary>
    public string? Title { get; set; }

    /// <summary>Field bindings by data role.</summary>
    public Dictionary<string, string> Fields { get; set; } = new();
}
