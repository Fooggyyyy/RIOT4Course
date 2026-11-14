namespace Infastructure.BusinessLogic.PubSub;

public interface IEventBroker
{
    string Name { get; }
    bool IsAvailable { get; set; }
    int QueuedEventCount { get; }
    int MaxRetryAttempts { get; }

    void Subscribe(IEventSubscriber subscriber, params DeliveryEventType[] eventTypes);
    IReadOnlyCollection<IEventSubscriber> GetSubscribers();
    IReadOnlyDictionary<DeliveryEventType, IReadOnlyList<string>> GetSubscriptions();
    Task<PublishResult> PublishAsync(DeliveryEvent deliveryEvent, CancellationToken cancellationToken = default);
    Task<int> RetryQueuedAsync(CancellationToken cancellationToken = default);
}
