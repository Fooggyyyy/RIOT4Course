using Entitys;
using Infastructure.BusinessLogic.Events;
using Microsoft.EntityFrameworkCore;

namespace Infastructure.BusinessLogic;

public sealed class DeliveryService(
    DeliveryDbContext context,
    IDeliveryEventPublisher eventPublisher)
{
    public async Task<Delivery> CreateDelivery(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var orderExists = await context.Orders
            .AnyAsync(x => x.Id == orderId, cancellationToken);

        if (!orderExists)
            throw new KeyNotFoundException($"Order {orderId} was not found.");

        var deliveryExists = await context.Deliveries
            .AnyAsync(x => x.OrderId == orderId, cancellationToken);

        if (deliveryExists)
            throw new InvalidOperationException($"Order {orderId} already has a delivery.");

        var delivery = new Delivery
        {
            OrderId = orderId,
            Status = DeliveryStatus.Created
        };

        context.Deliveries.Add(delivery);
        await context.SaveChangesAsync(cancellationToken);
        return delivery;
    }

    public Task<Delivery> Handle(
        OrderCreated deliveryEvent,
        CancellationToken cancellationToken = default) =>
        CreateDelivery(deliveryEvent.OrderId, cancellationToken);

    public async Task AssignCourier(
        int deliveryId,
        int courierId,
        CancellationToken cancellationToken = default)
    {
        var delivery = await GetDelivery(deliveryId, cancellationToken);

        if (delivery.Status != DeliveryStatus.Created)
            throw new InvalidOperationException("A courier can only be assigned to a new delivery.");

        var courierExists = await context.Couriers
            .AnyAsync(x => x.Id == courierId, cancellationToken);

        if (!courierExists)
            throw new KeyNotFoundException($"Courier {courierId} was not found.");

        delivery.CourierId = courierId;
        delivery.Status = DeliveryStatus.CourierAssigned;
        await context.SaveChangesAsync(cancellationToken);
        await eventPublisher.Publish(new CourierAssigned(deliveryId, courierId), cancellationToken);
    }

    public async Task UpdateDeliveryStatus(
        int deliveryId,
        DeliveryStatus status,
        CancellationToken cancellationToken = default)
    {
        var delivery = await GetDelivery(deliveryId, cancellationToken);

        var validTransition =
            (delivery.Status == DeliveryStatus.CourierAssigned && status == DeliveryStatus.InProgress) ||
            (delivery.Status == DeliveryStatus.InProgress && status == DeliveryStatus.Completed);

        if (!validTransition)
            throw new InvalidOperationException(
                $"Delivery status cannot be changed from {delivery.Status} to {status}.");

        delivery.Status = status;
        await context.SaveChangesAsync(cancellationToken);

        IDeliveryEvent deliveryEvent = status == DeliveryStatus.InProgress
            ? new DeliveryStarted(deliveryId)
            : new DeliveryCompleted(deliveryId);

        await eventPublisher.Publish(deliveryEvent, cancellationToken);
    }

    public async Task CancelDelivery(
        int deliveryId,
        CancellationToken cancellationToken = default)
    {
        var delivery = await GetDelivery(deliveryId, cancellationToken);

        if (delivery.Status is DeliveryStatus.Completed or DeliveryStatus.Cancelled)
            throw new InvalidOperationException($"A {delivery.Status} delivery cannot be cancelled.");

        delivery.Status = DeliveryStatus.Cancelled;
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task<Delivery> GetDelivery(int deliveryId, CancellationToken cancellationToken) =>
        await context.Deliveries.SingleOrDefaultAsync(x => x.Id == deliveryId, cancellationToken)
        ?? throw new KeyNotFoundException($"Delivery {deliveryId} was not found.");
}
