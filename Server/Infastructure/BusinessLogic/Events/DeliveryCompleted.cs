namespace Infastructure.BusinessLogic.Events;

public sealed record DeliveryCompleted(int DeliveryId) : IDeliveryEvent;
