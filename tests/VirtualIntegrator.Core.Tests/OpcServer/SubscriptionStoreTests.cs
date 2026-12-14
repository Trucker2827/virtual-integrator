using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.OpcServer;
using Xunit;

namespace VirtualIntegrator.Core.Tests.OpcServer;

public class SubscriptionStoreTests
{
    [Fact]
    public void Create_assigns_unique_handles_and_remembers_items()
    {
        var store = new SubscriptionStore(new NullNvSource());
        var items = new[] { new SubscriptionItem("1/2/3", "h1"), new SubscriptionItem("1/2/5", "h2") };

        var a = store.Create(items, 1000);
        var b = store.Create(items, 1000);

        Assert.NotEqual(a.Handle, b.Handle);
        Assert.Equal(2, store.Count);
        Assert.Equal(1000, a.RequestedSamplingRateMs);
        Assert.Equal(items, a.Items);

        store.Remove(a.Handle);
        store.Remove(b.Handle);
    }

    [Fact]
    public void Create_clamps_sampling_rate_to_100_ms_minimum()
    {
        var store = new SubscriptionStore(new NullNvSource());
        var sub = store.Create(new[] { new SubscriptionItem("1/2/3", null) }, requestedSamplingRateMs: 10);
        Assert.Equal(100, sub.RequestedSamplingRateMs);
        store.Remove(sub.Handle);
    }

    [Fact]
    public async Task Sampler_enqueues_changes_when_underlying_value_mutates()
    {
        var fake = new MutableNvSource();
        fake.Set("1/2/3", new byte[] { 0x01 });
        var store = new SubscriptionStore(fake);

        var sub = store.Create(new[] { new SubscriptionItem("1/2/3", null) }, requestedSamplingRateMs: 100);

        await Task.Delay(300);
        var first = sub.DrainChanges();
        Assert.NotEmpty(first);

        fake.Set("1/2/3", new byte[] { 0x02 });
        await Task.Delay(300);
        var second = sub.DrainChanges();
        Assert.Contains(second, c => c.Value.Length == 1 && c.Value[0] == 0x02);

        store.Remove(sub.Handle);
    }

    [Fact]
    public void Remove_stops_the_sampler_cleanly_and_is_idempotent()
    {
        var store = new SubscriptionStore(new NullNvSource());
        var sub = store.Create(new[] { new SubscriptionItem("1/2/3", null) }, 100);
        Assert.True(store.Remove(sub.Handle));
        Assert.False(store.Remove(sub.Handle));
        Assert.False(store.TryGet(sub.Handle, out _));
    }

    private sealed class MutableNvSource : INvSource
    {
        private readonly Dictionary<string, byte[]> _values = new(StringComparer.Ordinal);
        public void Set(string path, byte[] bytes) { lock (_values) _values[path] = bytes; }
        public ValueTask<NvReadResult> ReadAsync(string itemPath, CancellationToken ct = default)
        {
            byte[] v;
            lock (_values) v = _values.TryGetValue(itemPath, out var b) ? b : Array.Empty<byte>();
            var q = v.Length > 0 ? NvQuality.Good : NvQuality.Bad;
            return ValueTask.FromResult(new NvReadResult(v, q, DateTime.UtcNow, null));
        }
        public ValueTask<bool> WriteAsync(string itemPath, ReadOnlyMemory<byte> value, CancellationToken ct = default) =>
            ValueTask.FromResult(true);
    }
}
