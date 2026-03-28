using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.Desktop;

/// <summary>
/// Default implementation of IDesktopAdapter.
/// Desktop integration requires Power BI Desktop to be installed and is not yet available.
/// </summary>
public class DesktopAdapter : IDesktopAdapter
{
    /// <inheritdoc />
    public Task<IDesktopSession> OpenAsync(string pbipPath)
    {
        throw new AgentException("PBI-EXEC-003",
            "Desktop adapter is not yet available. Power BI Desktop integration requires a future release.");
    }
}
