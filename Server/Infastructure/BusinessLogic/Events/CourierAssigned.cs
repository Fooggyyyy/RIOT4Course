namespace Infastructure.BusinessLogic.Events;

public sealed record CourierAssigned(int DeliveryId, int CourierId) : IDeliveryEvent;
