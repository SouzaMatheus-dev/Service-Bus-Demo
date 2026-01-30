using System.Text.Json;
using ServiceBusDemo.Contracts.Commands;
using Simulator.Infrastructure;
using Simulator.Messaging;

namespace Simulator.Workers;

/// <summary>
/// Consome da "billing-queue" em memória; mesma lógica do Worker.Billing (idempotência, amount &lt; 0 falha).
/// </summary>
public sealed class BillingProcessor : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly InMemoryBus _bus;
    private readonly IIdempotencyStore _idempotency;
    private readonly ILogger<BillingProcessor> _logger;

    public BillingProcessor(InMemoryBus bus, IIdempotencyStore idempotency, ILogger<BillingProcessor> logger)
    {
        _bus = bus;
        _idempotency = idempotency;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BillingProcessor (simulador) iniciado. Consumindo billing-queue em memória.");
        await foreach (var envelope in _bus.BillingQueueReader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await ProcessAsync(envelope).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao processar mensagem. MessageId={MessageId}", envelope.MessageId);
            }
        }
    }

    private Task ProcessAsync(InMemoryEnvelope envelope)
    {
        var messageId = envelope.MessageId;
        var correlationId = envelope.CorrelationId;
        using (_logger.BeginScope(new Dictionary<string, object?>
        {
            ["MessageId"] = messageId,
            ["CorrelationId"] = correlationId ?? "(none)"
        }))
        {
            BillingCommand? command;
            try
            {
                command = JsonSerializer.Deserialize<BillingCommand>(envelope.Body, JsonOptions);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Payload inválido. MessageId={MessageId}", messageId);
                return Task.CompletedTask;
            }

            if (command == null)
            {
                _logger.LogWarning("Command nulo. MessageId={MessageId}", messageId);
                return Task.CompletedTask;
            }

            var idempotencyKey = $"{command.OrderId}:{messageId}";
            if (!_idempotency.TryMarkProcessed(idempotencyKey))
            {
                _logger.LogInformation("Mensagem já processada (idempotência). Key={Key}", idempotencyKey);
                return Task.CompletedTask;
            }

            if (command.Amount < 0)
            {
                _logger.LogWarning("Amount negativo rejeitado. OrderId={OrderId}, Amount={Amount}. Simulação de falha (DLQ).",
                    command.OrderId, command.Amount);
                throw new InvalidOperationException($"Amount inválido: {command.Amount}. Simulação de falha para retry/DLQ.");
            }

            _logger.LogInformation(
                "Billing processado (simulador). OrderId={OrderId}, Amount={Amount}, CustomerId={CustomerId}",
                command.OrderId, command.Amount, command.CustomerId);
        }

        return Task.CompletedTask;
    }
}
