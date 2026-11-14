using Infastructure.BusinessLogic.Events;

namespace Infastructure.BusinessLogic.PubSub;

public sealed record DeliveryDomainEvent(DeliveryEvent Event) : IDeliveryEvent;
