using System.Text.Json;

namespace PowerBIAgent.Runtime.Config;

/// <summary>
/// Layered configuration reader: built-in defaults → user-level → project-level.
/// </summary>
public class ConfigReader : IConfigReader
{
    private static readonly string UserConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".pbi-agent", "runtime.config.json");

    /// <inheritdoc />
    public FeatureFlags GetFeatureFlags(string? projectRoot = null)
    {
        var flags = new FeatureFlags(); // defaults

        // User-level overrides
        ApplyFeatureFlags(UserConfigPath, flags);

        // Project-level overrides (check .agent/agent.config.json first, then root)
        if (projectRoot != null)
        {
            var agentDirConfig = Path.Combine(projectRoot, ".agent", "agent.config.json");
            var rootConfig = Path.Combine(projectRoot, "agent.config.json");
            if (File.Exists(agentDirConfig))
                ApplyFeatureFlags(agentDirConfig, flags);
            else
                ApplyFeatureFlags(rootConfig, flags);
        }

        return flags;
    }

    /// <inheritdoc />
    public T GetValue<T>(string key, T defaultValue)
    {
        if (TryReadConfigValue<T>(UserConfigPath, key, out var userVal))
            return userVal!;

        return defaultValue;
    }

    /// <inheritdoc />
    public int GetSessionTimeoutMinutes()
    {
        return GetValue("sessionTimeoutMinutes", 30);
    }

    private static void ApplyFeatureFlags(string configPath, FeatureFlags flags)
    {
        if (!File.Exists(configPath)) return;

        try
        {
            var json = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(configPath));

            if (json.TryGetProperty("featureFlags", out var ff))
            {
                if (ff.TryGetProperty("pbirEnabled", out var p)) flags.PbirEnabled = p.GetBoolean();
                if (ff.TryGetProperty("tmdlEnabled", out var t)) flags.TmdlEnabled = t.GetBoolean();
                if (ff.TryGetProperty("desktopFallbackEnabled", out var d)) flags.DesktopFallbackEnabled = d.GetBoolean();
                if (ff.TryGetProperty("autoValidateOnWrite", out var a)) flags.AutoValidateOnWrite = a.GetBoolean();
                if (ff.TryGetProperty("screenshotDiffEnabled", out var s)) flags.ScreenshotDiffEnabled = s.GetBoolean();
            }
            // Also support flat format (for agent.config.json)
            else
            {
                if (json.TryGetProperty("pbirEnabled", out var p)) flags.PbirEnabled = p.GetBoolean();
                if (json.TryGetProperty("tmdlEnabled", out var t)) flags.TmdlEnabled = t.GetBoolean();
                if (json.TryGetProperty("desktopFallbackEnabled", out var d)) flags.DesktopFallbackEnabled = d.GetBoolean();
                if (json.TryGetProperty("autoValidateOnWrite", out var a)) flags.AutoValidateOnWrite = a.GetBoolean();
                if (json.TryGetProperty("screenshotDiffEnabled", out var s)) flags.ScreenshotDiffEnabled = s.GetBoolean();
            }
        }
        catch { /* ignore malformed config files */ }
    }

    private static bool TryReadConfigValue<T>(string configPath, string key, out T? value)
    {
        value = default;
        if (!File.Exists(configPath)) return false;

        try
        {
            var json = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(configPath));
            if (json.TryGetProperty(key, out var val))
            {
                value = JsonSerializer.Deserialize<T>(val.GetRawText());
                return true;
            }
        }
        catch { /* ignore */ }

        return false;
    }
}
