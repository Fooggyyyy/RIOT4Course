namespace Infastructure.BusinessLogic.Events;

public sealed record OrderCreated(int OrderId) : IDeliveryEvent;
