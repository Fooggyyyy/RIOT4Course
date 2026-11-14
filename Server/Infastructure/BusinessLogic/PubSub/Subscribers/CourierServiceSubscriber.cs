using System.Collections.Concurrent;

namespace Infastructure.BusinessLogic.PubSub.Subscribers;

public sealed class CourierServiceSubscriber : EventSubscriberBase
{
    private readonly ConcurrentQueue<DeliveryEvent> _handled = new();

    public CourierServiceSubscriber()
        : base(
            "CourierService",
            TimeSpan.FromSeconds(3),
            DeliveryEventType.DeliveryCreated,
            DeliveryEventType.CourierAssigned)
    {
    }

    public IReadOnlyCollection<DeliveryEvent> Handled => _handled.ToArray();

    public override Task HandleAsync(
        DeliveryEvent deliveryEvent,
        CancellationToken cancellationToken = default)
    {
        _handled.Enqueue(deliveryEvent);
        return Task.CompletedTask;
    }
}
