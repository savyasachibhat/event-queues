using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace OrderEvents.Tests.Integration;

// RabbitMQ's connection here is lazy (unlike Hangfire's SQL Server storage in the background-jobs
// project), so a test factory *could* get away with just swapping IEventBus the usual way. But
// Program.cs already branches on the hosting environment for the database, so the "Testing"
// environment also swaps the event bus there - one consistent switch instead of two different
// mechanisms for "what does Testing get instead of the real infrastructure".
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _testDatabaseName = $"OrderEventsTests-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TestDatabaseName"] = _testDatabaseName,
            });
        });
    }
}
