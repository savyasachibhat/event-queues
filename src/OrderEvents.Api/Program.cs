using OrderEvents.Api.Data;
using OrderEvents.Api.Messaging;
using OrderEvents.Api.Processors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Same reasoning as the background-jobs project: branch on the environment once, directly here,
// rather than trying to swap providers after the host is built. RabbitMQ's connection here is
// lazy (unlike Hangfire's), so this isn't strictly required for messaging - but it keeps one
// consistent pattern for "what does Testing get instead of the real infrastructure" across both
// the database and the event bus.
var isTesting = builder.Environment.IsEnvironment("Testing");
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

if (!isTesting)
{
    try
    {
        using var bootstrapContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connectionString).Options);
        bootstrapContext.Database.Migrate();
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Warning: could not migrate the database before startup: {ex.Message}");
    }
}

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

if (isTesting)
{
    var testDatabaseName = builder.Configuration["TestDatabaseName"] ?? Guid.NewGuid().ToString();
    builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(testDatabaseName));
}
else
{
    builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
}

builder.Services.AddScoped<OrderCompletionChecker>();
builder.Services.AddScoped<InventoryProcessor>();
builder.Services.AddScoped<NotificationProcessor>();
builder.Services.AddScoped<PaymentProcessor>();

if (isTesting)
{
    // A real broker connection is never attempted in tests - nothing below this branch runs.
    builder.Services.AddSingleton<InMemoryEventBus>();
    builder.Services.AddSingleton<IEventBus>(sp => sp.GetRequiredService<InMemoryEventBus>());
}
else
{
    builder.Services.AddSingleton<RabbitMqConnectionProvider>();
    builder.Services.AddSingleton<IEventBus, RabbitMqEventBus>();
    builder.Services.AddHostedService<InventoryConsumerService>();
    builder.Services.AddHostedService<NotificationConsumerService>();
    builder.Services.AddHostedService<PaymentConsumerService>();

    // A RabbitMQ outage shouldn't take the whole API down - an unhandled exception in a
    // BackgroundService's ExecuteAsync stops the host by default.
    builder.Services.Configure<HostOptions>(options => options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
}

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Order Events", Version = "v1" }));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapControllers();

if (!isTesting)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var connectionProvider = scope.ServiceProvider.GetRequiredService<RabbitMqConnectionProvider>();
        var connection = await connectionProvider.GetConnectionAsync();
        await RabbitMqTopologyInitializer.DeclareAsync(connection);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex,
            "Could not connect to RabbitMQ or declare its topology. The API will still start, but placing an " +
            "order will fail until a reachable RabbitMQ connection is available.");
    }
}

app.Run();

public partial class Program;
