using Infastructure.BusinessLogic.Replication;

namespace Replica.Tests;

[TestClass]
public sealed class ReplicaFailoverRouterTests
{
    [TestMethod]
    public void Select_UsesPrimary_WhenBothInstancesAreAvailable()
    {
        var router = new ReplicaFailoverRouter();

        var selected = router.Select();

        Assert.AreEqual(DataInstance.Primary, selected);
    }

    [TestMethod]
    public void Select_UsesReplica_WhenPrimaryFails()
    {
        var router = new ReplicaFailoverRouter();
        router.SetAvailability(DataInstance.Primary, false);

        var selected = router.Select();

        Assert.AreEqual(DataInstance.Replica, selected);
    }

    [TestMethod]
    public void Select_ThrowsClearError_WhenBothInstancesAreUnavailable()
    {
        var router = new ReplicaFailoverRouter();
        router.SetAvailability(DataInstance.Primary, false);
        router.SetAvailability(DataInstance.Replica, false);

        var exception = Assert.ThrowsExactly<ReplicaUnavailableException>(() => router.Select());

        StringAssert.Contains(exception.Message, "Primary and Replica");
    }

    [TestMethod]
    public void RestorePrimary_ReturnsRoutingToPrimary()
    {
        var router = new ReplicaFailoverRouter();
        router.SetAvailability(DataInstance.Primary, false);
        router.Select();

        router.SetAvailability(DataInstance.Primary, true);

        Assert.AreEqual(DataInstance.Primary, router.Select());
    }

    [TestMethod]
    public void GetStatus_ReportsBothInstancesAndSelectedInstance()
    {
        var router = new ReplicaFailoverRouter();
        router.SetAvailability(DataInstance.Primary, false);

        var status = router.GetStatus();

        Assert.IsFalse(status.PrimaryAvailable);
        Assert.IsTrue(status.ReplicaAvailable);
        Assert.AreEqual(DataInstance.Replica, status.ActiveInstance);
    }
}
