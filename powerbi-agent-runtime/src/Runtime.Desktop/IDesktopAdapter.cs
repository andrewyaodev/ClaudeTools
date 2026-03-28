namespace PowerBIAgent.Runtime.Desktop;

/// <summary>
/// Adapter for interacting with Power BI Desktop for preview and screenshots.
/// </summary>
public interface IDesktopAdapter
{
    /// <summary>Opens a project in Power BI Desktop.</summary>
    Task<IDesktopSession> OpenAsync(string pbipPath);
}

/// <summary>
/// Represents an active Power BI Desktop session.
/// </summary>
public interface IDesktopSession : IAsyncDisposable
{
    /// <summary>Takes a screenshot of the specified page.</summary>
    Task<byte[]> CaptureScreenshotAsync(string pageName);

    /// <summary>Refreshes the Desktop view after file changes.</summary>
    Task RefreshAsync();
}
