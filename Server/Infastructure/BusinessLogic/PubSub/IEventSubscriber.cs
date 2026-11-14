namespace Infastructure.BusinessLogic.PubSub;

public interface IEventSubscriber
{
    string Name { get; }
    bool IsAvailable { get; set; }
    TimeSpan ProcessingDelay { get; }
    IReadOnlyCollection<DeliveryEventType> Subscriptions { get; }
    Task HandleAsync(DeliveryEvent deliveryEvent, CancellationToken cancellationToken = default);
}
