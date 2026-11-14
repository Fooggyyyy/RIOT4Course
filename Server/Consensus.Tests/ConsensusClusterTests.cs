using Infastructure.BusinessLogic.Consensus;

namespace Consensus.Tests;

[TestClass]
public sealed class ConsensusClusterTests
{
    [TestMethod]
    public void CreatesFiveNodesWithUniqueIds()
    {
        var cluster = CreateCluster();

        var ids = cluster.GetNodes().Select(x => x.Id).ToArray();

        Assert.AreEqual(5, ids.Length);
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, ids);
        Assert.AreEqual(ids.Distinct().Count(), ids.Length);
    }

    [TestMethod]
    public void ElectsHighestAvailableNodeAsLeader()
    {
        var cluster = CreateCluster();

        Assert.AreEqual(5, cluster.CurrentLeaderId);
        Assert.AreEqual(1, cluster.GetNodes().Count(x => x.Role == "LEADER"));
    }

    [TestMethod]
    public void CannotKeepUnavailableNodeAsLeader()
    {
        var cluster = CreateCluster();
        cluster.SetNodeAvailability(5, false);

        Assert.AreEqual(4, cluster.CurrentLeaderId);
        Assert.IsTrue(cluster.GetNodes().Single(x => x.Id == 5).Status == "FAILED");
        Assert.AreEqual(1, cluster.GetNodes().Count(x => x.Role == "LEADER"));
    }

    [TestMethod]
    public void DetectsLeaderFailureViaHeartbeatAndReelects()
    {
        var cluster = CreateCluster();
        cluster.SetNodeAvailability(5, false);

        var probe = cluster.ProbeLeaderHeartbeat(1);

        Assert.AreEqual(4, cluster.CurrentLeaderId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(probe.Message));
    }

    [TestMethod]
    public void MajorityIsThreeForFiveNodes()
    {
        var cluster = CreateCluster();
        Assert.AreEqual(3, cluster.MajorityRequired);
    }

    [TestMethod]
    public void ConsensusAchievedWhenAllNodesAvailable()
    {
        var cluster = CreateCluster();

        var result = cluster.Propose("Completed");

        Assert.IsTrue(result.Achieved);
        Assert.AreEqual(5, result.YesVotes);
        Assert.AreEqual("Completed", result.CommittedValue);
        Assert.AreEqual("CONSENSUS ACHIEVED", result.Message);
    }

    [TestMethod]
    public void ConsensusAchievedWithOneFailedNode()
    {
        var cluster = CreateCluster();
        cluster.SetNodeAvailability(5, false);

        var result = cluster.Propose("InProgress");

        Assert.IsTrue(result.Achieved);
        Assert.AreEqual(4, result.YesVotes);
        Assert.AreEqual(1, result.NoResponse);
        Assert.AreEqual(4, cluster.CurrentLeaderId);
    }

    [TestMethod]
    public void ConsensusAchievedWithTwoFailedNodes()
    {
        var cluster = CreateCluster();
        cluster.SetNodeAvailability(5, false);
        cluster.SetNodeAvailability(4, false);

        var result = cluster.Propose("CourierAssigned");

        Assert.IsTrue(result.Achieved);
        Assert.AreEqual(3, result.YesVotes);
        Assert.AreEqual(3, cluster.CurrentLeaderId);
    }

    [TestMethod]
    public void ConsensusNotAchievedWithoutMajority()
    {
        var cluster = CreateCluster();
        cluster.SetNodeAvailability(5, false);
        cluster.SetNodeAvailability(4, false);
        cluster.SetNodeAvailability(3, false);

        var result = cluster.Propose("Cancelled");

        Assert.IsFalse(result.Achieved);
        Assert.AreEqual(2, result.YesVotes);
        Assert.AreEqual("CONSENSUS NOT ACHIEVED", result.Message);
        Assert.IsNull(result.CommittedValue);
    }

    [TestMethod]
    public void WorksAfterLeaderChange()
    {
        var cluster = CreateCluster();
        cluster.SetNodeAvailability(5, false);

        var first = cluster.Propose("Created");
        var second = cluster.Propose("Completed");

        Assert.IsTrue(first.Achieved);
        Assert.IsTrue(second.Achieved);
        Assert.AreEqual(4, cluster.CurrentLeaderId);
        Assert.AreEqual("Completed", cluster.CommittedValue);
    }

    [TestMethod]
    public void FailedNodeDoesNotVoteYes()
    {
        var cluster = CreateCluster();
        cluster.SetNodeAvailability(2, false);

        var result = cluster.Propose("Created");

        Assert.IsTrue(result.Votes.Any(x => x.NodeId == 2 && x.Answer == VoteAnswer.NoResponse));
        Assert.IsTrue(result.Achieved);
    }

    [TestMethod]
    public void JournalContainsElectionAndConsensusEvents()
    {
        var journal = new ConsensusJournal();
        var cluster = new ConsensusCluster(journal);
        cluster.SetNodeAvailability(5, false);
        cluster.Propose("Created");

        var text = string.Join('\n', journal.GetEntries().Select(x => x.Message));
        StringAssert.Contains(text, "Election started");
        StringAssert.Contains(text, "elected as LEADER");
        StringAssert.Contains(text, "PROPOSE");
        StringAssert.Contains(text, "CONSENSUS ACHIEVED");
    }

    private static ConsensusCluster CreateCluster() => new(new ConsensusJournal());
}
