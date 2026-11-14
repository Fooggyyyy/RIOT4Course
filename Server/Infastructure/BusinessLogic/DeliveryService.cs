using Entitys;
using Infastructure.BusinessLogic.Events;
using Infastructure.BusinessLogic.PubSub;
using Microsoft.EntityFrameworkCore;

namespace Infastructure.BusinessLogic;

public sealed class DeliveryService(
    DeliveryDbContext context,
    IDeliveryEventPublisher eventPublisher,
    CourierReservationStore courierReservationStore)
{
    public async Task<Delivery> CreateDelivery(
        int orderId,
        string clientId = "Unknown",
        CancellationToken cancellationToken = default)
    {
        Delivery delivery;

        await using (var transaction =
            await context.Database.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                var orderExists = await context.Orders
                    .AnyAsync(x => x.Id == orderId, cancellationToken);

                if (!orderExists)
                    throw new KeyNotFoundException($"Order {orderId} was not found.");

                var deliveryExists = await context.Deliveries
                    .AnyAsync(x => x.OrderId == orderId, cancellationToken);

                if (deliveryExists)
                    throw new InvalidOperationException(
                        $"Order {orderId} already has a delivery.");

                delivery = new Delivery
                {
                    OrderId = orderId,
                    Status = DeliveryStatus.Created
                };

                context.Deliveries.Add(delivery);

                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        await Publish(
            DeliveryEventType.DeliveryCreated,
            delivery.Id,
            clientId,
            new Dictionary<string, string>
            {
                ["OrderId"] = orderId.ToString()
            },
            cancellationToken);

        return delivery;
    }

    public Task<Delivery> Handle(
        OrderCreated deliveryEvent,
        CancellationToken cancellationToken = default) =>
        CreateDelivery(deliveryEvent.OrderId, "Unknown", cancellationToken);

    public async Task AssignCourier(
        int deliveryId,
        int courierId,
        string clientId,
        CancellationToken cancellationToken = default)
    {
        var delivery = await GetDelivery(deliveryId, cancellationToken);

        if (delivery.Status != DeliveryStatus.Created)
            throw new InvalidOperationException(
                "A courier can only be assigned to a new delivery.");

        var courierExists = await context.Couriers
            .AnyAsync(x => x.Id == courierId, cancellationToken);

        if (!courierExists)
            throw new KeyNotFoundException(
                $"Courier {courierId} was not found.");

        var mode = string.Equals(
            Environment.GetEnvironmentVariable("DELIVERY_SYNC_MODE"),
            "SemaphoreSlim",
            StringComparison.OrdinalIgnoreCase)
            ? CourierSynchronizationMode.SemaphoreSlim
            : CourierSynchronizationMode.Lock;

        var reserved = await courierReservationStore.TryReserveAsync(
            courierId,
            clientId,
            mode,
            cancellationToken);

        if (!reserved)
            throw new InvalidOperationException(
                $"Courier {courierId} is already assigned.");

        await using (var transaction =
            await context.Database.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                delivery.CourierId = courierId;
                delivery.Status = DeliveryStatus.CourierAssigned;

                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                courierReservationStore.Release(courierId);
                throw;
            }
        }

        await Publish(
            DeliveryEventType.CourierAssigned,
            deliveryId,
            clientId,
            new Dictionary<string, string>
            {
                ["CourierId"] = courierId.ToString()
            },
            cancellationToken);
    }

    public async Task UpdateDeliveryStatus(
        int deliveryId,
        DeliveryStatus status,
        string clientId = "Unknown",
        CancellationToken cancellationToken = default)
    {
        await using (var transaction =
            await context.Database.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                var delivery = await GetDelivery(
                    deliveryId,
                    cancellationToken);

                var validTransition =
                    (delivery.Status == DeliveryStatus.CourierAssigned &&
                     status == DeliveryStatus.InProgress) ||
                    (delivery.Status == DeliveryStatus.InProgress &&
                     status == DeliveryStatus.Completed);

                if (!validTransition)
                    throw new InvalidOperationException(
                        $"Delivery status cannot be changed from " +
                        $"{delivery.Status} to {status}.");

                delivery.Status = status;

                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        var eventType = status == DeliveryStatus.InProgress
            ? DeliveryEventType.DeliveryStarted
            : DeliveryEventType.DeliveryCompleted;

        await Publish(eventType, deliveryId, clientId, null, cancellationToken);
    }

    public async Task CancelDelivery(
        int deliveryId,
        string clientId = "Unknown",
        CancellationToken cancellationToken = default)
    {
        await using (var transaction =
            await context.Database.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                var delivery = await GetDelivery(
                    deliveryId,
                    cancellationToken);

                if (delivery.Status is
                    DeliveryStatus.Completed or
                    DeliveryStatus.Cancelled)
                {
                    throw new InvalidOperationException(
                        $"A {delivery.Status} delivery cannot be cancelled.");
                }

                delivery.Status = DeliveryStatus.Cancelled;

                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        await Publish(
            DeliveryEventType.DeliveryCancelled,
            deliveryId,
            clientId,
            null,
            cancellationToken);
    }

    private Task Publish(
        DeliveryEventType eventType,
        int entityId,
        string clientId,
        IReadOnlyDictionary<string, string>? payload,
        CancellationToken cancellationToken) =>
        eventPublisher.Publish(
            new DeliveryDomainEvent(
                DeliveryEvent.Create(eventType, entityId, clientId, payload)),
            cancellationToken);

    private async Task<Delivery> GetDelivery(
        int deliveryId,
        CancellationToken cancellationToken) =>
        await context.Deliveries
            .SingleOrDefaultAsync(
                x => x.Id == deliveryId,
                cancellationToken)
        ?? throw new KeyNotFoundException(
            $"Delivery {deliveryId} was not found.");
}
