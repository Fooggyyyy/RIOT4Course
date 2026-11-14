namespace Infastructure.BusinessLogic.Consensus;

public enum VoteAnswer
{
    Yes = 1,
    No = 2,
    NoResponse = 3
}

public sealed record ConsensusVote(int NodeId, VoteAnswer Answer)
{
    public static ConsensusVote Yes(int nodeId) => new(nodeId, VoteAnswer.Yes);
    public static ConsensusVote No(int nodeId) => new(nodeId, VoteAnswer.No);
    public static ConsensusVote NoResponse(int nodeId) => new(nodeId, VoteAnswer.NoResponse);
}
