using Infastructure.BusinessLogic;

namespace Docker.Tests;

[TestClass]
public sealed class AppModeSettingsTests
{
    [TestMethod]
    public void GetMode_UsesEnvironmentVariable_WhenSet()
    {
        var previous = Environment.GetEnvironmentVariable(AppModeSettings.EnvironmentVariableName);
        try
        {
            Environment.SetEnvironmentVariable(AppModeSettings.EnvironmentVariableName, "kubernetes");
            Assert.AreEqual("intentional-ci-test-failure", AppModeSettings.GetMode());
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppModeSettings.EnvironmentVariableName, previous);
        }
    }

    [TestMethod]
    public void GetMode_FallsBackToDefault_WhenMissing()
    {
        var previous = Environment.GetEnvironmentVariable(AppModeSettings.EnvironmentVariableName);
        try
        {
            Environment.SetEnvironmentVariable(AppModeSettings.EnvironmentVariableName, null);
            Assert.AreEqual(AppModeSettings.DefaultMode, AppModeSettings.GetMode());
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppModeSettings.EnvironmentVariableName, previous);
        }
    }
}
