using Infastructure.BusinessLogic.Consensus;
using Microsoft.AspNetCore.Mvc;

namespace Server.Controllers;

[ApiController]
[Route("api/consensus")]
public sealed class ConsensusController(
    ConsensusCluster cluster,
    ConsensusJournal journal) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<ConsensusClusterStatus> GetStatus() => Ok(cluster.GetStatus());

    [HttpGet("journal")]
    public ActionResult<IReadOnlyList<ConsensusJournalEntry>> GetJournal() =>
        Ok(journal.GetEntries());

    [HttpPost("election")]
    public ActionResult RunElection()
    {
        var (success, leaderId, message) = cluster.ElectLeader();
        return Ok(new { Success = success, LeaderId = leaderId, Message = message });
    }

    [HttpPut("nodes/{nodeId:int}/availability")]
    public ActionResult SetAvailability(int nodeId, [FromBody] NodeAvailabilityRequest request)
    {
        try
        {
            cluster.SetNodeAvailability(nodeId, request.Available);
            return Ok(cluster.GetStatus());
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Узел не найден",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("heartbeat")]
    public ActionResult ProbeHeartbeat([FromBody] HeartbeatFromRequest request)
    {
        try
        {
            var (alive, leaderId, message) = cluster.ProbeLeaderHeartbeat(request.FromNodeId);
            return Ok(new
            {
                LeaderAlive = alive,
                LeaderId = leaderId,
                Message = message
            });
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Узел не найден",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("propose")]
    public ActionResult Propose([FromBody] ProposeValueRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Value))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Некорректное предложение",
                Detail = "Value (DeliveryStatus) must be a non-empty string."
            });
        }

        var result = cluster.Propose(request.Value);
        return Ok(new
        {
            result.Achieved,
            result.Message,
            result.Majority,
            result.YesVotes,
            result.NoVotes,
            result.NoResponse,
            result.CommittedValue
        });
    }
}

public sealed record NodeAvailabilityRequest(bool Available);
public sealed record HeartbeatFromRequest(int FromNodeId);
public sealed record ProposeValueRequest(string Value);
