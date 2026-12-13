using Infastructure;
using Infastructure.BusinessLogic;
using Infastructure.BusinessLogic.Consensus;
using Infastructure.BusinessLogic.PubSub;
using Infastructure.BusinessLogic.Replication;
using Microsoft.EntityFrameworkCore;
using Server.Services;

var appMode = Infastructure.BusinessLogic.AppModeSettings.GetMode();
Console.WriteLine($"Delivery Server v1.1-cicd | Application mode: {appMode}");

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddConsole();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<ReplicaFailoverRouter>();
builder.Services.AddScoped<DeliveryReplicaSynchronizer>();
builder.Services.AddDbContext<DeliveryDbContext>((services, options) =>
{
    var router = services.GetRequiredService<ReplicaFailoverRouter>();
    var instance = router.Select();
    var connectionName = instance == DataInstance.Primary
        ? "PrimaryConnection"
        : "ReplicaConnection";
    var connection = builder.Configuration.GetConnectionString(connectionName)
        ?? builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException($"Connection string '{connectionName}' is not configured.");
    options.UseSqlServer(connection);
});

builder.Services.AddSingleton<PubSubJournal>();
builder.Services.AddSingleton<PubSubRuntime>();
builder.Services.AddSingleton<IDeliveryEventPublisher>(sp => sp.GetRequiredService<PubSubRuntime>().Publisher);
builder.Services.AddSingleton<ConsensusJournal>();
builder.Services.AddSingleton<ConsensusCluster>();
builder.Services.AddScoped<DeliveryService>();
builder.Services.AddSingleton<CourierReservationStore>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<ClientTaskMiddleware>();

app.UseAuthorization();

app.MapControllers();

app.MapGet("/api/config/mode", () => Results.Ok(new
{
    Mode = Infastructure.BusinessLogic.AppModeSettings.GetMode(),
    Source = Environment.GetEnvironmentVariable(Infastructure.BusinessLogic.AppModeSettings.EnvironmentVariableName) is null
        ? "default"
        : "environment",
    Version = "1.1-cicd"
}));

await DatabaseSeeder.Seed(app.Services);

var startupLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
startupLogger.LogInformation("Delivery Server v1.1-cicd started. Application mode: {AppMode}", Infastructure.BusinessLogic.AppModeSettings.GetMode());

app.Run();
