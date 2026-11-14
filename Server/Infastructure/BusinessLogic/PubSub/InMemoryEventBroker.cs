using System.Collections.Concurrent;

namespace Infastructure.BusinessLogic.PubSub;

public sealed class InMemoryEventBroker : IEventBroker
{
    private readonly PubSubJournal _journal;
    private readonly object _sync = new();
    private readonly Dictionary<DeliveryEventType, List<IEventSubscriber>> _subscriptions = new();
    private readonly List<IEventSubscriber> _subscribers = new();
    private readonly ConcurrentQueue<QueuedDeliveryEvent> _queue = new();

    public InMemoryEventBroker(string name, PubSubJournal journal, int maxRetryAttempts = 3)
    {
        Name = name;
        _journal = journal;
        MaxRetryAttempts = maxRetryAttempts;
    }

    public string Name { get; }
    public bool IsAvailable { get; set; } = true;
    public int QueuedEventCount => _queue.Count;
    public int MaxRetryAttempts { get; }

    public void Subscribe(IEventSubscriber subscriber, params DeliveryEventType[] eventTypes)
    {
        ArgumentNullException.ThrowIfNull(subscriber);

        lock (_sync)
        {
            if (!_subscribers.Contains(subscriber))
                _subscribers.Add(subscriber);

            var types = eventTypes.Length > 0
                ? eventTypes
                : subscriber.Subscriptions.ToArray();
                
            foreach (var eventType in types.Distinct())
            {
                if (!_subscriptions.TryGetValue(eventType, out var list))
                {
                    list = new List<IEventSubscriber>();
                    _subscriptions[eventType] = list;
                }

                if (!list.Contains(subscriber))
                    list.Add(subscriber);
            }
        }
    }

    public IReadOnlyCollection<IEventSubscriber> GetSubscribers()
    {
        lock (_sync)
            return _subscribers.ToArray();
    }

    public IReadOnlyDictionary<DeliveryEventType, IReadOnlyList<string>> GetSubscriptions()
    {
        lock (_sync)
        {
            return _subscriptions.ToDictionary(
                x => x.Key,
                x => (IReadOnlyList<string>)x.Value.Select(s => s.Name).ToArray());
        }
    }

    public async Task<PublishResult> PublishAsync(
        DeliveryEvent deliveryEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(deliveryEvent);

        if (!IsAvailable)
            throw new BrokerUnavailableException($"Broker '{Name}' is unavailable.");

        var eventTypeName = deliveryEvent.EventType.ToString();
        _journal.Write(
            deliveryEvent.ClientId,
            eventTypeName,
            Name,
            "EVENT RECEIVED",
            "SUCCESS");

        List<IEventSubscriber> targets;
        lock (_sync)
        {
            targets = _subscriptions.TryGetValue(deliveryEvent.EventType, out var list)
                ? list.ToList()
                : new List<IEventSubscriber>();
        }

        if (targets.Count == 0)
        {
            _journal.Write(
                deliveryEvent.ClientId,
                eventTypeName,
                Name,
                "NO SUBSCRIBERS",
                "SUCCESS");

            return new PublishResult(
                true,
                Name,
                $"Event {eventTypeName} accepted by {Name}; no subscribers.",
                Array.Empty<SubscriberDeliveryResult>());
        }

        var deliveries = new ConcurrentBag<SubscriberDeliveryResult>();
        var tasks = targets.Select(subscriber => Task.Run(async () =>
        {
            // First attempt immediately; failed deliveries go to the broker queue.
            var result = await DeliverOnceAsync(subscriber, deliveryEvent, attempt: 1, cancellationToken);
            _journal.Write(
                deliveryEvent.ClientId,
                eventTypeName,
                Name,
                $"DELIVER {subscriber.Name} (attempt 1)",
                "STARTED");
            _journal.Write(
                deliveryEvent.ClientId,
                eventTypeName,
                subscriber.Name,
                "HANDLE",
                StatusName(result.Status),
                result.Error);

            if (result.Status != SubscriberDeliveryStatus.Success)
            {
                for (var attempt = 2; attempt <= MaxRetryAttempts; attempt++)
                {
                    _journal.Write(
                        deliveryEvent.ClientId,
                        eventTypeName,
                        Name,
                        $"DELIVER {subscriber.Name} (attempt {attempt})",
                        "STARTED");

                    result = await DeliverOnceAsync(subscriber, deliveryEvent, attempt, cancellationToken);

                    _journal.Write(
                        deliveryEvent.ClientId,
                        eventTypeName,
                        subscriber.Name,
                        "HANDLE",
                        StatusName(result.Status),
                        result.Error);

                    if (result.Status == SubscriberDeliveryStatus.Success)
                        break;
                }
            }

            deliveries.Add(result);

            if (result.Status != SubscriberDeliveryStatus.Success)
                _queue.Enqueue(new QueuedDeliveryEvent(deliveryEvent, subscriber.Name, result.Attempt));
        }, cancellationToken));

        await Task.WhenAll(tasks);

        return new PublishResult(
            true,
            Name,
            $"Event {eventTypeName} delivered via {Name}.",
            deliveries.ToArray());
    }

