using Infastructure.BusinessLogic;
using Infastructure.BusinessLogic.Events;

namespace Server.Services;

public sealed class LoggingDeliveryEventPublisher(ILogger<LoggingDeliveryEventPublisher> logger) : IDeliveryEventPublisher
{
    public Task Publish(IDeliveryEvent deliveryEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Delivery event: {@DeliveryEvent}", deliveryEvent);
        return Task.CompletedTask;
    }
}
