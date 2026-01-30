using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Contracts;
using ServiceBusDemo.Contracts.Events;
using Simulator.Messaging;
using Simulator.Observability;

namespace Simulator.Controllers;

[ApiController]
[Route("events")]
public class EventsController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly InMemoryBus _bus;
    private readonly ILogger<EventsController> _logger;

    public EventsController(InMemoryBus bus, ILogger<EventsController> logger)
    {
        _bus = bus;
        _logger = logger;
    }

    [HttpPost("order-paid")]
    [ProducesResponseType(typeof(PublishResult), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> PostOrderPaid(
        [FromBody] OrderPaidEvent evt,
        [FromQuery] string? subject,
        [FromQuery] string? priority,
        CancellationToken ct)
    {
        var correlationId = HttpContext.Items[CorrelationIdConstants.ItemKey] as string ?? Guid.NewGuid().ToString("N");
        var messageId = Guid.NewGuid().ToString("N");
        _logger.LogInformation(
            "Publicando evento order-paid (simulador). OrderId={OrderId}, Amount={Amount}, CorrelationId={CorrelationId}",
            evt.OrderId, evt.Amount, correlationId);

        var body = JsonSerializer.SerializeToUtf8Bytes(evt, JsonOptions);
        var props = new Dictionary<string, object?> { ["CorrelationId"] = correlationId };
        if (!string.IsNullOrEmpty(priority)) props["Priority"] = priority;
        var envelope = new InMemoryEnvelope
        {
            MessageId = messageId,
            CorrelationId = correlationId,
            Subject = subject ?? "order-paid",
            Body = body,
            ApplicationProperties = props
        };
        await _bus.PublishToOrdersTopicAsync(envelope, ct).ConfigureAwait(false);

        return Accepted(new PublishResult { CorrelationId = correlationId, MessageId = messageId });
    }
}
