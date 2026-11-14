using Microsoft.EntityFrameworkCore;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (DbUpdateException)
        {
            var clientId =
                context.Request.Headers["X-Client-Id"].FirstOrDefault()
                ?? "Unknown";

            var operation =
                $"{context.Request.Method} {context.Request.Path}";

            _logger.LogWarning(
               $"[CONFLICT] {DateTime.Now:HH:mm:ss.fff} | " +
               $"Client: {clientId} | " +
               $"Operation: {operation} | " +
               $"Delivery for this order already exists.");

            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = StatusCodes.Status409Conflict;

                await context.Response.WriteAsJsonAsync(new
                {
                    title = "Конфликт при сохранении",
                    status = 409,
                    detail = "Доставка для данного заказа уже существует."
                });
            }
        }
        catch (Infastructure.BusinessLogic.Replication.ReplicaUnavailableException exception)
        {
            _logger.LogWarning(exception, "Both data instances are unavailable.");
            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                await context.Response.WriteAsJsonAsync(new
                {
                    title = "Хранилища данных недоступны",
                    status = StatusCodes.Status503ServiceUnavailable,
                    detail = "Primary и Replica недоступны. Повторите запрос после восстановления одного из экземпляров."
                });
            }
        }
        catch (Infastructure.BusinessLogic.PubSub.BrokerUnavailableException exception)
        {
            _logger.LogWarning(exception, "All Pub/Sub brokers are unavailable.");
            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                await context.Response.WriteAsJsonAsync(new
                {
                    title = "Broker недоступен",
                    status = StatusCodes.Status503ServiceUnavailable,
                    detail = exception.Message
                });
            }
        }
    }
}
