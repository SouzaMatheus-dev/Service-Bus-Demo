namespace Simulator.Messaging;

/// <summary>
/// Envelope de mensagem em memória (simula ServiceBusMessage).
/// </summary>
public sealed class InMemoryEnvelope
{
    public required string MessageId { get; init; }
    public required string CorrelationId { get; init; }
    public string? Subject { get; init; }
    public required byte[] Body { get; init; }
    public IReadOnlyDictionary<string, object?>? ApplicationProperties { get; init; }
}
