namespace ServiceBusDemo.Contracts;

/// <summary>
/// Resposta padrão dos endpoints de publicação (202 Accepted).
/// </summary>
public record PublishResult
{
    public required string CorrelationId { get; init; }
    public required string MessageId { get; init; }
}
