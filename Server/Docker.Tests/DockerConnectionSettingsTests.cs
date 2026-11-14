using Infastructure.BusinessLogic.Docker;

namespace Docker.Tests;

[TestClass]
public sealed class DockerConnectionSettingsTests
{
    [TestMethod]
    public void BuildSqlConnection_UsesServiceHost_NotLocalhost()
    {
        var connection = DockerConnectionSettings.BuildSqlConnection(
            "sqlserver",
            1433,
            "DeliveryDbPrimary",
            "sa",
            "YourStrongPassword123!");

        Assert.IsTrue(DockerConnectionSettings.UsesContainerHost(connection, "sqlserver"));
        Assert.IsFalse(DockerConnectionSettings.UsesLocalhost(connection));
        StringAssert.Contains(connection, "DeliveryDbPrimary");
    }

    [TestMethod]
    public void LocalhostConnection_IsDetected()
    {
        var local = "Server=localhost;Database=DeliveryDbPrimary;User Id=sa;Password=x;TrustServerCertificate=True";
        Assert.IsTrue(DockerConnectionSettings.UsesLocalhost(local));
        Assert.IsFalse(DockerConnectionSettings.UsesContainerHost(local, "sqlserver"));
    }

    [TestMethod]
    public void ReplicaConnection_CanTargetSameSqlService()
    {
        var primary = DockerConnectionSettings.BuildSqlConnection(
            "sqlserver", 1433, "DeliveryDbPrimary", "sa", "pwd");
        var replica = DockerConnectionSettings.BuildSqlConnection(
            "sqlserver", 1433, "DeliveryDbReplica", "sa", "pwd");

        Assert.IsTrue(DockerConnectionSettings.UsesContainerHost(primary, "sqlserver"));
        Assert.IsTrue(DockerConnectionSettings.UsesContainerHost(replica, "sqlserver"));
        Assert.AreNotEqual(primary, replica);
    }

    [TestMethod]
    public void InvalidEmptyConnection_IsRejected()
    {
        Assert.IsFalse(DockerConnectionSettings.UsesLocalhost(""));
        Assert.IsFalse(DockerConnectionSettings.UsesContainerHost("", "sqlserver"));
    }
}
