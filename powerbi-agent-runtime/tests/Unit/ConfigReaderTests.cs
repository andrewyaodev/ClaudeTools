using PowerBIAgent.Runtime.Config;
using Xunit;

namespace PowerBIAgent.Tests.Unit;

public class ConfigReaderTests : IDisposable
{
    private readonly string _testDir;

    public ConfigReaderTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"pbi-cfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    [Fact]
    public void DefaultValues_WhenNoConfigFilesExist()
    {
        var reader = new ConfigReader();
        var flags = reader.GetFeatureFlags(_testDir);

        Assert.True(flags.PbirEnabled);
        Assert.True(flags.TmdlEnabled);
        Assert.False(flags.DesktopFallbackEnabled);
        Assert.True(flags.AutoValidateOnWrite);
        Assert.False(flags.ScreenshotDiffEnabled);
    }

    [Fact]
    public void ProjectConfig_OverridesDefaults()
    {
        var configPath = Path.Combine(_testDir, "agent.config.json");
        File.WriteAllText(configPath, @"{
            ""pbirEnabled"": false,
            ""desktopFallbackEnabled"": true
        }");

        var reader = new ConfigReader();
        var flags = reader.GetFeatureFlags(_testDir);

        Assert.False(flags.PbirEnabled); // overridden
        Assert.True(flags.TmdlEnabled); // default
        Assert.True(flags.DesktopFallbackEnabled); // overridden
    }

    [Fact]
    public void SessionTimeout_DefaultIs30()
    {
        var reader = new ConfigReader();
        Assert.Equal(30, reader.GetSessionTimeoutMinutes());
    }

    private static void ValidateTemplatesAreValidJson()
    {
        // Validate the config templates
        var templatesDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory);
        // Templates are embedded in the project
    }
}
