using Infastructure.BusinessLogic.PubSub;
using Infastructure.BusinessLogic.PubSub.Subscribers;

namespace PubSub.Tests;

[TestClass]
public sealed class PubSubBrokerTests
{
    [TestMethod]
    public void DeliveryEvent_IsCreatedWithRequiredFields()
    {
        var deliveryEvent = DeliveryEvent.Create(
            DeliveryEventType.DeliveryCreated,
            42,
            "client-1",
            new Dictionary<string, string> { ["OrderId"] = "7" });

        Assert.AreEqual(DeliveryEventType.DeliveryCreated, deliveryEvent.EventType);
        Assert.AreEqual(42, deliveryEvent.EntityId);
        Assert.AreEqual("client-1", deliveryEvent.ClientId);
        Assert.AreEqual("7", deliveryEvent.Payload["OrderId"]);
        Assert.IsTrue(deliveryEvent.Timestamp <= DateTime.UtcNow);
    }

    [TestMethod]
    public async Task Publisher_PublishesEventToBroker()
    {
        var (publisher, broker, journal) = CreatePublisher();
        var subscriber = new TestSubscriber("Logger", DeliveryEventType.DeliveryCreated);
        broker.Subscribe(subscriber);

        var result = await publisher.PublishAsync(
            DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 1, "c1"));

