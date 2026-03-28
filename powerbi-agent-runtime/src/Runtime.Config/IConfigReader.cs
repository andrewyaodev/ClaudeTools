namespace PowerBIAgent.Runtime.Config;

/// <summary>
/// Reads layered configuration from built-in defaults, user-level, and project-level sources.
/// </summary>
public interface IConfigReader
{
    /// <summary>Gets the merged feature flags for the current context.</summary>
    FeatureFlags GetFeatureFlags(string? projectRoot = null);

    /// <summary>Gets a typed configuration value by key.</summary>
    T GetValue<T>(string key, T defaultValue);

    /// <summary>Gets the session idle timeout in minutes.</summary>
    int GetSessionTimeoutMinutes();
}

/// <summary>
/// Feature flags controlling which capabilities are enabled.
/// </summary>
public class FeatureFlags
{
    /// <summary>Whether PBIR format editing is enabled.</summary>
    public bool PbirEnabled { get; set; } = true;

    /// <summary>Whether TMDL format editing is enabled.</summary>
    public bool TmdlEnabled { get; set; } = true;

    /// <summary>Whether Desktop fallback for preview/screenshots is enabled.</summary>
    public bool DesktopFallbackEnabled { get; set; } = false;

    /// <summary>Whether automatic validation runs after writes.</summary>
    public bool AutoValidateOnWrite { get; set; } = true;

    /// <summary>Whether screenshot diff comparison is enabled.</summary>
    public bool ScreenshotDiffEnabled { get; set; } = false;
}
