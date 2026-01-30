using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ServiceBusDemo.Messaging.Observability;
using ServiceBusDemo.Messaging.Options;

namespace ServiceBusDemo.Messaging;

/// <summary>
/// Publica mensagens em Queue (commands) e Topic (events) com correlation id e propriedades.
/// </summary>
public sealed class ServiceBusPublisher
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly ServiceBusClientFactory _clientFactory;
    private readonly ServiceBusOptions _options;
    private readonly ILogger<ServiceBusPublisher> _logger;

    public ServiceBusPublisher(
        ServiceBusClientFactory clientFactory,
        IOptions<ServiceBusOptions> options,
        ILogger<ServiceBusPublisher> logger)
    {
        _clientFactory = clientFactory;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Envia um command para a fila billing-queue.
    /// </summary>
    public async Task<(string MessageId, string CorrelationId)> SendBillingCommandAsync(
        object payload,
        string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var id = correlationId ?? Guid.NewGuid().ToString("N");
        var client = _clientFactory.GetClient();
        var sender = client.CreateSender(_options.BillingQueueName);
        await using (sender.ConfigureAwait(false))
        {
            var body = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
            var message = new Azure.Messaging.ServiceBus.ServiceBusMessage(body)
            {
                MessageId = Guid.NewGuid().ToString("N"),
                CorrelationId = id
            };
            message.ApplicationProperties[CorrelationId.PropertyName] = id;

            await sender.SendMessageAsync(message, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation(
                "Command enviado para {Queue}. MessageId={MessageId}, CorrelationId={CorrelationId}",
                _options.BillingQueueName, message.MessageId, id);
            return (message.MessageId, id);
        }
    }

    /// <summary>
    /// Publica um evento no topic orders-topic com Subject, Priority e CorrelationId.
    /// </summary>
    public async Task<(string MessageId, string CorrelationId)> PublishOrderPaidEventAsync(
        object payload,
        string? correlationId,
        string? subject = null,
        string? priority = null,
        CancellationToken cancellationToken = default)
    {
        var id = correlationId ?? Guid.NewGuid().ToString("N");
        var client = _clientFactory.GetClient();
        var sender = client.CreateSender(_options.OrdersTopicName);
        await using (sender.ConfigureAwait(false))
        {
            var body = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
            var message = new Azure.Messaging.ServiceBus.ServiceBusMessage(body)
            {
                MessageId = Guid.NewGuid().ToString("N"),
                CorrelationId = id,
                Subject = subject ?? "order-paid"
            };
            message.ApplicationProperties[CorrelationId.PropertyName] = id;
            if (!string.IsNullOrEmpty(priority))
                message.ApplicationProperties["Priority"] = priority;

            await sender.SendMessageAsync(message, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation(
                "Evento publicado em {Topic}. MessageId={MessageId}, CorrelationId={CorrelationId}, Subject={Subject}",
                _options.OrdersTopicName, message.MessageId, id, message.Subject);
            return (message.MessageId, id);
        }
    }
}