        Assert.IsTrue(result.Success);
        Assert.AreEqual("BrokerA", result.BrokerName);
        Assert.AreEqual(1, subscriber.Handled.Count);
        Assert.IsTrue(journal.GetEntries().Any(x => x.Component == "Publisher" && x.Result == "SUCCESS"));
    }

    [TestMethod]
    public void Broker_RegistersSubscriberSubscriptions()
    {
        var journal = new PubSubJournal();
        var broker = new InMemoryEventBroker("BrokerA", journal);
        var subscriber = new TestSubscriber(
            "CourierService",
            DeliveryEventType.DeliveryCreated,
            DeliveryEventType.CourierAssigned);

        broker.Subscribe(subscriber);

        var subscriptions = broker.GetSubscriptions();
        CollectionAssert.Contains(subscriptions[DeliveryEventType.DeliveryCreated].ToList(), "CourierService");
        CollectionAssert.Contains(subscriptions[DeliveryEventType.CourierAssigned].ToList(), "CourierService");
        Assert.IsFalse(subscriptions.ContainsKey(DeliveryEventType.DeliveryCompleted));
    }

    [TestMethod]
    public async Task SubscribedSubscriber_ReceivesEvent()
    {
        var (publisher, broker, _) = CreatePublisher();
        var subscriber = new TestSubscriber("NotificationService", DeliveryEventType.DeliveryCreated);
        broker.Subscribe(subscriber);

        await publisher.PublishAsync(DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 5));

        Assert.AreEqual(1, subscriber.Handled.Count);
        Assert.AreEqual(5, subscriber.Handled[0].EntityId);
    }

    [TestMethod]
    public async Task UnsubscribedSubscriber_DoesNotReceiveEvent()
    {
        var (publisher, broker, _) = CreatePublisher();
        var subscribed = new TestSubscriber("Logger", DeliveryEventType.DeliveryCreated);
        var notSubscribed = new TestSubscriber("CourierService", DeliveryEventType.CourierAssigned);
        broker.Subscribe(subscribed);
        broker.Subscribe(notSubscribed);

        await publisher.PublishAsync(DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 9));

        Assert.AreEqual(1, subscribed.Handled.Count);
        Assert.AreEqual(0, notSubscribed.Handled.Count);
    }

    [TestMethod]
    public async Task OneEvent_IsDeliveredToMultipleSubscribers()
    {
        var (publisher, broker, _) = CreatePublisher();
        var first = new TestSubscriber("Logger", DeliveryEventType.DeliveryCreated);
        var second = new TestSubscriber("NotificationService", DeliveryEventType.DeliveryCreated);
        var third = new TestSubscriber("AnalyticsService", DeliveryEventType.DeliveryCreated);
        broker.Subscribe(first);
        broker.Subscribe(second);
        broker.Subscribe(third);

        var result = await publisher.PublishAsync(
            DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 3));

        Assert.AreEqual(3, result.Deliveries.Count);
        Assert.AreEqual(1, first.Handled.Count);
        Assert.AreEqual(1, second.Handled.Count);
        Assert.AreEqual(1, third.Handled.Count);
    }

    [TestMethod]
    public async Task DifferentEventTypes_AreRoutedIndependently()
    {
        var (publisher, broker, _) = CreatePublisher();
        var createdOnly = new TestSubscriber("A", DeliveryEventType.DeliveryCreated);
        var completedOnly = new TestSubscriber("B", DeliveryEventType.DeliveryCompleted);
        broker.Subscribe(createdOnly);
        broker.Subscribe(completedOnly);

        await publisher.PublishAsync(DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 1));
        await publisher.PublishAsync(DeliveryEvent.Create(DeliveryEventType.DeliveryCompleted, 1));

        Assert.AreEqual(1, createdOnly.Handled.Count);
        Assert.AreEqual(DeliveryEventType.DeliveryCreated, createdOnly.Handled[0].EventType);
        Assert.AreEqual(1, completedOnly.Handled.Count);
        Assert.AreEqual(DeliveryEventType.DeliveryCompleted, completedOnly.Handled[0].EventType);
    }

    [TestMethod]
    public async Task UnavailableSubscriber_IsReported_AndOthersContinue()
    {
        var (publisher, broker, journal) = CreatePublisher();
        var ok = new TestSubscriber("Logger", DeliveryEventType.DeliveryCreated);
        var down = new TestSubscriber("CourierService", DeliveryEventType.DeliveryCreated) { IsAvailable = false };
        var alsoOk = new TestSubscriber("NotificationService", DeliveryEventType.DeliveryCreated);
        broker.Subscribe(ok);
        broker.Subscribe(down);
        broker.Subscribe(alsoOk);

        var result = await publisher.PublishAsync(
            DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 11, "client-x"));

        Assert.IsTrue(result.Success);
        Assert.AreEqual(1, ok.Handled.Count);
        Assert.AreEqual(0, down.Handled.Count);
        Assert.AreEqual(1, alsoOk.Handled.Count);
        Assert.IsTrue(result.Deliveries.Any(x =>
            x.SubscriberName == "CourierService" &&
            x.Status == SubscriberDeliveryStatus.Unavailable));
        Assert.IsTrue(journal.GetEntries().Any(x =>
            x.Component == "CourierService" && x.Result == "UNAVAILABLE"));
        Assert.IsTrue(broker.QueuedEventCount >= 1);
    }

    [TestMethod]
    public async Task Broker_Continues_WhenSubscriberThrows()
    {
        var (publisher, broker, _) = CreatePublisher();
        var failing = new TestSubscriber("Broken", DeliveryEventType.DeliveryCreated)
        {
            ExceptionToThrow = new InvalidOperationException("boom")
        };
        var healthy = new TestSubscriber("Healthy", DeliveryEventType.DeliveryCreated);
        broker.Subscribe(failing);
        broker.Subscribe(healthy);

        var result = await publisher.PublishAsync(
            DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 8));

        Assert.IsTrue(result.Success);
        Assert.AreEqual(1, healthy.Handled.Count);
        Assert.IsTrue(result.Deliveries.Any(x =>
            x.SubscriberName == "Broken" &&
            x.Status == SubscriberDeliveryStatus.Failed));
    }

    [TestMethod]
    public async Task NewSubscriber_CanBeAddedWithoutChangingPublisher()
    {
        var (publisher, broker, _) = CreatePublisher();
        broker.Subscribe(new TestSubscriber("Logger", DeliveryEventType.DeliveryCreated));

        var tracking = new TrackingSubscriber
        {
            // keep delay for production, but for unit speed override via availability only
        };
        // Use fast test double representing TrackingService
        var trackingFast = new TestSubscriber(
            "TrackingService",
            DeliveryEventType.DeliveryCreated,
            DeliveryEventType.DeliveryCompleted);
        broker.Subscribe(trackingFast);

        await publisher.PublishAsync(DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 21));

        Assert.AreEqual(1, trackingFast.Handled.Count);
        Assert.AreEqual("TrackingService", tracking.Name);
    }

    [TestMethod]
    public async Task Publisher_FailsClearly_WhenAllBrokersUnavailable()
    {
        var journal = new PubSubJournal();
        var brokerA = new InMemoryEventBroker("BrokerA", journal) { IsAvailable = false };
        var brokerB = new InMemoryEventBroker("BrokerB", journal) { IsAvailable = false };
        var publisher = new EventPublisher(new IEventBroker[] { brokerA, brokerB }, journal);

        var result = await publisher.PublishAsync(
            DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 1));

        Assert.IsFalse(result.Success);
        StringAssert.Contains(result.Message, "unavailable");
    }

    [TestMethod]
    public async Task Publisher_FailsOverToSecondBroker()
    {
        var journal = new PubSubJournal();
        var brokerA = new InMemoryEventBroker("BrokerA", journal) { IsAvailable = false };
        var brokerB = new InMemoryEventBroker("BrokerB", journal);
        var subscriber = new TestSubscriber("AnalyticsService", DeliveryEventType.DeliveryCreated);
        brokerB.Subscribe(subscriber);
        var publisher = new EventPublisher(new IEventBroker[] { brokerA, brokerB }, journal);

        var result = await publisher.PublishAsync(
            DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 4));

        Assert.IsTrue(result.Success);
        Assert.AreEqual("BrokerB", result.BrokerName);
        Assert.AreEqual(1, subscriber.Handled.Count);
    }

    [TestMethod]
    public async Task UnavailableSubscriber_IsRetriedFromQueue()
    {
        var journal = new PubSubJournal();
        var broker = new InMemoryEventBroker("BrokerA", journal, maxRetryAttempts: 3);
        var subscriber = new TestSubscriber("CourierService", DeliveryEventType.DeliveryCreated)
        {
            IsAvailable = false
        };
        broker.Subscribe(subscriber);

        await broker.PublishAsync(DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 15));
        Assert.IsTrue(broker.QueuedEventCount >= 1);

        subscriber.IsAvailable = true;
        var retried = await broker.RetryQueuedAsync();

        Assert.IsTrue(retried >= 1);
        Assert.AreEqual(1, subscriber.Handled.Count);
        Assert.AreEqual(0, broker.QueuedEventCount);
    }

    [TestMethod]
    public async Task AnalyticsSubscriber_CollectsStatistics()
    {
        var analytics = new AnalyticsSubscriber();
        await analytics.HandleAsync(DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 1));
        await analytics.HandleAsync(DeliveryEvent.Create(DeliveryEventType.CourierAssigned, 1));
        await analytics.HandleAsync(DeliveryEvent.Create(DeliveryEventType.DeliveryCreated, 2));

        Assert.AreEqual(3, analytics.TotalEvents);
        Assert.AreEqual(2, analytics.Statistics[DeliveryEventType.DeliveryCreated]);
        Assert.AreEqual(1, analytics.Statistics[DeliveryEventType.CourierAssigned]);
    }

    [TestMethod]
    public void Runtime_RegistersDefaultSubscribersWithoutPublisherChanges()
    {
        var runtime = new PubSubRuntime(new PubSubJournal());

        Assert.AreEqual(2, runtime.Brokers.Count);
        Assert.IsTrue(runtime.Subscribers.Any(x => x.Name == "TrackingService"));
        Assert.IsTrue(runtime.Subscribers.Any(x => x.Name == "AnalyticsService"));
        Assert.IsNotNull(runtime.Publisher);
    }

    private static (EventPublisher Publisher, InMemoryEventBroker Broker, PubSubJournal Journal) CreatePublisher()
    {
        var journal = new PubSubJournal();
        var broker = new InMemoryEventBroker("BrokerA", journal, maxRetryAttempts: 1);
        var publisher = new EventPublisher(new IEventBroker[] { broker }, journal);
        return (publisher, broker, journal);
    }

    private sealed class TestSubscriber : IEventSubscriber
    {
        private readonly List<DeliveryEvent> _handled = new();

        public TestSubscriber(string name, params DeliveryEventType[] subscriptions)
        {
            Name = name;
            Subscriptions = subscriptions;
        }

        public string Name { get; }
        public bool IsAvailable { get; set; } = true;
        public TimeSpan ProcessingDelay => TimeSpan.Zero;
        public IReadOnlyCollection<DeliveryEventType> Subscriptions { get; }
        public Exception? ExceptionToThrow { get; set; }
        public IReadOnlyList<DeliveryEvent> Handled => _handled;

        public Task HandleAsync(DeliveryEvent deliveryEvent, CancellationToken cancellationToken = default)
        {
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;

            _handled.Add(deliveryEvent);
            return Task.CompletedTask;
        }
    }
}
