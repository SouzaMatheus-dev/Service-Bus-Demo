using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ServiceBusDemo.Messaging.Options;

namespace ServiceBusDemo.Messaging;

/// <summary>
/// Factory que encapsula a criação do ServiceBusClient (singleton recomendado).
/// </summary>
public sealed class ServiceBusClientFactory
{
    private readonly ServiceBusOptions _options;
    private readonly ILogger<ServiceBusClientFactory> _logger;
    private Azure.Messaging.ServiceBus.ServiceBusClient? _client;
    private readonly object _lock = new();

    public ServiceBusClientFactory(
        IOptions<ServiceBusOptions> options,
        ILogger<ServiceBusClientFactory> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public Azure.Messaging.ServiceBus.ServiceBusClient GetClient()
    {
        if (_client != null)
            return _client;

        lock (_lock)
        {
            if (_client != null)
                return _client;

            if (string.IsNullOrWhiteSpace(_options.ConnectionString))
            {
                _logger.LogWarning("ServiceBus ConnectionString não configurada");
                throw new InvalidOperationException("ServiceBus:ConnectionString é obrigatória.");
            }

            _client = new Azure.Messaging.ServiceBus.ServiceBusClient(_options.ConnectionString);
            _logger.LogInformation("ServiceBusClient criado");
            return _client;
        }
    }
}
