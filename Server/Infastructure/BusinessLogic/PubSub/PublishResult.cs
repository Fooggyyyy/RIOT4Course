namespace Infastructure.BusinessLogic.PubSub;

public sealed record PublishResult(
    bool Success,
    string BrokerName,
    string Message,
    IReadOnlyList<SubscriberDeliveryResult> Deliveries)
{
    public static PublishResult Failed(string message) =>
        new(false, string.Empty, message, Array.Empty<SubscriberDeliveryResult>());
}
