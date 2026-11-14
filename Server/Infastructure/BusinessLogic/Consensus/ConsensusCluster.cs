namespace Infastructure.BusinessLogic.Consensus;

public sealed class ConsensusCluster
{
    private readonly object _sync = new();
    private readonly ConsensusJournal _journal;
    private readonly Dictionary<int, ClusterNode> _nodes;
    private string? _committedValue;

    public ConsensusCluster(ConsensusJournal journal, int nodeCount = 5)
    {
        if (nodeCount < 3)
            throw new ArgumentOutOfRangeException(nameof(nodeCount), "At least 3 nodes are required.");

        _journal = journal;
        _nodes = Enumerable.Range(1, nodeCount)
            .ToDictionary(id => id, id => new ClusterNode(id));

        NodeCount = nodeCount;
        MajorityRequired = (nodeCount / 2) + 1;

        foreach (var node in _nodes.Values)
            _journal.Write($"Node {node.Id} → AVAILABLE");

        ElectLeaderUnsafe();
    }

    public int NodeCount { get; }
    public int MajorityRequired { get; }

    public string? CommittedValue
    {
        get
        {
            lock (_sync)
                return _committedValue;
        }
    }

    public IReadOnlyList<ClusterNodeSnapshot> GetNodes()
    {
        lock (_sync)
            return _nodes.Values.OrderBy(x => x.Id).Select(x => x.Snapshot()).ToArray();
    }

    public int? CurrentLeaderId
    {
        get
        {
            lock (_sync)
                return CurrentLeaderUnsafe();
        }
    }

    public IReadOnlyList<int> GetAvailableNodeIds()
    {
        lock (_sync)
            return AvailableNodes().Select(x => x.Id).ToArray();
    }

    public void SetNodeAvailability(int nodeId, bool available)
    {
        lock (_sync)
        {
            var node = GetRequiredNode(nodeId);
            var wasLeader = node.Role == NodeRole.Leader;

            if (available)
            {
                node.SetAvailable();
                _journal.Write($"Node {nodeId} → AVAILABLE");
                node.BecomeFollower(CurrentLeaderUnsafe());
            }
            else
            {
                node.SetFailed();
                _journal.Write($"Node {nodeId} → FAILED");
            }

            if (wasLeader && !available)
            {
                _journal.Write($"Node {nodeId} heartbeat timeout");
                _journal.Write($"Node {nodeId} → HEARTBEAT TIMEOUT");
                _journal.Write("New election started");
                ElectLeaderUnsafe();
            }
            else if (CurrentLeaderUnsafe() is null)
            {
                ElectLeaderUnsafe();
            }
            else
            {
                EnsureSingleLeaderUnsafe();
            }
        }
    }

    public bool SendHeartbeat(int fromNodeId, int toNodeId)
    {
        lock (_sync)
            return SendHeartbeatUnsafe(fromNodeId, toNodeId);
    }

    public (bool LeaderAlive, int? LeaderId, string Message) ProbeLeaderHeartbeat(int fromNodeId)
    {
        lock (_sync)
        {
            var from = GetRequiredNode(fromNodeId);
            if (from.Status != NodeStatus.Available)
                return (false, CurrentLeaderUnsafe(), $"Node {fromNodeId} is not available.");

            var leaderId = CurrentLeaderUnsafe();
            if (leaderId is null)
            {
                ElectLeaderUnsafe();
                leaderId = CurrentLeaderUnsafe();
                return (leaderId is not null, leaderId, leaderId is null
                    ? "No leader available."
                    : $"New leader elected: Node {leaderId}");
            }

            if (fromNodeId == leaderId.Value)
                return (true, leaderId, $"Node {leaderId} is LEADER and available.");

            var alive = SendHeartbeatUnsafe(fromNodeId, leaderId.Value);
            var newLeader = CurrentLeaderUnsafe();
            if (alive)
                return (true, newLeader, $"Leader Node {leaderId} responded ALIVE.");

            return (false, newLeader,
                $"Leader Node {leaderId} heartbeat timeout. New leader={(newLeader?.ToString() ?? "none")}.");
        }
    }

    public (bool Success, int? LeaderId, string Message) ElectLeader()
    {
        lock (_sync)
        {
            var leader = ElectLeaderUnsafe();
            if (leader.Id == 0)
                return (false, null, "Election failed: no available nodes.");

            return (true, leader.Id, $"Node {leader.Id} elected as LEADER");
        }
    }

