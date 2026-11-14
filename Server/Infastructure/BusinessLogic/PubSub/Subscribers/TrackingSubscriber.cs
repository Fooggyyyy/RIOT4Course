using System.Collections.Concurrent;

namespace Infastructure.BusinessLogic.PubSub.Subscribers;

/// <summary>
/// New subscriber added without changing Publisher (Lab 6 part 4).
/// </summary>
public sealed class TrackingSubscriber : EventSubscriberBase
{
    private readonly ConcurrentQueue<DeliveryEvent> _tracked = new();

    public TrackingSubscriber()
        : base(
            "TrackingService",
            TimeSpan.FromMilliseconds(500),
            DeliveryEventType.DeliveryCreated,
            DeliveryEventType.DeliveryCompleted)
    {
    }

    public IReadOnlyCollection<DeliveryEvent> Tracked => _tracked.ToArray();

    public override Task HandleAsync(
        DeliveryEvent deliveryEvent,
        CancellationToken cancellationToken = default)
    {
        _tracked.Enqueue(deliveryEvent);
        return Task.CompletedTask;
    }
}
