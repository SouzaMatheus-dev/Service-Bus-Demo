using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Contracts;
using ServiceBusDemo.Contracts.Commands;
using Simulator.Messaging;
using Simulator.Observability;

namespace Simulator.Controllers;

[ApiController]
[Route("commands")]
public class CommandsController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly InMemoryBus _bus;
    private readonly ILogger<CommandsController> _logger;

    public CommandsController(InMemoryBus bus, ILogger<CommandsController> logger)
    {
        _bus = bus;
        _logger = logger;
    }

    [HttpPost("billing")]
    [ProducesResponseType(typeof(PublishResult), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> PostBilling([FromBody] BillingCommand command, CancellationToken ct)
    {
        var correlationId = HttpContext.Items[CorrelationIdConstants.ItemKey] as string ?? Guid.NewGuid().ToString("N");
        var messageId = Guid.NewGuid().ToString("N");
        _logger.LogInformation(
            "Recebido command billing (simulador). OrderId={OrderId}, Amount={Amount}, CorrelationId={CorrelationId}",
            command.OrderId, command.Amount, correlationId);

        var body = JsonSerializer.SerializeToUtf8Bytes(command, JsonOptions);
        var envelope = new InMemoryEnvelope
        {
            MessageId = messageId,
            CorrelationId = correlationId,
            Body = body,
            ApplicationProperties = new Dictionary<string, object?> { ["CorrelationId"] = correlationId }
        };
        await _bus.SendToBillingAsync(envelope, ct).ConfigureAwait(false);

        return Accepted(new PublishResult { CorrelationId = correlationId, MessageId = messageId });
    }
}
