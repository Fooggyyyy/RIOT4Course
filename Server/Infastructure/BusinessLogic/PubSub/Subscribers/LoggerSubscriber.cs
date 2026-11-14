using System.Collections.Concurrent;

namespace Infastructure.BusinessLogic.PubSub.Subscribers;

public sealed class LoggerSubscriber : EventSubscriberBase
{
    private readonly ConcurrentQueue<string> _entries = new();

    public LoggerSubscriber()
        : base(
            "Logger",
            TimeSpan.FromSeconds(1),
            DeliveryEventType.DeliveryCreated,
            DeliveryEventType.CourierAssigned,
            DeliveryEventType.DeliveryCompleted,
            DeliveryEventType.DeliveryCancelled,
            DeliveryEventType.DeliveryStarted)
    {
    }

    public IReadOnlyCollection<string> Entries => _entries.ToArray();

    public override Task HandleAsync(
        DeliveryEvent deliveryEvent,
        CancellationToken cancellationToken = default)
    {
        _entries.Enqueue(
            $"[{deliveryEvent.Timestamp:HH:mm:ss.fff}] {deliveryEvent.EventType} " +
            $"entity={deliveryEvent.EntityId} client={deliveryEvent.ClientId}");
        return Task.CompletedTask;
    }
}
