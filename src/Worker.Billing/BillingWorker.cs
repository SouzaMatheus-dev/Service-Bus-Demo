using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Options;
using ServiceBusDemo.Contracts.Commands;
using ServiceBusDemo.Messaging;
using ServiceBusDemo.Messaging.Options;
using Worker.Billing.Infrastructure;

namespace Worker.Billing;

public sealed class BillingWorker : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly ServiceBusClientFactory _clientFactory;
    private readonly ServiceBusOptions _sbOptions;
    private readonly ProcessorOptions _processorOptions;
    private readonly IIdempotencyStore _idempotency;
    private readonly ILogger<BillingWorker> _logger;

    public BillingWorker(
        ServiceBusClientFactory clientFactory,
        IOptions<ServiceBusOptions> sbOptions,
        IOptions<ProcessorOptions> processorOptions,
        IIdempotencyStore idempotency,
        ILogger<BillingWorker> logger)
    {
        _clientFactory = clientFactory;
        _sbOptions = sbOptions.Value;
        _processorOptions = processorOptions.Value;
        _idempotency = idempotency;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var client = _clientFactory.GetClient();
        var processor = client.CreateProcessor(_sbOptions.BillingQueueName, new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = _processorOptions.MaxConcurrentCalls,
            PrefetchCount = _processorOptions.PrefetchCount
        });

        processor.ProcessMessageAsync += ProcessMessageAsync;
        processor.ProcessErrorAsync += ProcessErrorAsync;

        await processor.StartProcessingAsync(stoppingToken).ConfigureAwait(false);
        _logger.LogInformation("BillingWorker iniciado. Queue={Queue}, MaxConcurrentCalls={MaxConcurrentCalls}",
            _sbOptions.BillingQueueName, _processorOptions.MaxConcurrentCalls);

        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(false);
    }

    private async Task ProcessMessageAsync(ProcessMessageEventArgs args)
    {
        var messageId = args.Message.MessageId;
        var correlationId = args.Message.CorrelationId
            ?? (args.Message.ApplicationProperties.TryGetValue("CorrelationId", out var c) ? c?.ToString() : null);
        using (_logger.BeginScope(new Dictionary<string, object?>
        {
            ["MessageId"] = messageId,
            ["CorrelationId"] = correlationId ?? "(none)"
        }))
        {
            var body = args.Message.Body.ToString();
            BillingCommand? command;
            try
            {
                command = JsonSerializer.Deserialize<BillingCommand>(body, JsonOptions);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Payload inválido. MessageId={MessageId}", messageId);
                await args.AbandonMessageAsync(args.Message).ConfigureAwait(false);
                return;
            }

            if (command == null)
            {
                _logger.LogWarning("Command nulo. MessageId={MessageId}", messageId);
                await args.CompleteMessageAsync(args.Message).ConfigureAwait(false);
                return;
            }

            var idempotencyKey = $"{command.OrderId}:{messageId}";
            if (!_idempotency.TryMarkProcessed(idempotencyKey))
            {
                _logger.LogInformation("Mensagem já processada (idempotência). Key={Key}", idempotencyKey);
                await args.CompleteMessageAsync(args.Message).ConfigureAwait(false);
                return;
            }

            if (command.Amount < 0)
            {
                _logger.LogWarning("Amount negativo rejeitado. OrderId={OrderId}, Amount={Amount}. Será retry e depois DLQ.",
                    command.OrderId, command.Amount);
                throw new InvalidOperationException($"Amount inválido: {command.Amount}. Simulação de falha para retry/DLQ.");
            }

            _logger.LogInformation(
                "Billing processado. OrderId={OrderId}, Amount={Amount}, CustomerId={CustomerId}",
                command.OrderId, command.Amount, command.CustomerId);

            await args.CompleteMessageAsync(args.Message).ConfigureAwait(false);
        }
    }

    private Task ProcessErrorAsync(ProcessErrorEventArgs args)
    {
        _logger.LogError(args.Exception,
            "Erro no processor. Source={Source}, EntityPath={EntityPath}, ErrorSource={ErrorSource}",
            args.ErrorSource, args.EntityPath, args.ErrorSource);
        return Task.CompletedTask;
    }
}
