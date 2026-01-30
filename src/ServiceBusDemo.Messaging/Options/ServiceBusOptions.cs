namespace ServiceBusDemo.Messaging.Options;

/// <summary>
/// Configuração do Azure Service Bus (connection string e nomes de entidades).
/// </summary>
public class ServiceBusOptions
{
    public const string SectionName = "ServiceBus";

    public string ConnectionString { get; set; } = string.Empty;
    public string BillingQueueName { get; set; } = "billing-queue";
    public string OrdersTopicName { get; set; } = "orders-topic";
    public string AuditQueueName { get; set; } = "audit-queue";
}
