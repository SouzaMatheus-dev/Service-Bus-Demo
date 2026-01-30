using System.Collections.Concurrent;

namespace Worker.Billing.Infrastructure;

/// <summary>
/// Armazenamento in-memory para idempotência (demo). Em produção use Redis ou SQL:
/// Redis: SET key NX EX seconds; SQL: INSERT com chave única ou MERGE.
/// </summary>
public interface IIdempotencyStore
{
    bool TryMarkProcessed(string key);
}

public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly ConcurrentDictionary<string, byte> _processed = new();

    public bool TryMarkProcessed(string key) => _processed.TryAdd(key, 0);
}
