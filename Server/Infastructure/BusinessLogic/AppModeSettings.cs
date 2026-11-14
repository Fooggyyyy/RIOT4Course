namespace Infastructure.BusinessLogic;

public static class AppModeSettings
{
    public const string EnvironmentVariableName = "APP_MODE";
    public const string DefaultMode = "default";

    public static string GetMode() =>
        Environment.GetEnvironmentVariable(EnvironmentVariableName)
        ?? DefaultMode;
}
