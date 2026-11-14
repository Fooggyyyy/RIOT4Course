namespace Infastructure.BusinessLogic.PubSub;

public sealed class DeliveryEvent
{
    public required DeliveryEventType EventType { get; init; }
    public required int EntityId { get; init; }
    public required DateTime Timestamp { get; init; }
    public string ClientId { get; init; } = "Unknown";
    public IReadOnlyDictionary<string, string> Payload { get; init; } =
        new Dictionary<string, string>();

    public static DeliveryEvent Create(
        DeliveryEventType eventType,
        int entityId,
        string? clientId = null,
        IReadOnlyDictionary<string, string>? payload = null) =>
        new()
        {
            EventType = eventType,
            EntityId = entityId,
            Timestamp = DateTime.UtcNow,
            ClientId = string.IsNullOrWhiteSpace(clientId) ? "Unknown" : clientId,
            Payload = payload ?? new Dictionary<string, string>()
        };
}
