namespace PowerBIAgent.Runtime.Core.Errors;

/// <summary>
/// Central catalog of all structured error codes used by the Power BI Agent.
/// Each code follows the format PBI-{DOMAIN}-{NUMBER}.
/// </summary>
public static class ErrorCatalog
{
    /// <summary>All registered error definitions.</summary>
    public static IReadOnlyList<ErrorDefinition> All => _errors;

    private static readonly List<ErrorDefinition> _errors = new()
    {
        // Project errors (PBI-PROJ-xxx)
        new("PBI-PROJ-001", "No .pbip file found", "error", "Ensure the directory contains a valid .pbip file"),
        new("PBI-PROJ-002", "Invalid project structure", "error", "Check that the project has Report and SemanticModel folders"),
        new("PBI-PROJ-003", "Concurrent session conflict", "error", "Close the existing session before opening a new one"),

        // Session errors (PBI-SESS-xxx)
        new("PBI-SESS-001", "Backup not found", "error", "Verify the backup ID exists in .agent/sessions/"),
        new("PBI-SESS-002", "Session not found", "error", "Create a session with project.open before calling this operation"),
        new("PBI-SESS-003", "Session timed out", "warning", "Sessions expire after the configured timeout period"),

        // TMDL errors (PBI-TMDL-xxx)
        new("PBI-TMDL-001", "TMDL syntax error", "error", "Check indentation and keyword usage in the .tmdl file"),
        new("PBI-TMDL-002", "Duplicate measure name", "error", "Use a unique name for the measure"),
        new("PBI-TMDL-003", "Table not found", "error", "Verify the table name matches an existing .tmdl file"),

        // PBIR errors (PBI-PBIR-xxx)
        new("PBI-PBIR-001", "PBIR schema validation failed", "error", "Check required fields in page/visual JSON files"),
        new("PBI-PBIR-002", "Bad field reference in visual", "error", "Update the visual to reference an existing model field"),
        new("PBI-PBIR-003", "Duplicate page ID", "error", "Use a unique page name"),
        new("PBI-PBIR-004", "Read-only file modification attempted", "error", "This file cannot be modified by the agent"),

        // Validation errors (PBI-VALD-xxx)
        new("PBI-VALD-001", "Validation session error", "error", "Ensure a valid session exists"),
        new("PBI-VALD-002", "Non-existent field reference", "error", "Update visual bindings to reference existing model fields"),
        new("PBI-VALD-003", "Duplicate measure name across model", "error", "Rename one of the duplicate measures"),
        new("PBI-VALD-004", "Missing required JSON field", "error", "Add the missing required field to the JSON file"),
        new("PBI-VALD-005", "Invalid JSON syntax", "error", "Fix the JSON syntax error in the file"),
        new("PBI-VALD-006", "TMDL syntax validation failed", "error", "Fix the TMDL syntax error"),

        // Execution errors (PBI-EXEC-xxx)
        new("PBI-EXEC-001", "Step type not implemented", "error", "This operation type is not yet supported"),
        new("PBI-EXEC-002", "Precondition failed", "error", "Check that all preconditions are met before executing"),

        // Config errors (PBI-CONF-xxx)
        new("PBI-CONF-001", "Invalid configuration", "warning", "Check the config file for valid JSON and expected values"),

        // MCP errors (PBI-MCP-xxx)
        new("PBI-MCP-001", "Invalid tool parameters", "error", "Check the tool's input schema for required parameters"),
        new("PBI-MCP-002", "Runtime connection failed", "error", "Ensure the runtime host is running"),
    };

    /// <summary>Looks up an error definition by code.</summary>
    public static ErrorDefinition? GetByCode(string errorCode)
    {
        return _errors.FirstOrDefault(e => e.Code == errorCode);
    }
}

/// <summary>
/// Defines a structured error code with message template and recovery guidance.
/// </summary>
public record ErrorDefinition(
    string Code,
    string MessageTemplate,
    string Severity,
    string RecoverySuggestion
);
