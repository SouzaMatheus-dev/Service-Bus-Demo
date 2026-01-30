using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Contracts;
using ServiceBusDemo.Contracts.Events;
using ServiceBusDemo.Messaging;
using ServiceBusDemo.Messaging.Observability;

namespace Api.Publisher.Controllers;

[ApiController]
[Route("events")]
public class EventsController : ControllerBase
{
    private readonly ServiceBusPublisher _publisher;
    private readonly ILogger<EventsController> _logger;

    public EventsController(ServiceBusPublisher publisher, ILogger<EventsController> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    /// <summary>
    /// Publica evento order-paid no topic orders-topic com Subject, Priority e CorrelationId.
    /// </summary>
    [HttpPost("order-paid")]
    [ProducesResponseType(typeof(PublishResult), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> PostOrderPaid(
        [FromBody] OrderPaidEvent evt,
        [FromQuery] string? subject,
        [FromQuery] string? priority,
        CancellationToken ct)
    {
        var correlationId = HttpContext.Items[CorrelationId.PropertyName] as string;
        _logger.LogInformation(
            "Publicando evento order-paid. OrderId={OrderId}, Amount={Amount}, CorrelationId={CorrelationId}",
            evt.OrderId, evt.Amount, correlationId);

        var (messageId, corrId) = await _publisher.PublishOrderPaidEventAsync(
            evt, correlationId, subject ?? "order-paid", priority, ct).ConfigureAwait(false);

        return Accepted(new PublishResult { CorrelationId = corrId, MessageId = messageId });
    }
}
