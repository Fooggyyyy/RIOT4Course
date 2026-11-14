namespace Infastructure.BusinessLogic.PubSub.Subscribers;

public abstract class EventSubscriberBase : IEventSubscriber
{
    private readonly HashSet<DeliveryEventType> _subscriptions;

    protected EventSubscriberBase(
        string name,
        TimeSpan processingDelay,
        params DeliveryEventType[] subscriptions)
    {
        Name = name;
        ProcessingDelay = processingDelay;
        _subscriptions = subscriptions.ToHashSet();
    }

    public string Name { get; }
    public bool IsAvailable { get; set; } = true;
    public TimeSpan ProcessingDelay { get; }
    public IReadOnlyCollection<DeliveryEventType> Subscriptions => _subscriptions;

    public abstract Task HandleAsync(
        DeliveryEvent deliveryEvent,
        CancellationToken cancellationToken = default);
}
