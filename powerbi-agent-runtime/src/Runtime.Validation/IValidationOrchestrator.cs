using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.Validation;

/// <summary>
/// Orchestrates validation across schema, semantic, and rules layers.
/// </summary>
public interface IValidationOrchestrator
{
    /// <summary>Validates the project at the specified profile level.</summary>
    Task<ValidationResult> ValidateAsync(string sessionId, string profile, string? scope = null);

    /// <summary>Validates a project directly from its manifest.</summary>
    ValidationResult ValidateProject(ProjectManifest manifest, string profile);
}

/// <summary>
/// Result of running the Validation Orchestrator.
/// </summary>
public class ValidationResult
{
    /// <summary>Whether validation passed with no errors.</summary>
    public bool Passed { get; set; }

    /// <summary>Validation profile used.</summary>
    public string Profile { get; set; } = "standard";

    /// <summary>Issues found during validation.</summary>
    public List<ValidationIssue> Issues { get; set; } = new();
}

/// <summary>
/// A single validation issue.
/// </summary>
public class ValidationIssue
{
    /// <summary>Rule identifier.</summary>
    public string RuleId { get; set; } = string.Empty;

    /// <summary>Issue severity.</summary>
    public string Severity { get; set; } = "error";

    /// <summary>Human-readable description.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>File where the issue was found.</summary>
    public string File { get; set; } = string.Empty;

    /// <summary>Line number (if applicable).</summary>
    public int? Line { get; set; }

    /// <summary>Whether an automatic fix is available.</summary>
    public bool AutoFixAvailable { get; set; }
}
