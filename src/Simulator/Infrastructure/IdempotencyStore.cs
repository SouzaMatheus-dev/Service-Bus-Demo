using System.Collections.Concurrent;

namespace Simulator.Infrastructure;

public interface IIdempotencyStore
{
    bool TryMarkProcessed(string key);
}

internal sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly ConcurrentDictionary<string, byte> _processed = new();
    public bool TryMarkProcessed(string key) => _processed.TryAdd(key, 0);
}