    public async Task<int> RetryQueuedAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
            return 0;

        var pending = new List<QueuedDeliveryEvent>();
        while (_queue.TryDequeue(out var item))
            pending.Add(item);

        var retried = 0;
        foreach (var item in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IEventSubscriber? subscriber;
            lock (_sync)
                subscriber = _subscribers.FirstOrDefault(x => x.Name == item.SubscriberName);

            if (subscriber is null)
                continue;

            var nextAttempt = item.Attempts + 1;
            if (nextAttempt > MaxRetryAttempts + 2)
            {
                _journal.Write(
                    item.Event.ClientId,
                    item.Event.EventType.ToString(),
                    Name,
                    $"RETRY {subscriber.Name}",
                    "FAILED",
                    $"Max retry attempts exceeded.");
                continue;
            }

            _journal.Write(
                item.Event.ClientId,
                item.Event.EventType.ToString(),
                Name,
                $"RETRY {subscriber.Name} (attempt {nextAttempt})",
                "STARTED");

            var result = await DeliverOnceAsync(subscriber, item.Event, nextAttempt, cancellationToken);

            _journal.Write(
                item.Event.ClientId,
                item.Event.EventType.ToString(),
                subscriber.Name,
                "HANDLE",
                StatusName(result.Status),
                result.Error);

            retried++;

            if (result.Status != SubscriberDeliveryStatus.Success)
                _queue.Enqueue(new QueuedDeliveryEvent(item.Event, subscriber.Name, nextAttempt));
        }

        return retried;
    }

    private static string StatusName(SubscriberDeliveryStatus status) => status switch
    {
        SubscriberDeliveryStatus.Success => "SUCCESS",
        SubscriberDeliveryStatus.Unavailable => "UNAVAILABLE",
        _ => "FAILED"
    };

    private static async Task<SubscriberDeliveryResult> DeliverOnceAsync(
        IEventSubscriber subscriber,
        DeliveryEvent deliveryEvent,
        int attempt,
        CancellationToken cancellationToken)
    {
        if (!subscriber.IsAvailable)
        {
            return new SubscriberDeliveryResult(
                subscriber.Name,
                SubscriberDeliveryStatus.Unavailable,
                $"{subscriber.Name} is unavailable.",
                attempt);
        }

        try
        {
            if (subscriber.ProcessingDelay > TimeSpan.Zero)
                await Task.Delay(subscriber.ProcessingDelay, cancellationToken);

            await subscriber.HandleAsync(deliveryEvent, cancellationToken);
            return new SubscriberDeliveryResult(
                subscriber.Name,
                SubscriberDeliveryStatus.Success,
                Attempt: attempt);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new SubscriberDeliveryResult(
                subscriber.Name,
                SubscriberDeliveryStatus.Failed,
                exception.Message,
                attempt);
        }
    }

    private sealed record QueuedDeliveryEvent(
        DeliveryEvent Event,
        string SubscriberName,
        int Attempts);
}
