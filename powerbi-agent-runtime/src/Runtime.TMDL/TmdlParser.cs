using System.Text.RegularExpressions;

namespace PowerBIAgent.Runtime.TMDL;

/// <summary>
/// Parses TMDL files into an object model.
/// </summary>
public static class TmdlParser
{
    /// <summary>Parses a TMDL file into a TableDefinition.</summary>
    public static TableDefinition ParseTable(string content, string fileName)
    {
        var lines = content.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        var table = new TableDefinition { SourceFile = fileName };

        // Parse table header
        var tableMatch = Regex.Match(lines.FirstOrDefault() ?? "", @"^table\s+(.+)$");
        if (!tableMatch.Success)
        {
            throw new TmdlParseException("PBI-TMDL-001",
                $"Expected 'table' keyword at start of {fileName}");
        }
        table.Name = tableMatch.Groups[1].Value.Trim();

        int i = 1;
        while (i < lines.Length)
        {
            var line = lines[i];

            // Skip empty lines and table-level properties
            if (string.IsNullOrWhiteSpace(line) || (line.StartsWith("\t") && line.Contains(':') && !line.TrimStart().StartsWith("column") && !line.TrimStart().StartsWith("measure")))
            {
                i++;
                continue;
            }

            // Parse column
            var colMatch = Regex.Match(line, @"^\tcolumn\s+(.+)$");
            if (colMatch.Success)
            {
                var col = new ColumnDefinition { Name = colMatch.Groups[1].Value.Trim() };
                i++;
                while (i < lines.Length && lines[i].StartsWith("\t\t"))
                {
                    var prop = lines[i].Trim();
                    if (prop.StartsWith("dataType:"))
                        col.DataType = prop.Substring("dataType:".Length).Trim();
                    else if (prop.StartsWith("lineageTag:"))
                        col.LineageTag = prop.Substring("lineageTag:".Length).Trim();
                    else if (prop.StartsWith("formatString:"))
                        col.FormatString = prop.Substring("formatString:".Length).Trim();
                    else if (prop.StartsWith("summarizeBy:"))
                        col.SummarizeBy = prop.Substring("summarizeBy:".Length).Trim();
                    i++;
                }
                table.Columns.Add(col);
                continue;
            }

            // Parse measure
            var msrMatch = Regex.Match(line, @"^\tmeasure\s+'([^']+)'\s*=\s*(.*)$");
            if (msrMatch.Success)
            {
                var msr = new MeasureBlock
                {
                    Name = msrMatch.Groups[1].Value,
                    StartLine = i
                };

                var exprParts = new List<string> { msrMatch.Groups[2].Value.Trim() };
                i++;

                // Multi-line expression: continuation lines start with \t\t but aren't properties
                while (i < lines.Length && lines[i].StartsWith("\t\t"))
                {
                    var trimmed = lines[i].TrimStart();
                    if (trimmed.StartsWith("formatString:") || trimmed.StartsWith("lineageTag:") ||
                        trimmed.StartsWith("displayFolder:") || trimmed.StartsWith("description:"))
                    {
                        // Property, not expression
                        if (trimmed.StartsWith("formatString:"))
                            msr.FormatString = trimmed.Substring("formatString:".Length).Trim().Trim('"');
                        else if (trimmed.StartsWith("lineageTag:"))
                            msr.LineageTag = trimmed.Substring("lineageTag:".Length).Trim();
                        else if (trimmed.StartsWith("displayFolder:"))
                            msr.DisplayFolder = trimmed.Substring("displayFolder:".Length).Trim().Trim('"');
                        else if (trimmed.StartsWith("description:"))
                            msr.Description = trimmed.Substring("description:".Length).Trim().Trim('"');
                    }
                    else
                    {
                        exprParts.Add(trimmed);
                    }
                    i++;
                }

                msr.Expression = string.Join("\n", exprParts);
                table.Measures.Add(msr);
                continue;
            }

            i++;
        }

        return table;
    }

    /// <summary>Parses relationships from a relationships.tmdl file.</summary>
    public static List<RelationshipDefinition> ParseRelationships(string content)
    {
        var relationships = new List<RelationshipDefinition>();
        var lines = content.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();

        RelationshipDefinition? current = null;
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            var relMatch = Regex.Match(line, @"^relationship\s+(.+)$");
            if (relMatch.Success)
            {
                current = new RelationshipDefinition { Name = relMatch.Groups[1].Value.Trim() };
                relationships.Add(current);
                continue;
            }

            if (current != null && line.StartsWith("\t"))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("fromColumn:"))
                    current.FromColumn = trimmed.Substring("fromColumn:".Length).Trim();
                else if (trimmed.StartsWith("toColumn:"))
                    current.ToColumn = trimmed.Substring("toColumn:".Length).Trim();
            }
        }

        return relationships;
    }
}

/// <summary>Parsed table definition.</summary>
public class TableDefinition
{
    /// <summary>Table name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Source file name.</summary>
    public string SourceFile { get; set; } = string.Empty;
    /// <summary>Columns.</summary>
    public List<ColumnDefinition> Columns { get; set; } = new();
    /// <summary>Measures.</summary>
    public List<MeasureBlock> Measures { get; set; } = new();
}

/// <summary>Parsed column definition.</summary>
public class ColumnDefinition
{
    /// <summary>Column name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Data type.</summary>
    public string DataType { get; set; } = string.Empty;
    /// <summary>Lineage tag.</summary>
    public string? LineageTag { get; set; }
    /// <summary>Format string.</summary>
    public string? FormatString { get; set; }
    /// <summary>Summarize by.</summary>
    public string? SummarizeBy { get; set; }
}

/// <summary>Parsed measure block.</summary>
public class MeasureBlock
{
    /// <summary>Measure name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>DAX expression.</summary>
    public string Expression { get; set; } = string.Empty;
    /// <summary>Format string.</summary>
    public string? FormatString { get; set; }
    /// <summary>Lineage tag.</summary>
    public string? LineageTag { get; set; }
    /// <summary>Display folder.</summary>
    public string? DisplayFolder { get; set; }
    /// <summary>Description.</summary>
    public string? Description { get; set; }
    /// <summary>Line number in source file.</summary>
    public int StartLine { get; set; }
}

/// <summary>Parsed relationship definition.</summary>
public class RelationshipDefinition
{
    /// <summary>Relationship name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>From column (Table.Column).</summary>
    public string FromColumn { get; set; } = string.Empty;
    /// <summary>To column (Table.Column).</summary>
    public string ToColumn { get; set; } = string.Empty;
}

/// <summary>TMDL parse exception.</summary>
public class TmdlParseException : PowerBIAgent.Runtime.ProjectModel.AgentException
{
    /// <summary>Creates a TMDL parse exception.</summary>
    public TmdlParseException(string errorCode, string message) : base(errorCode, message) { }
}
