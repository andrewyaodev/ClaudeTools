namespace PowerBIAgent.Runtime.ExternalTools;

/// <summary>
/// Bridge for invoking external tools (e.g., BPA, DAX formatters).
/// </summary>
public interface IToolBridge
{
    /// <summary>Invokes an external tool and returns its output.</summary>
    Task<ToolResult> InvokeAsync(string toolName, Dictionary<string, string> parameters);
}

/// <summary>
/// Result from an external tool invocation.
/// </summary>
public class ToolResult
{
    /// <summary>Whether the tool ran successfully.</summary>
    public bool Success { get; set; }

    /// <summary>Tool output.</summary>
    public string Output { get; set; } = string.Empty;

    /// <summary>Error message if the tool failed.</summary>
    public string? ErrorMessage { get; set; }
}
