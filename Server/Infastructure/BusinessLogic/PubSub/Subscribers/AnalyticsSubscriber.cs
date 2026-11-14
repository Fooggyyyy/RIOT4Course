using System.Collections.Concurrent;

namespace Infastructure.BusinessLogic.PubSub.Subscribers;

public sealed class AnalyticsSubscriber : EventSubscriberBase
{
    private readonly ConcurrentDictionary<DeliveryEventType, int> _counts = new();

    public AnalyticsSubscriber()
        : base(
            "AnalyticsService",
            TimeSpan.FromMilliseconds(200),
            DeliveryEventType.DeliveryCreated,
            DeliveryEventType.CourierAssigned,
            DeliveryEventType.DeliveryCompleted,
            DeliveryEventType.DeliveryCancelled,
            DeliveryEventType.DeliveryStarted)
    {
    }

    public IReadOnlyDictionary<DeliveryEventType, int> Statistics =>
        new Dictionary<DeliveryEventType, int>(_counts);

    public int TotalEvents => _counts.Values.Sum();

    public override Task HandleAsync(
        DeliveryEvent deliveryEvent,
        CancellationToken cancellationToken = default)
    {
        _counts.AddOrUpdate(deliveryEvent.EventType, 1, static (_, current) => current + 1);
        return Task.CompletedTask;
    }
}
