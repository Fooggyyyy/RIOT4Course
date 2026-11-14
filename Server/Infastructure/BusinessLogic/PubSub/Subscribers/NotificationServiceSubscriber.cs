using System.Collections.Concurrent;

namespace Infastructure.BusinessLogic.PubSub.Subscribers;

public sealed class NotificationServiceSubscriber : EventSubscriberBase
{
    private readonly ConcurrentQueue<string> _notifications = new();

    public NotificationServiceSubscriber()
        : base(
            "NotificationService",
            TimeSpan.FromSeconds(2),
            DeliveryEventType.DeliveryCreated,
            DeliveryEventType.CourierAssigned,
            DeliveryEventType.DeliveryCompleted)
    {
    }

    public IReadOnlyCollection<string> Notifications => _notifications.ToArray();

    public override Task HandleAsync(
        DeliveryEvent deliveryEvent,
        CancellationToken cancellationToken = default)
    {
        _notifications.Enqueue(
            $"Notify client={deliveryEvent.ClientId}: {deliveryEvent.EventType} #{deliveryEvent.EntityId}");
        return Task.CompletedTask;
    }
}
