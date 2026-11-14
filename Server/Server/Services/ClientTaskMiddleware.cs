namespace Server.Services;

public sealed class ClientTaskMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ClientTaskMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var clientId = context.Request.Headers["X-Client-Id"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(clientId))
            clientId = "Unknown";

        var operation = $"{context.Request.Method} {context.Request.Path}";
        var startTime = DateTime.Now;

        await Task.Run(async () =>
        {
            var taskId = Task.CurrentId ?? -1;

            _logger.LogInformation(
                $"[START] {startTime:HH:mm:ss.fff} | " +
                $"Client: {clientId} | " +
                $"Operation: {operation} | " +
                $"Task: {taskId}");

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(0));
                await _next(context);
            }
            finally
            {
                var endTime = DateTime.Now;

                _logger.LogInformation(
                    $"[END]   {endTime:HH:mm:ss.fff} | " +
                    $"Client: {clientId} | " +
                    $"Operation: {operation} | " +
                    $"Task: {taskId}");
            }
        });
    }
}