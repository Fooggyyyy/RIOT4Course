using Infastructure.BusinessLogic.PubSub.Subscribers;

namespace Infastructure.BusinessLogic.PubSub;

public sealed class PubSubRuntime
{
    public PubSubRuntime(PubSubJournal journal)
    {
        Journal = journal;
        Logger = new LoggerSubscriber();
        CourierService = new CourierServiceSubscriber();
        NotificationService = new NotificationServiceSubscriber();
        TrackingService = new TrackingSubscriber();
        AnalyticsService = new AnalyticsSubscriber();

        BrokerA = new InMemoryEventBroker("BrokerA", journal);
        BrokerB = new InMemoryEventBroker("BrokerB", journal);

        RegisterDefaultSubscriptions(BrokerA);
        // Second broker keeps analytics (+ logger) for failover / multi-broker demo.
        BrokerB.Subscribe(Logger);
        BrokerB.Subscribe(AnalyticsService);

        Brokers = new IEventBroker[] { BrokerA, BrokerB };
        Subscribers = new IEventSubscriber[]
        {
            Logger,
            CourierService,
            NotificationService,
            TrackingService,
            AnalyticsService
        };

        Publisher = new EventPublisher(Brokers, journal);
    }

    public PubSubJournal Journal { get; }
    public InMemoryEventBroker BrokerA { get; }
    public InMemoryEventBroker BrokerB { get; }
    public IReadOnlyList<IEventBroker> Brokers { get; }
    public IReadOnlyList<IEventSubscriber> Subscribers { get; }
    public EventPublisher Publisher { get; }

    public LoggerSubscriber Logger { get; }
    public CourierServiceSubscriber CourierService { get; }
    public NotificationServiceSubscriber NotificationService { get; }
    public TrackingSubscriber TrackingService { get; }
    public AnalyticsSubscriber AnalyticsService { get; }

    public IEventBroker? FindBroker(string name) =>
        Brokers.FirstOrDefault(x =>
            string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

    public IEventSubscriber? FindSubscriber(string name) =>
        Subscribers.FirstOrDefault(x =>
            string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

    private void RegisterDefaultSubscriptions(IEventBroker broker)
    {
        broker.Subscribe(Logger);
        broker.Subscribe(CourierService);
        broker.Subscribe(NotificationService);
        broker.Subscribe(TrackingService);
        broker.Subscribe(AnalyticsService);
    }
}
