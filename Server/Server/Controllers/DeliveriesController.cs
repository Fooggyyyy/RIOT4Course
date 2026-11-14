using System.ComponentModel.DataAnnotations;
using Entitys;
using Infastructure;
using Infastructure.BusinessLogic;
using Infastructure.BusinessLogic.PubSub;
using Infastructure.BusinessLogic.Replication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Server.Services;

namespace Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DeliveriesController(
    DeliveryDbContext context,
    DeliveryService deliveryService,
    ReplicaFailoverRouter router,
    DeliveryReplicaSynchronizer synchronizer) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<DeliveryResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var deliveries = await context.Deliveries.AsNoTracking().OrderBy(x => x.Id).Select(x => new DeliveryResponse(x.Id, x.OrderId, x.CourierId, x.Status)).ToListAsync(cancellationToken);

        return Ok(deliveries);
    }

    [HttpGet("reference-data")]
    public async Task<ActionResult<ReferenceDataResponse>> GetReferenceData(
        CancellationToken cancellationToken)
    {
        var orders = await context.Orders.AsNoTracking().Where(x => x.Delivery == null).OrderBy(x => x.Id).Select(x => new OrderOption(x.Id, x.Customer.Name)).ToListAsync(cancellationToken);

        var courierIds = await context.Couriers.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(cancellationToken);

        return Ok(new ReferenceDataResponse(orders, courierIds));
    }

    [HttpPost]
    public Task<IActionResult> Create(CreateDeliveryRequest request, CancellationToken cancellationToken) => Execute(async () =>
    {
        var delivery = await deliveryService.CreateDelivery(request.OrderId, ClientId(), cancellationToken);
        await ReplicateIfPrimary(cancellationToken);
        return CreatedAtAction(nameof(GetAll), ToResponse(delivery));
    });

    [HttpPut("{deliveryId:int}/courier")]
    public Task<IActionResult> AssignCourier([Range(1, int.MaxValue)] int deliveryId, AssignCourierRequest request, CancellationToken cancellationToken) => Execute(async () =>
    {
        await deliveryService.AssignCourier(deliveryId, request.CourierId, ClientId(), cancellationToken);
        await ReplicateIfPrimary(cancellationToken);
        return NoContent();
    });

    [HttpPut("{deliveryId:int}/status")]
    public Task<IActionResult> UpdateStatus([Range(1, int.MaxValue)] int deliveryId, UpdateDeliveryStatusRequest request, CancellationToken cancellationToken) => Execute(async () =>
    {
        await deliveryService.UpdateDeliveryStatus(deliveryId, request.Status, ClientId(), cancellationToken);
        await ReplicateIfPrimary(cancellationToken);
        return NoContent();
    });

    [HttpDelete("{deliveryId:int}")]
    public Task<IActionResult> Cancel([Range(1, int.MaxValue)] int deliveryId, CancellationToken cancellationToken) => Execute(async () =>
    {
        await deliveryService.CancelDelivery(deliveryId, ClientId(), cancellationToken);
        await ReplicateIfPrimary(cancellationToken);
        return NoContent();
    });

    private string ClientId() =>
        Request.Headers["X-Client-Id"].FirstOrDefault() ?? "Unknown";

    private async Task<IActionResult> Execute(Func<Task<IActionResult>> operation)
    {
        try
        {
            return await operation();
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails { Title = "Объект не найден", Detail = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails { Title = "Операция недопустима", Detail = exception.Message });
        }
        catch (BrokerUnavailableException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Title = "Broker недоступен",
                Detail = exception.Message
            });
        }
    }

    private static DeliveryResponse ToResponse(Delivery delivery) => new(delivery.Id, delivery.OrderId, delivery.CourierId, delivery.Status);

    private Task ReplicateIfPrimary(CancellationToken cancellationToken) =>
        router.Select() == DataInstance.Primary
            ? synchronizer.SynchronizeAsync(DataInstance.Primary, DataInstance.Replica, cancellationToken)
            : Task.CompletedTask;
}

public sealed class CreateDeliveryRequest
{
    [Range(1, int.MaxValue)]
    public int OrderId { get; init; }
}

public sealed class AssignCourierRequest
{
    [Range(1, int.MaxValue)]
    public int CourierId { get; init; }
}

public sealed record UpdateDeliveryStatusRequest(DeliveryStatus Status);
public sealed record DeliveryResponse(int Id, int OrderId, int? CourierId, DeliveryStatus Status);
public sealed record OrderOption(int Id, string CustomerName);
public sealed record ReferenceDataResponse(IReadOnlyCollection<OrderOption> Orders, IReadOnlyCollection<int> CourierIds);
