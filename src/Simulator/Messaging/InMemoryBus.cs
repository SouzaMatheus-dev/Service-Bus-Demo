using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Simulator.Messaging;

/// <summary>
/// Barramento em memória: billing-queue e audit-queue (topic → subscription → queue simulada).
/// Um único processo envia e consome; sem Azure.
/// </summary>
public sealed class InMemoryBus
{
    private readonly Channel<InMemoryEnvelope> _billingQueue = Channel.CreateUnbounded<InMemoryEnvelope>();
    private readonly Channel<InMemoryEnvelope> _auditQueue = Channel.CreateUnbounded<InMemoryEnvelope>();

    public ChannelReader<InMemoryEnvelope> BillingQueueReader => _billingQueue.Reader;
    public ChannelWriter<InMemoryEnvelope> BillingQueueWriter => _billingQueue.Writer;

    public ChannelReader<InMemoryEnvelope> AuditQueueReader => _auditQueue.Reader;
    public ChannelWriter<InMemoryEnvelope> AuditQueueWriter => _auditQueue.Writer;

    /// <summary>
    /// Envia para billing-queue (command).
    /// </summary>
    public async ValueTask SendToBillingAsync(InMemoryEnvelope envelope, CancellationToken ct = default)
    {
        await _billingQueue.Writer.WriteAsync(envelope, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Publica no "topic" orders-topic: em memória encaminha direto para audit-queue (subscription → queue).
    /// </summary>
    public async ValueTask PublishToOrdersTopicAsync(InMemoryEnvelope envelope, CancellationToken ct = default)
    {
        await _auditQueue.Writer.WriteAsync(envelope, ct).ConfigureAwait(false);
    }
}
