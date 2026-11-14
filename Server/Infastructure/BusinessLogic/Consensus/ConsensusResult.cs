namespace Infastructure.BusinessLogic.Consensus;

public sealed record ConsensusResult(
    bool Achieved,
    string Message,
    int Majority,
    int YesVotes,
    int NoVotes,
    int NoResponse,
    string? CommittedValue,
    int LeaderId,
    IReadOnlyList<ConsensusVote> Votes);
