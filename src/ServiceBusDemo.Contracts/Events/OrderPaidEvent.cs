namespace ServiceBusDemo.Contracts.Events;

/// <summary>
/// Evento publicado no topic de pedidos (múltiplos assinantes possíveis via subscriptions).
/// </summary>
public record OrderPaidEvent
{
    public required string OrderId { get; init; }
    public decimal Amount { get; init; }
    public string? CustomerId { get; init; }
    public DateTime PaidAtUtc { get; init; }
}
