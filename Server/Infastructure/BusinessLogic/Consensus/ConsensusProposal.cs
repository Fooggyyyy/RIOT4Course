namespace Infastructure.BusinessLogic.Consensus;

/// <summary>
/// Domain-related proposed value for the delivery system (variant 3): DeliveryStatus.
/// </summary>
public sealed record ConsensusProposal(
    string DeliveryStatus,
    string ProposedByLeader,
    DateTime ProposedAtUtc)
{
    public static ConsensusProposal Create(string deliveryStatus, int leaderId) =>
        new(deliveryStatus, $"Node {leaderId}", DateTime.UtcNow);
}
