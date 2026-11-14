namespace Infastructure.BusinessLogic.Consensus;

public sealed class ClusterNode
{
    private readonly object _sync = new();
    private DateTime _lastHeartbeatUtc = DateTime.UtcNow;

    public ClusterNode(int id)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id), "Node ID must be positive.");

        Id = id;
    }

    public int Id { get; }
    public NodeStatus Status { get; private set; } = NodeStatus.Available;
    public NodeRole Role { get; private set; } = NodeRole.Follower;
    public int? KnownLeaderId { get; private set; }
    public string? AcceptedValue { get; private set; }

    public DateTime LastHeartbeatUtc
    {
        get
        {
            lock (_sync)
                return _lastHeartbeatUtc;
        }
    }

    public void SetAvailable()
    {
        lock (_sync)
        {
            Status = NodeStatus.Available;
            _lastHeartbeatUtc = DateTime.UtcNow;
        }
    }

    public void SetFailed()
    {
        lock (_sync)
        {
            Status = NodeStatus.Failed;
            Role = NodeRole.Follower;
        }
    }

    public void BecomeLeader()
    {
        lock (_sync)
        {
            if (Status != NodeStatus.Available)
                throw new InvalidOperationException($"Node {Id} is not available and cannot become leader.");

            Role = NodeRole.Leader;
            KnownLeaderId = Id;
        }
    }

    public void BecomeFollower(int? leaderId)
    {
        lock (_sync)
        {
            Role = NodeRole.Follower;
            KnownLeaderId = leaderId;
        }
    }

    public bool RespondToHeartbeat()
    {
        lock (_sync)
        {
            if (Status != NodeStatus.Available)
                return false;

            _lastHeartbeatUtc = DateTime.UtcNow;
            return true;
        }
    }

    public ConsensusVote Vote(ConsensusProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        lock (_sync)
        {
            if (Status != NodeStatus.Available)
                return ConsensusVote.NoResponse(Id);

            // Accept any non-empty DeliveryStatus proposed by the leader.
            var accept = !string.IsNullOrWhiteSpace(proposal.DeliveryStatus);
            if (accept)
                AcceptedValue = proposal.DeliveryStatus;

            return accept ? ConsensusVote.Yes(Id) : ConsensusVote.No(Id);
        }
    }

    public void ApplyCommittedValue(string value)
    {
        lock (_sync)
        {
            if (Status == NodeStatus.Available)
                AcceptedValue = value;
        }
    }

    public ClusterNodeSnapshot Snapshot()
    {
        lock (_sync)
        {
            return new ClusterNodeSnapshot(
                Id,
                Status == NodeStatus.Available ? "AVAILABLE" : "FAILED",
                Role == NodeRole.Leader ? "LEADER" : "FOLLOWER",
                KnownLeaderId,
                AcceptedValue);
        }
    }
}

public sealed record ClusterNodeSnapshot(
    int Id,
    string Status,
    string Role,
    int? KnownLeaderId,
    string? AcceptedValue);
