namespace Infastructure.BusinessLogic.Events;

public sealed record DeliveryStarted(int DeliveryId) : IDeliveryEvent;
