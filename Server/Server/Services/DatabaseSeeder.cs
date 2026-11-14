using Entitys;
using Infastructure;
using Microsoft.EntityFrameworkCore;

namespace Server.Services;

public static class DatabaseSeeder
{
    public static async Task Seed(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("DatabaseSeeder");

        var context = scope.ServiceProvider.GetRequiredService<DeliveryDbContext>();
        await EnsureDatabaseReady(context, logger);

        if (!await context.Customers.AnyAsync())
            context.Customers.AddRange(
                new Customer { Name = "Иван Иванов" },
                new Customer { Name = "Анна Петрова" });

        if (!await context.Locations.AnyAsync())
            context.Locations.AddRange(new Location(), new Location());

        if (!await context.Couriers.AnyAsync())
            context.Couriers.AddRange(new Courier(), new Courier(), new Courier());

        await context.SaveChangesAsync();

        const int targetOrderCount = 100;
        var currentOrderCount = await context.Orders.CountAsync();
        if (currentOrderCount < targetOrderCount)
        {
            var customerIds = await context.Customers.OrderBy(x => x.Id).Select(x => x.Id).ToListAsync();
            var locationIds = await context.Locations.OrderBy(x => x.Id).Select(x => x.Id).ToListAsync();

            for (var index = currentOrderCount; index < targetOrderCount; index++)
            {
                context.Orders.Add(new Order
                {
                    CustomerId = customerIds[index % customerIds.Count],
                    LocationId = locationIds[index % locationIds.Count]
                });
            }

            await context.SaveChangesAsync();
        }

        var synchronizer = scope.ServiceProvider.GetRequiredService<DeliveryReplicaSynchronizer>();
        await synchronizer.SynchronizeAsync(
            Infastructure.BusinessLogic.Replication.DataInstance.Primary,
            Infastructure.BusinessLogic.Replication.DataInstance.Replica);
    }

    private static async Task EnsureDatabaseReady(DeliveryDbContext context, ILogger logger)
    {
        const int maxAttempts = 30;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await context.Database.EnsureCreatedAsync();
                logger.LogInformation("Database is ready (attempt {Attempt}).", attempt);
                return;
            }
            catch (Exception exception) when (attempt < maxAttempts)
            {
                logger.LogWarning(
                    exception,
                    "Database is not ready yet (attempt {Attempt}/{MaxAttempts}). Retrying...",
                    attempt,
                    maxAttempts);
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }
}
