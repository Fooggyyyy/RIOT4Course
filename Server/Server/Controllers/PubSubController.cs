using Infastructure.BusinessLogic.PubSub;
using Microsoft.AspNetCore.Mvc;

namespace Server.Controllers;

[ApiController]
[Route("api/pubsub")]
public sealed class PubSubController(PubSubRuntime runtime) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<PubSubStatusResponse> GetStatus()
    {
        var brokers = runtime.Brokers.Select(broker => new BrokerStatus(
            broker.Name,
            broker.IsAvailable,
            broker.QueuedEventCount,
            broker.GetSubscriptions()
                .ToDictionary(
                    x => x.Key.ToString(),
                    x => x.Value))).ToList();

        var subscribers = runtime.Subscribers.Select(subscriber => new SubscriberStatus(
            subscriber.Name,
            subscriber.IsAvailable,
            subscriber.ProcessingDelay.TotalMilliseconds,
            subscriber.Subscriptions.Select(x => x.ToString()).ToArray())).ToList();

        return Ok(new PubSubStatusResponse(brokers, subscribers));
    }

    [HttpPut("brokers/{name}/availability")]
    public ActionResult SetBrokerAvailability(string name, [FromBody] PubSubAvailabilityRequest request)
    {
        var broker = runtime.FindBroker(name);
        if (broker is null)
            return NotFound(new ProblemDetails
            {
                Title = "Broker не найден",
                Detail = $"Broker '{name}' не зарегистрирован."
            });

        broker.IsAvailable = request.Available;
        return Ok(new { broker.Name, broker.IsAvailable });
    }

    [HttpPut("subscribers/{name}/availability")]
    public ActionResult SetSubscriberAvailability(string name, [FromBody] PubSubAvailabilityRequest request)
    {
        var subscriber = runtime.FindSubscriber(name);
        if (subscriber is null)
            return NotFound(new ProblemDetails
            {
                Title = "Subscriber не найден",
                Detail = $"Subscriber '{name}' не зарегистрирован."
            });

        subscriber.IsAvailable = request.Available;
        return Ok(new { subscriber.Name, subscriber.IsAvailable });
    }

    [HttpPost("brokers/{name}/retry")]
    public async Task<ActionResult> RetryQueued(string name, CancellationToken cancellationToken)
    {
        var broker = runtime.FindBroker(name);
        if (broker is null)
            return NotFound(new ProblemDetails
            {
                Title = "Broker не найден",
                Detail = $"Broker '{name}' не зарегистрирован."
            });

        if (!broker.IsAvailable)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Title = "Broker недоступен",
                Detail = $"Broker '{name}' недоступен."
            });

        var retried = await broker.RetryQueuedAsync(cancellationToken);
        return Ok(new { broker.Name, Retried = retried, broker.QueuedEventCount });
    }

    [HttpGet("journal")]
    public ActionResult<IReadOnlyList<PubSubJournalEntry>> GetJournal() =>
        Ok(runtime.Journal.GetEntries());

    [HttpGet("analytics")]
    public ActionResult<AnalyticsResponse> GetAnalytics()
    {
        var stats = runtime.AnalyticsService.Statistics
            .ToDictionary(x => x.Key.ToString(), x => x.Value);

        return Ok(new AnalyticsResponse(runtime.AnalyticsService.TotalEvents, stats));
    }
}

public sealed record PubSubAvailabilityRequest(bool Available);

public sealed record BrokerStatus(
    string Name,
    bool Available,
    int QueuedEventCount,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Subscriptions);

public sealed record SubscriberStatus(
    string Name,
    bool Available,
    double ProcessingDelayMilliseconds,
    IReadOnlyCollection<string> Subscriptions);

public sealed record PubSubStatusResponse(
    IReadOnlyCollection<BrokerStatus> Brokers,
    IReadOnlyCollection<SubscriberStatus> Subscribers);

public sealed record AnalyticsResponse(
    int TotalEvents,
    IReadOnlyDictionary<string, int> CountsByType);
