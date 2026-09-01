using Infastructure.BusinessLogic.Events;

namespace Infastructure.BusinessLogic;

public interface IDeliveryEventPublisher
{
    Task Publish(IDeliveryEvent deliveryEvent, CancellationToken cancellationToken = default);
}
