namespace ServiceBusDemo.Messaging.Options;

/// <summary>
/// Opções do processor (MaxConcurrentCalls, PrefetchCount, etc.).
/// </summary>
public class ProcessorOptions
{
    public const string SectionName = "Processor";

    public int MaxConcurrentCalls { get; set; } = 4;
    public int PrefetchCount { get; set; } = 0;
}
