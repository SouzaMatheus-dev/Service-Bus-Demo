namespace ServiceBusDemo.Contracts.Commands;

/// <summary>
/// Command enviado para a fila de billing (um consumidor, processamento direto).
/// </summary>
public record BillingCommand
{
    public required string OrderId { get; init; }
    public decimal Amount { get; init; }
    public string? CustomerId { get; init; }
    public string? Description { get; init; }
}
