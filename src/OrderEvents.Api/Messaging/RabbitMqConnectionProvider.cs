using RabbitMQ.Client;

namespace OrderEvents.Api.Messaging;

// One shared connection, reused by the publisher and every consumer - RabbitMQ connections are
// meant to be long-lived; channels (created per publish, or one per consumer) are the
// lightweight, cheap-to-open part.
public class RabbitMqConnectionProvider(IConfiguration configuration) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            var connectionString = configuration.GetConnectionString("RabbitMq")
                ?? throw new InvalidOperationException("Missing 'RabbitMq' connection string.");

            var factory = new ConnectionFactory { Uri = new Uri(connectionString) };
            _connection = await factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.CloseAsync();
            _connection.Dispose();
        }

        _lock.Dispose();
    }
}
