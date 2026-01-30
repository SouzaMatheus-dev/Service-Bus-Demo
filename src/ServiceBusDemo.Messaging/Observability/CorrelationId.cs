namespace ServiceBusDemo.Messaging.Observability;

/// <summary>
/// Nomes de headers/propriedades usados para correlation id (rastreamento distribuído).
/// </summary>
public static class CorrelationId
{
    public const string HeaderName = "X-Correlation-Id";
    public const string PropertyName = "CorrelationId";
}
