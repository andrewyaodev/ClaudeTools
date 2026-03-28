namespace PowerBIAgent.Runtime.Publish;

/// <summary>
/// Adapter for publishing reports to Power BI Service.
/// </summary>
public interface IPublishAdapter
{
    /// <summary>Publishes a report to the specified workspace.</summary>
    Task<PublishResult> PublishAsync(string projectRoot, string workspaceName);
}

/// <summary>
/// Result of a publish operation.
/// </summary>
public class PublishResult
{
    /// <summary>Whether publish succeeded.</summary>
    public bool Success { get; set; }

    /// <summary>URL of the published report.</summary>
    public string? ReportUrl { get; set; }

    /// <summary>Error message if publish failed.</summary>
    public string? ErrorMessage { get; set; }
}
