using Xunit;

namespace PowerBIAgent.Tests.Unit;

public class SmokeTests
{
    [Fact]
    public void ProjectStructure_AllNamespacesAccessible()
    {
        // Verify all key types are accessible
        Assert.NotNull(typeof(Runtime.Config.IConfigReader));
        Assert.NotNull(typeof(Runtime.Audit.IAuditLogger));
        Assert.NotNull(typeof(Runtime.ProjectModel.IProjectScanner));
        Assert.NotNull(typeof(Runtime.Core.ISessionManager));
        Assert.NotNull(typeof(Runtime.Core.IExecutionEngine));
        Assert.NotNull(typeof(Runtime.PBIR.IPbirEngine));
        Assert.NotNull(typeof(Runtime.TMDL.ITmdlEngine));
        Assert.NotNull(typeof(Runtime.Validation.IValidationOrchestrator));
        Assert.NotNull(typeof(Runtime.ExternalTools.IToolBridge));
        Assert.NotNull(typeof(Runtime.Desktop.IDesktopAdapter));
        Assert.NotNull(typeof(Runtime.Publish.IPublishAdapter));
    }

    [Fact]
    public void FeatureFlags_DefaultValues()
    {
        var flags = new Runtime.Config.FeatureFlags();
        Assert.True(flags.PbirEnabled);
        Assert.True(flags.TmdlEnabled);
        Assert.False(flags.DesktopFallbackEnabled);
        Assert.True(flags.AutoValidateOnWrite);
        Assert.False(flags.ScreenshotDiffEnabled);
    }
}
