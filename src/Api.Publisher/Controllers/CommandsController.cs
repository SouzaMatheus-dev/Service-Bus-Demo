using Api.Publisher.Observability;
using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Contracts;
using ServiceBusDemo.Contracts.Commands;
using ServiceBusDemo.Messaging;
using ServiceBusDemo.Messaging.Observability;

namespace Api.Publisher.Controllers;

[ApiController]
[Route("commands")]
public class CommandsController : ControllerBase
{
    private readonly ServiceBusPublisher _publisher;
    private readonly ILogger<CommandsController> _logger;

    public CommandsController(ServiceBusPublisher publisher, ILogger<CommandsController> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    /// <summary>
    /// Envia um command de billing para a fila billing-queue. Retorna 202 Accepted com correlationId.
    /// </summary>
    [HttpPost("billing")]
    [ProducesResponseType(typeof(PublishResult), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> PostBilling([FromBody] BillingCommand command, CancellationToken ct)
    {
        var correlationId = HttpContext.Items[CorrelationId.PropertyName] as string;
        _logger.LogInformation(
            "Recebido command billing. OrderId={OrderId}, Amount={Amount}, CorrelationId={CorrelationId}",
            command.OrderId, command.Amount, correlationId);

        var (messageId, corrId) = await _publisher.SendBillingCommandAsync(command, correlationId, ct).ConfigureAwait(false);

        return Accepted(new PublishResult { CorrelationId = corrId, MessageId = messageId });
    }
}