    public ConsensusResult Propose(string deliveryStatus)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(deliveryStatus))
            {
                return new ConsensusResult(
                    false,
                    "Empty proposal is not allowed.",
                    MajorityRequired,
                    0,
                    0,
                    0,
                    _committedValue,
                    CurrentLeaderUnsafe() ?? 0,
                    Array.Empty<ConsensusVote>());
            }

            var leaderId = CurrentLeaderUnsafe();
            if (leaderId is null)
            {
                ElectLeaderUnsafe();
                leaderId = CurrentLeaderUnsafe();
            }

            if (leaderId is null)
            {
                return new ConsensusResult(
                    false,
                    "No available leader to propose a value.",
                    MajorityRequired,
                    0,
                    0,
                    0,
                    _committedValue,
                    0,
                    Array.Empty<ConsensusVote>());
            }

            var proposal = ConsensusProposal.Create(deliveryStatus.Trim(), leaderId.Value);
            _journal.Write($"Leader Node {leaderId} → PROPOSE DeliveryStatus={proposal.DeliveryStatus}");

            var votes = new List<ConsensusVote>();
            foreach (var node in _nodes.Values.OrderBy(x => x.Id))
            {
                if (node.Status != NodeStatus.Available)
                {
                    votes.Add(ConsensusVote.NoResponse(node.Id));
                    _journal.Write($"Node {node.Id} → NO RESPONSE");
                    continue;
                }

                _journal.Write($"Leader Node {leaderId} → Node {node.Id}");
                var vote = node.Vote(proposal);
                votes.Add(vote);
                _journal.Write($"Node {node.Id} → {FormatVote(vote.Answer)}");
            }

            var yes = votes.Count(x => x.Answer == VoteAnswer.Yes);
            var no = votes.Count(x => x.Answer == VoteAnswer.No);
            var noResponse = votes.Count(x => x.Answer == VoteAnswer.NoResponse);

            _journal.Write($"YES = {yes}");
            _journal.Write($"NO = {no}");
            _journal.Write($"NO RESPONSE = {noResponse}");
            _journal.Write($"Majority = {MajorityRequired}");

            var achieved = yes >= MajorityRequired;
            if (achieved)
            {
                _committedValue = proposal.DeliveryStatus;
                foreach (var node in AvailableNodes())
                    node.ApplyCommittedValue(proposal.DeliveryStatus);

                _journal.Write("CONSENSUS ACHIEVED");
                return new ConsensusResult(
                    true,
                    "CONSENSUS ACHIEVED",
                    MajorityRequired,
                    yes,
                    no,
                    noResponse,
                    _committedValue,
                    leaderId.Value,
                    votes);
            }

            _journal.Write("CONSENSUS NOT ACHIEVED");
            return new ConsensusResult(
                false,
                "CONSENSUS NOT ACHIEVED",
                MajorityRequired,
                yes,
                no,
                noResponse,
                _committedValue,
                leaderId.Value,
                votes);
        }
    }

    public ConsensusClusterStatus GetStatus()
    {
        lock (_sync)
        {
            return new ConsensusClusterStatus(
                CurrentLeaderUnsafe(),
                MajorityRequired,
                _committedValue,
                GetNodes());
        }
    }

    private ClusterNodeSnapshot ElectLeaderUnsafe()
    {
        _journal.Write("Election started");

        foreach (var node in _nodes.Values.OrderBy(x => x.Id))
        {
            _journal.Write(
                node.Status == NodeStatus.Available
                    ? $"Node {node.Id} AVAILABLE"
                    : $"Node {node.Id} FAILED");
        }

        foreach (var node in _nodes.Values.Where(x => x.Status == NodeStatus.Available))
            node.BecomeFollower(null);

        foreach (var failed in _nodes.Values.Where(x => x.Status == NodeStatus.Failed))
            _journal.Write($"Node {failed.Id} excluded");

        var leader = AvailableNodes().OrderByDescending(x => x.Id).FirstOrDefault();
        if (leader is null)
        {
            _journal.Write("Election failed: no available nodes");
            return new ClusterNodeSnapshot(0, "FAILED", "FOLLOWER", null, null);
        }

        leader.BecomeLeader();
        foreach (var follower in AvailableNodes().Where(x => x.Id != leader.Id))
            follower.BecomeFollower(leader.Id);

        _journal.Write($"Node {leader.Id} elected as LEADER");
        EnsureSingleLeaderUnsafe();
        return leader.Snapshot();
    }

    private void EnsureSingleLeaderUnsafe()
    {
        var leaders = _nodes.Values
            .Where(x => x.Status == NodeStatus.Available && x.Role == NodeRole.Leader)
            .OrderByDescending(x => x.Id)
            .ToList();

        if (leaders.Count <= 1)
            return;

        var keep = leaders[0];
        foreach (var extra in leaders.Skip(1))
            extra.BecomeFollower(keep.Id);
    }

    private bool SendHeartbeatUnsafe(int fromNodeId, int toNodeId)
    {
        var to = GetRequiredNode(toNodeId);
        var wasLeader = to.Role == NodeRole.Leader || CurrentLeaderUnsafe() == toNodeId;

        _journal.Write($"Node {fromNodeId} → HEARTBEAT → Node {toNodeId}");
        var alive = to.RespondToHeartbeat();
        if (alive)
        {
            _journal.Write($"Node {toNodeId} → ALIVE");
            return true;
        }

        _journal.Write($"Node {toNodeId} → NO RESPONSE");
        if (to.Status != NodeStatus.Failed)
        {
            to.SetFailed();
            _journal.Write($"Node {toNodeId} → FAILED");
        }

        if (wasLeader)
        {
            _journal.Write($"Node {toNodeId} heartbeat timeout");
            _journal.Write("New election started");
            ElectLeaderUnsafe();
        }
        else if (CurrentLeaderUnsafe() is null)
        {
            ElectLeaderUnsafe();
        }

        return false;
    }

    private int? CurrentLeaderUnsafe() =>
        _nodes.Values
            .Where(x => x.Status == NodeStatus.Available && x.Role == NodeRole.Leader)
            .Select(x => (int?)x.Id)
            .SingleOrDefault();

    private IEnumerable<ClusterNode> AvailableNodes() =>
        _nodes.Values.Where(x => x.Status == NodeStatus.Available);

    private ClusterNode GetRequiredNode(int nodeId) =>
        _nodes.TryGetValue(nodeId, out var node)
            ? node
            : throw new KeyNotFoundException($"Node {nodeId} was not found.");

    private static string FormatVote(VoteAnswer answer) => answer switch
    {
        VoteAnswer.Yes => "YES",
        VoteAnswer.No => "NO",
        _ => "NO RESPONSE"
    };
}

public sealed record ConsensusClusterStatus(
    int? LeaderId,
    int Majority,
    string? CommittedValue,
    IReadOnlyList<ClusterNodeSnapshot> Nodes);
