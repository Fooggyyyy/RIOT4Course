namespace Infastructure.BusinessLogic.Consensus;

public sealed record ConsensusJournalEntry(
    DateTime Timestamp,
    string Message);
