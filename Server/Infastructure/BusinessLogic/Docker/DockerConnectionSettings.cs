namespace Infastructure.BusinessLogic.Docker;

/// <summary>
/// Helpers for validating Docker-oriented connection settings (Lab 8).
/// </summary>
public static class DockerConnectionSettings
{
    public static bool UsesContainerHost(string connectionString, string expectedHost)
    {
        if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(expectedHost))
            return false;

        return connectionString.Contains($"Server={expectedHost}", StringComparison.OrdinalIgnoreCase)
            || connectionString.Contains($"Server={expectedHost},", StringComparison.OrdinalIgnoreCase)
            || connectionString.Contains($"Data Source={expectedHost}", StringComparison.OrdinalIgnoreCase);
    }

    public static bool UsesLocalhost(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return false;

        return connectionString.Contains("Server=localhost", StringComparison.OrdinalIgnoreCase)
            || connectionString.Contains("Data Source=localhost", StringComparison.OrdinalIgnoreCase)
            || connectionString.Contains("Server=127.0.0.1", StringComparison.OrdinalIgnoreCase);
    }

    public static string BuildSqlConnection(
        string host,
        int port,
        string database,
        string userId,
        string password) =>
        $"Server={host},{port};Database={database};User Id={userId};Password={password};TrustServerCertificate=True";
}
