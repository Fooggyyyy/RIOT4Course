using Entitys;
using Infastructure;
using Microsoft.EntityFrameworkCore;

namespace Server.Services;

public static class DatabaseSeeder
{
    public static async Task Seed(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DeliveryDbContext>();
        await context.Database.EnsureCreatedAsync();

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
        if (currentOrderCount >= targetOrderCount)
            return;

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
}
