using Microsoft.Extensions.Logging;

namespace Infastructure.BusinessLogic;

public enum CourierSynchronizationMode
{
    Lock,
    SemaphoreSlim
}

public sealed class CourierReservationStore(ILogger<CourierReservationStore> logger)
{
    private readonly object syncObject = new();
    private readonly SemaphoreSlim semaphore = new(1, 1);
    private readonly HashSet<int> reservedCourierIds = [];

    public Task<bool> TryReserveAsync(int courierId, string clientId, CourierSynchronizationMode mode, CancellationToken cancellationToken = default) =>
        mode == CourierSynchronizationMode.Lock
            ? Task.FromResult(TryReserveWithLock(courierId, clientId))
            : TryReserveWithSemaphoreAsync(courierId, clientId, cancellationToken);

    public void Release(int courierId)
    {
        lock (syncObject)
            reservedCourierIds.Remove(courierId);
    }

    private bool TryReserveWithLock(int courierId, string clientId)
    {
        logger.LogInformation("[{Time}] {Client} -> START Reserve courier {CourierId}", Timestamp(), clientId, courierId);
        lock (syncObject)
        {
            logger.LogInformation("[{Time}] {Client} -> LOCK", Timestamp(), clientId);
            try
            {
                var available = reservedCourierIds.Contains(courierId) ? 0 : 1;
                logger.LogInformation("[{Time}] {Client} -> Available = {Available}", Timestamp(), clientId, available);
                var success = reservedCourierIds.Add(courierId);
                logger.LogInformation("[{Time}] {Client} -> {Result}", Timestamp(), clientId, success ? "SUCCESS" : "FAIL");
                return success;
            }
            finally
            {
                logger.LogInformation("[{Time}] {Client} -> UNLOCK", Timestamp(), clientId);
            }
        }
    }

    private async Task<bool> TryReserveWithSemaphoreAsync(int courierId, string clientId, CancellationToken cancellationToken)
    {
        logger.LogInformation("[{Time}] {Client} -> START Reserve courier {CourierId} (SemaphoreSlim)", Timestamp(), clientId, courierId);
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            logger.LogInformation("[{Time}] {Client} -> LOCK (SemaphoreSlim)", Timestamp(), clientId);
            var available = reservedCourierIds.Contains(courierId) ? 0 : 1;
            logger.LogInformation("[{Time}] {Client} -> Available = {Available}", Timestamp(), clientId, available);
            var success = reservedCourierIds.Add(courierId);
            logger.LogInformation("[{Time}] {Client} -> {Result}", Timestamp(), clientId, success ? "SUCCESS" : "FAIL");
            return success;
        }
        finally
        {
            logger.LogInformation("[{Time}] {Client} -> UNLOCK (SemaphoreSlim)", Timestamp(), clientId);
            semaphore.Release();
        }
    }

    private static string Timestamp() => DateTime.UtcNow.ToLocalTime().ToString("HH:mm:ss.fff");
}

