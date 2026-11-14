namespace Infastructure.BusinessLogic.PubSub;

public enum DeliveryEventType
{
    DeliveryCreated = 1,
    CourierAssigned = 2,
    DeliveryCompleted = 3,
    DeliveryCancelled = 4,
    DeliveryStarted = 5
}
