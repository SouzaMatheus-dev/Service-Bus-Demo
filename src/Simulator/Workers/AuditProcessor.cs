using System.Text.Json;
using ServiceBusDemo.Contracts.Events;
using Simulator.Messaging;

namespace Simulator.Workers;

/// <summary>
/// Consome da "audit-queue" em memória (mensagens do "topic" orders-topic simuladas).
/// </summary>
public sealed class AuditProcessor : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly InMemoryBus _bus;
    private readonly ILogger<AuditProcessor> _logger;

    public AuditProcessor(InMemoryBus bus, ILogger<AuditProcessor> logger)
    {
        _bus = bus;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AuditProcessor (simulador) iniciado. Consumindo audit-queue em memória (topic → subscription → queue).");
        await foreach (var envelope in _bus.AuditQueueReader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                Process(envelope);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao processar mensagem. MessageId={MessageId}", envelope.MessageId);
            }
        }
    }

    private void Process(InMemoryEnvelope envelope)
    {
        var messageId = envelope.MessageId;
        var correlationId = envelope.CorrelationId;
        var subject = envelope.Subject;
        using (_logger.BeginScope(new Dictionary<string, object?>
        {
            ["MessageId"] = messageId,
            ["CorrelationId"] = correlationId ?? "(none)",
            ["Subject"] = subject ?? "(none)"
        }))
        {
            var evt = JsonSerializer.Deserialize<OrderPaidEvent>(envelope.Body, JsonOptions);
            if (evt == null)
            {
                _logger.LogWarning("Evento nulo. MessageId={MessageId}", messageId);
                return;
            }

            _logger.LogInformation(
                "Audit registrado (simulador). OrderId={OrderId}, Amount={Amount}, PaidAtUtc={PaidAtUtc}, Subject={Subject}",
                evt.OrderId, evt.Amount, evt.PaidAtUtc, subject);
        }
    }
}
