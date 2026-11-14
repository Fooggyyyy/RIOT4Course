using Microsoft.AspNetCore.Mvc;

namespace Server.Controllers;

[ApiController]
[Route("api/time")]
public sealed class TimeController(IConfiguration configuration, ILogger<TimeController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ServerTimeResponse>> Get(CancellationToken cancellationToken)
    {
        var delay = Math.Max(0, configuration.GetValue<int>("TimeSynchronization:ResponseDelayMilliseconds"));
        var requestTime = DateTime.UtcNow;
        if (delay > 0)
            await Task.Delay(delay, cancellationToken);

        var serverTime = DateTime.UtcNow;
        var clientId = Request.Headers["X-Client-Id"].FirstOrDefault() ?? "Unknown";
        logger.LogInformation("[{Time}] {Client} -> TIME_RESPONSE server={ServerTime}, delay={Delay}ms", serverTime.ToLocalTime().ToString("HH:mm:ss.fff"), clientId, serverTime, delay);
        return Ok(new ServerTimeResponse(serverTime, requestTime, delay));
    }
}

public sealed record ServerTimeResponse(DateTime ServerTime, DateTime RequestReceivedAt, int ArtificialDelayMilliseconds);
