using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.Publish;

/// <summary>
/// Default implementation of IPublishAdapter.
/// Publishing to Power BI Service requires authentication and is not yet available.
/// </summary>
public class PublishAdapter : IPublishAdapter
{
    /// <inheritdoc />
    public Task<PublishResult> PublishAsync(string projectRoot, string workspaceName)
    {
        throw new AgentException("PBI-EXEC-005",
            $"Publish adapter is not yet available. Publishing to workspace '{workspaceName}' requires authentication setup.");
    }
}
