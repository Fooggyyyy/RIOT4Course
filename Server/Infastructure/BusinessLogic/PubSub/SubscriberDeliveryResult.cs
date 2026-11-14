namespace Infastructure.BusinessLogic.PubSub;

public enum SubscriberDeliveryStatus
{
    Success = 1,
    Unavailable = 2,
    Failed = 3
}

public sealed record SubscriberDeliveryResult(
    string SubscriberName,
    SubscriberDeliveryStatus Status,
    string? Error = null,
    int Attempt = 1);
