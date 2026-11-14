using Infastructure.BusinessLogic.Replication;
using Microsoft.AspNetCore.Mvc;
using Server.Services;

namespace Server.Controllers;

[ApiController]
[Route("api/replication")]
public sealed class ReplicationController(
    ReplicaFailoverRouter router,
    DeliveryReplicaSynchronizer synchronizer,
    ILogger<ReplicationController> logger) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<ReplicaStatus> GetStatus() => Ok(router.GetStatus());

    [HttpPut("{instance}/availability")]
    public ActionResult<ReplicaStatus> SetAvailability(DataInstance instance, AvailabilityRequest request)
    {
        router.SetAvailability(instance, request.Available);
        logger.LogWarning("{Instance} -> {State}", instance, request.Available ? "AVAILABLE" : "UNAVAILABLE");
        return Ok(router.GetStatus());
    }

    [HttpPost("synchronize")]
    public async Task<ActionResult<ReplicaStatus>> Synchronize(
        SynchronizationRequest request,
        CancellationToken cancellationToken)
    {
        var status = router.GetStatus();
        if (!(request.Source == DataInstance.Primary ? status.PrimaryAvailable : status.ReplicaAvailable) ||
            !(request.Destination == DataInstance.Primary ? status.PrimaryAvailable : status.ReplicaAvailable))
        {
            return Conflict("Both source and destination instances must be AVAILABLE for synchronization.");
        }

        await synchronizer.SynchronizeAsync(request.Source, request.Destination, cancellationToken);
        return Ok(router.GetStatus());
    }
}

public sealed record AvailabilityRequest(bool Available);
public sealed record SynchronizationRequest(DataInstance Source, DataInstance Destination);
