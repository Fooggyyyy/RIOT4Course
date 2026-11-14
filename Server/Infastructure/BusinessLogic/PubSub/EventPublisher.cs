using Infastructure.BusinessLogic.Events;

namespace Infastructure.BusinessLogic.PubSub;

public sealed class EventPublisher : IDeliveryEventPublisher
{
    private readonly IReadOnlyList<IEventBroker> _brokers;
    private readonly PubSubJournal _journal;

    public EventPublisher(IEnumerable<IEventBroker> brokers, PubSubJournal journal)
    {
        _brokers = brokers.ToArray();
        _journal = journal;

        if (_brokers.Count == 0)
            throw new InvalidOperationException("At least one broker is required.");
    }

    public async Task Publish(IDeliveryEvent deliveryEvent, CancellationToken cancellationToken = default)
    {
        var mapped = Map(deliveryEvent);
        var result = await PublishAsync(mapped, cancellationToken);
        if (!result.Success)
            throw new BrokerUnavailableException(result.Message);
    }

    public async Task<PublishResult> PublishAsync(
        DeliveryEvent deliveryEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(deliveryEvent);

        var eventTypeName = deliveryEvent.EventType.ToString();
        _journal.Write(
            deliveryEvent.ClientId,
            eventTypeName,
            "Publisher",
            "PUBLISH",
            "STARTED");

        Exception? lastError = null;

        foreach (var broker in _brokers)
        {
            if (!broker.IsAvailable)
            {
                _journal.Write(
                    deliveryEvent.ClientId,
                    eventTypeName,
                    "Publisher",
                    $"SKIP {broker.Name}",
                    "UNAVAILABLE",
                    $"{broker.Name} is unavailable.");
                continue;
            }

            try
            {
                var result = await broker.PublishAsync(deliveryEvent, cancellationToken);
                _journal.Write(
                    deliveryEvent.ClientId,
                    eventTypeName,
                    "Publisher",
                    $"PUBLISH via {broker.Name}",
                    "SUCCESS");
                return result;
            }
            catch (BrokerUnavailableException exception)
            {
                lastError = exception;
                _journal.Write(
                    deliveryEvent.ClientId,
                    eventTypeName,
                    "Publisher",
                    $"PUBLISH via {broker.Name}",
                    "FAILED",
                    exception.Message);
            }
            catch (Exception exception)
            {
                lastError = exception;
                _journal.Write(
                    deliveryEvent.ClientId,
                    eventTypeName,
                    "Publisher",
                    $"PUBLISH via {broker.Name}",
                    "FAILED",
                    exception.Message);
            }
        }

        var message = lastError?.Message
            ?? "All brokers are unavailable. Event was not published.";

        _journal.Write(
            deliveryEvent.ClientId,
            eventTypeName,
            "Publisher",
            "PUBLISH",
            "FAILED",
            message);

        return PublishResult.Failed(message);
    }

    private static DeliveryEvent Map(IDeliveryEvent deliveryEvent) =>
        deliveryEvent switch
        {
            DeliveryDomainEvent domain => domain.Event,
            Events.CourierAssigned e => DeliveryEvent.Create(
                DeliveryEventType.CourierAssigned,
                e.DeliveryId,
                payload: new Dictionary<string, string>
                {
                    ["CourierId"] = e.CourierId.ToString()
                }),
            Events.DeliveryCompleted e => DeliveryEvent.Create(
                DeliveryEventType.DeliveryCompleted,
                e.DeliveryId),
            Events.DeliveryStarted e => DeliveryEvent.Create(
                DeliveryEventType.DeliveryStarted,
                e.DeliveryId),
            Events.OrderCreated e => DeliveryEvent.Create(
                DeliveryEventType.DeliveryCreated,
                e.OrderId),
            _ => throw new InvalidOperationException(
                $"Unknown event type: {deliveryEvent.GetType().Name}")
        };
}
