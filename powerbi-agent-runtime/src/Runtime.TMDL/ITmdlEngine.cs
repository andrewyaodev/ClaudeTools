using PowerBIAgent.Runtime.Core;
using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.TMDL;

/// <summary>
/// Engine for reading and modifying TMDL semantic model definitions.
/// </summary>
public interface ITmdlEngine
{
    /// <summary>Returns a structured description of the semantic model.</summary>
    Task<ModelSummary> DescribeModelAsync(ProjectManifest manifest);

    /// <summary>Creates a new measure in the specified table.</summary>
    Task<PatchSet> CreateMeasureAsync(string projectRoot, string tableName, MeasureDefinition measure);

    /// <summary>Creates a new measure, optionally skipping the disk write.</summary>
    Task<PatchSet> CreateMeasureAsync(string projectRoot, string tableName, MeasureDefinition measure, bool applyToDisk);
}

/// <summary>
/// Structured summary of a semantic model.
/// </summary>
public class ModelSummary
{
    /// <summary>Tables in the model.</summary>
    public List<TableSummary> Tables { get; set; } = new();

    /// <summary>Relationships between tables.</summary>
    public List<RelationshipSummary> Relationships { get; set; } = new();
}

/// <summary>
/// Summary of a single table.
/// </summary>
public class TableSummary
{
    /// <summary>Table name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Columns in the table.</summary>
    public List<ColumnSummary> Columns { get; set; } = new();

    /// <summary>Measures in the table.</summary>
    public List<MeasureSummary> Measures { get; set; } = new();
}

/// <summary>
/// Summary of a column.
/// </summary>
public class ColumnSummary
{
    /// <summary>Column name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Data type.</summary>
    public string DataType { get; set; } = string.Empty;
}

/// <summary>
/// Summary of a measure.
/// </summary>
public class MeasureSummary
{
    /// <summary>Measure name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>DAX expression.</summary>
    public string Expression { get; set; } = string.Empty;

    /// <summary>Format string.</summary>
    public string? FormatString { get; set; }
}

/// <summary>
/// Summary of a relationship.
/// </summary>
public class RelationshipSummary
{
    /// <summary>From column (Table.Column).</summary>
    public string FromColumn { get; set; } = string.Empty;

    /// <summary>To column (Table.Column).</summary>
    public string ToColumn { get; set; } = string.Empty;
}

/// <summary>
/// Definition for creating a new measure.
/// </summary>
public class MeasureDefinition
{
    /// <summary>Measure name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>DAX expression.</summary>
    public string Expression { get; set; } = string.Empty;

    /// <summary>Format string.</summary>
    public string? FormatString { get; set; }

    /// <summary>Display folder.</summary>
    public string? DisplayFolder { get; set; }

    /// <summary>Description.</summary>
    public string? Description { get; set; }
}
