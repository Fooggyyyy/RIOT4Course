using Entitys;
using Infastructure;
using Infastructure.BusinessLogic.Replication;
using Microsoft.EntityFrameworkCore;

namespace Server.Services;

public sealed class DeliveryReplicaSynchronizer(
    IConfiguration configuration,
    ILogger<DeliveryReplicaSynchronizer> logger)
{
    public async Task SynchronizeAsync(
        DataInstance source,
        DataInstance destination,
        CancellationToken cancellationToken = default)
    {
        await using var sourceContext = CreateContext(source);
        await using var destinationContext = CreateContext(destination);

        await sourceContext.Database.EnsureCreatedAsync(cancellationToken);
        await destinationContext.Database.EnsureCreatedAsync(cancellationToken);

        var customers = await sourceContext.Customers.AsNoTracking().ToListAsync(cancellationToken);
        var locations = await sourceContext.Locations.AsNoTracking().ToListAsync(cancellationToken);
        var couriers = await sourceContext.Couriers.AsNoTracking().ToListAsync(cancellationToken);
        var orders = await sourceContext.Orders.AsNoTracking().ToListAsync(cancellationToken);
        var deliveries = await sourceContext.Deliveries.AsNoTracking().ToListAsync(cancellationToken);

        await using var transaction = await destinationContext.Database.BeginTransactionAsync(cancellationToken);
        await destinationContext.Deliveries.ExecuteDeleteAsync(cancellationToken);
        await destinationContext.Orders.ExecuteDeleteAsync(cancellationToken);
        await destinationContext.Locations.ExecuteDeleteAsync(cancellationToken);
        await destinationContext.Couriers.ExecuteDeleteAsync(cancellationToken);
        await destinationContext.Customers.ExecuteDeleteAsync(cancellationToken);

        await InsertWithIdentityAsync(
            destinationContext,
            destinationContext.Customers,
            customers,
            "Customers",
            cancellationToken);
        await InsertWithIdentityAsync(
            destinationContext,
            destinationContext.Locations,
            locations,
            "Locations",
            cancellationToken);
        await InsertWithIdentityAsync(
            destinationContext,
            destinationContext.Couriers,
            couriers,
            "Couriers",
            cancellationToken);
        await InsertWithIdentityAsync(
            destinationContext,
            destinationContext.Orders,
            orders,
            "Orders",
            cancellationToken);
        await InsertWithIdentityAsync(
            destinationContext,
            destinationContext.Deliveries,
            deliveries,
            "Deliveries",
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Replication -> SUCCESS: {Source} copied to {Destination}. Records: customers={Customers}, orders={Orders}, deliveries={Deliveries}",
            source, destination, customers.Count, orders.Count, deliveries.Count);
    }

    private static async Task InsertWithIdentityAsync<TEntity>(
        DeliveryDbContext context,
        DbSet<TEntity> dbSet,
        IReadOnlyCollection<TEntity> entities,
        string tableName,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        if (entities.Count == 0)
            return;

        var (enableIdentityInsert, disableIdentityInsert) = tableName switch
        {
            "Customers" => (
                "SET IDENTITY_INSERT [dbo].[Customers] ON",
                "SET IDENTITY_INSERT [dbo].[Customers] OFF"),
            "Locations" => (
                "SET IDENTITY_INSERT [dbo].[Locations] ON",
                "SET IDENTITY_INSERT [dbo].[Locations] OFF"),
            "Couriers" => (
                "SET IDENTITY_INSERT [dbo].[Couriers] ON",
                "SET IDENTITY_INSERT [dbo].[Couriers] OFF"),
            "Orders" => (
                "SET IDENTITY_INSERT [dbo].[Orders] ON",
                "SET IDENTITY_INSERT [dbo].[Orders] OFF"),
            "Deliveries" => (
                "SET IDENTITY_INSERT [dbo].[Deliveries] ON",
                "SET IDENTITY_INSERT [dbo].[Deliveries] OFF"),
            _ => throw new ArgumentOutOfRangeException(nameof(tableName), tableName, "Unknown replica table.")
        };

        await context.Database.ExecuteSqlRawAsync(
            enableIdentityInsert,
            cancellationToken);

        try
        {
            dbSet.AddRange(entities);
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                disableIdentityInsert,
                CancellationToken.None);
        }
    }

    private DeliveryDbContext CreateContext(DataInstance instance)
    {
        var connectionName = instance == DataInstance.Primary
            ? "PrimaryConnection"
            : "ReplicaConnection";
        var connection = configuration.GetConnectionString(connectionName)
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException($"Connection string '{connectionName}' is not configured.");

        var options = new DbContextOptionsBuilder<DeliveryDbContext>()
            .UseSqlServer(connection)
            .Options;

        return new DeliveryDbContext(options);
    }
}
