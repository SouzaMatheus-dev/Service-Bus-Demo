using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Options;
using ServiceBusDemo.Contracts.Events;
using ServiceBusDemo.Messaging;
using ServiceBusDemo.Messaging.Options;

namespace Worker.Audit;

/// <summary>
/// Consome mensagens da audit-queue. As mensagens chegam via Topic (orders-topic) → Subscription (audit-subscription)
/// com Auto-Forward para audit-queue, garantindo isolamento e escalabilidade independente.
/// </summary>
public sealed class AuditWorker : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly ServiceBusClientFactory _clientFactory;
    private readonly ServiceBusOptions _sbOptions;
    private readonly ProcessorOptions _processorOptions;
    private readonly ILogger<AuditWorker> _logger;

    public AuditWorker(
        ServiceBusClientFactory clientFactory,
        IOptions<ServiceBusOptions> sbOptions,
        IOptions<ProcessorOptions> processorOptions,
        ILogger<AuditWorker> logger)
    {
        _clientFactory = clientFactory;
        _sbOptions = sbOptions.Value;
        _processorOptions = processorOptions.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var client = _clientFactory.GetClient();
        var processor = client.CreateProcessor(_sbOptions.AuditQueueName, new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = _processorOptions.MaxConcurrentCalls,
            PrefetchCount = _processorOptions.PrefetchCount
        });

        processor.ProcessMessageAsync += ProcessMessageAsync;
        processor.ProcessErrorAsync += ProcessErrorAsync;

        await processor.StartProcessingAsync(stoppingToken).ConfigureAwait(false);
        _logger.LogInformation(
            "AuditWorker iniciado. Queue={Queue} (mensagens do topic via subscription). MaxConcurrentCalls={MaxConcurrentCalls}",
            _sbOptions.AuditQueueName, _processorOptions.MaxConcurrentCalls);

        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(false);
    }

    private async Task ProcessMessageAsync(ProcessMessageEventArgs args)
    {
        var messageId = args.Message.MessageId;
        var correlationId = args.Message.CorrelationId
            ?? (args.Message.ApplicationProperties.TryGetValue("CorrelationId", out var c) ? c?.ToString() : null);
        var subject = args.Message.Subject;
        using (_logger.BeginScope(new Dictionary<string, object?>
        {
            ["MessageId"] = messageId,
            ["CorrelationId"] = correlationId ?? "(none)",
            ["Subject"] = subject ?? "(none)"
        }))
        {
            var body = args.Message.Body.ToString();
            OrderPaidEvent? evt;
            try
            {
                evt = JsonSerializer.Deserialize<OrderPaidEvent>(body, JsonOptions);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Payload inválido. MessageId={MessageId}", messageId);
                await args.AbandonMessageAsync(args.Message).ConfigureAwait(false);
                return;
            }

            if (evt == null)
            {
                _logger.LogWarning("Evento nulo. MessageId={MessageId}", messageId);
                await args.CompleteMessageAsync(args.Message).ConfigureAwait(false);
                return;
            }

            _logger.LogInformation(
                "Audit registrado. OrderId={OrderId}, Amount={Amount}, PaidAtUtc={PaidAtUtc}, Subject={Subject}",
                evt.OrderId, evt.Amount, evt.PaidAtUtc, subject);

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
