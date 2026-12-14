using VirtualIntegrator.OpcServer;
using Xunit;

namespace VirtualIntegrator.Core.Tests.OpcServer;

public class SubscriptionStoreTests
{
    [Fact]
    public void Create_assigns_unique_handles_and_remembers_items()
    {
        var store = new SubscriptionStore();
        var items = new[] { new SubscriptionItem("1/2/3", "h1"), new SubscriptionItem("1/2/5", "h2") };

        var a = store.Create(items, 1000);
        var b = store.Create(items, 1000);

        Assert.NotEqual(a.Handle, b.Handle);
        Assert.Equal(2, store.Count);
        Assert.Equal(1000, a.RequestedSamplingRateMs);
        Assert.Equal(items, a.Items);
    }

    [Fact]
    public void TryUpdateValue_reports_change_only_when_bytes_differ()
    {
        var store = new SubscriptionStore();
        var sub = store.Create(new[] { new SubscriptionItem("1/2/3", null) }, 500);

        Assert.True(sub.TryUpdateValue("1/2/3", new byte[] { 0xAA, 0xBB }));
        Assert.False(sub.TryUpdateValue("1/2/3", new byte[] { 0xAA, 0xBB }));
        Assert.True(sub.TryUpdateValue("1/2/3", new byte[] { 0xAA, 0xCC }));
    }

    [Fact]
    public void Remove_drops_the_subscription()
    {
        var store = new SubscriptionStore();
        var sub = store.Create(Array.Empty<SubscriptionItem>(), 0);

        Assert.True(store.Remove(sub.Handle));
        Assert.False(store.Remove(sub.Handle));
        Assert.False(store.TryGet(sub.Handle, out _));
    }
}
