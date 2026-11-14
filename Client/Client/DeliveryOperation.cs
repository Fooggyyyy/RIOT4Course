namespace Client;

public enum DeliveryOperation
{
    GetReferenceData = 1,
    GetDeliveries = 2,
    CreateDelivery = 3,
    AssignCourier = 4,
    UpdateDeliveryStatus = 5,
    CancelDelivery = 6,
    GetServerTime = 7,
    SynchronizeTime = 8,
    GetPubSubStatus = 9,
    GetPubSubJournal = 10,
    GetPubSubAnalytics = 11,
    SetBrokerAvailability = 12,
    SetSubscriberAvailability = 13,
    RetryBrokerQueue = 14
}

