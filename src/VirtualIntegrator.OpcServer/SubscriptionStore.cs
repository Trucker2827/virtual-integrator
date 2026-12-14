using System.Collections.Concurrent;

namespace VirtualIntegrator.OpcServer;

// In-memory registry of active OPC XML-DA subscriptions keyed by server-side
// handle. Each subscription remembers the item list + the last-observed value
// per item so PolledRefresh can return only items whose value changed since
// the previous call (naive byte-level comparison, no deadband).
//
// v1 is poll-driven: no background timer samples values at the requested rate;
// instead, the RequestedSamplingRate is stored and returned to the client, and
// the actual read happens on PolledRefresh. A real subscription state machine
// (periodic sampling, server-pushed buffered changes) is a follow-up.
public sealed class SubscriptionStore
{
    private readonly ConcurrentDictionary<string, Subscription> _subs = new(StringComparer.Ordinal);

    public Subscription Create(IReadOnlyList<SubscriptionItem> items, int requestedSamplingRateMs)
    {
        var handle = Guid.NewGuid().ToString("N");
        var sub = new Subscription(handle, items, requestedSamplingRateMs);
        _subs[handle] = sub;
        return sub;
    }

    public bool TryGet(string handle, out Subscription? sub)
    {
        if (handle is null) { sub = null; return false; }
        var ok = _subs.TryGetValue(handle, out var s);
        sub = s;
        return ok;
    }

    public bool Remove(string handle) => _subs.TryRemove(handle, out _);

    public int Count => _subs.Count;
}

public sealed record SubscriptionItem(string ItemPath, string? ClientItemHandle);

public sealed class Subscription
{
    public string Handle { get; }
    public int RequestedSamplingRateMs { get; }
    public IReadOnlyList<SubscriptionItem> Items { get; }
    public ConcurrentDictionary<string, byte[]> LastValues { get; } = new(StringComparer.Ordinal);

    public Subscription(string handle, IReadOnlyList<SubscriptionItem> items, int requestedSamplingRateMs)
    {
        Handle = handle;
        Items = items;
        RequestedSamplingRateMs = requestedSamplingRateMs;
    }

    public bool TryUpdateValue(string itemPath, byte[] newValue)
    {
        if (LastValues.TryGetValue(itemPath, out var prev) && prev.AsSpan().SequenceEqual(newValue))
        {
            return false;
        }
        LastValues[itemPath] = newValue;
        return true;
    }
}
