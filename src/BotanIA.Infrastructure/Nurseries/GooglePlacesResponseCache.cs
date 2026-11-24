using System.Collections.Concurrent;

namespace BotanIA.Infrastructure.Nurseries;

public sealed class GooglePlacesResponseCache
{
    private readonly ConcurrentDictionary<string, CacheEntry> _entries = new();

    public bool TryGet<T>(string key, out T value)
    {
        if (_entries.TryGetValue(key, out var entry) && entry.ExpiresAt > DateTimeOffset.UtcNow && entry.Value is T typed)
        {
            value = typed;
            return true;
        }

        value = default!;
        return false;
    }

    public void Set<T>(string key, T value, TimeSpan lifetime)
    {
        _entries[key] = new CacheEntry(value!, DateTimeOffset.UtcNow.Add(lifetime));
    }

    private sealed record CacheEntry(object Value, DateTimeOffset ExpiresAt);
}
