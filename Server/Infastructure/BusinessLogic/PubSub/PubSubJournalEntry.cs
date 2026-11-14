namespace Infastructure.BusinessLogic.PubSub;

public sealed record PubSubJournalEntry(
    DateTime Timestamp,
    string ClientId,
    string EventType,
    string Component,
    string Action,
    string Result,
    string? Error = null);
