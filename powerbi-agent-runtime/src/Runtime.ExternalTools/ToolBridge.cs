using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.ExternalTools;

/// <summary>
/// Default implementation of IToolBridge.
/// External tool integration (BPA, DAX formatters) is not yet available.
/// </summary>
public class ToolBridge : IToolBridge
{
    /// <inheritdoc />
    public Task<ToolResult> InvokeAsync(string toolName, Dictionary<string, string> parameters)
    {
        throw new AgentException("PBI-EXEC-004",
            $"External tool '{toolName}' is not yet available. Tool bridge requires configuration.");
    }
}
