using VirtualIntegrator.Core.Lon;
using Xunit;

namespace VirtualIntegrator.Core.Tests.OpcServer;

public class TagPathTests
{
    [Theory]
    [InlineData("0/0/0", 0, 0, 0)]
    [InlineData("1/2/5", 1, 2, 5)]
    [InlineData("255/127/16383", 255, 127, 16383)]
    public void TryParse_accepts_valid_subnet_node_nv_paths(string path, byte s, byte n, int i)
    {
        Assert.True(TagPath.TryParse(path, out var t));
        Assert.Equal(new TagPath(s, n, i), t);
        Assert.Equal(path, t.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("1/2")]
    [InlineData("1/2/3/4")]
    [InlineData("a/2/3")]
    [InlineData("1/2/-1")]
    [InlineData("1/2/16384")]
    [InlineData("256/0/0")]
    public void TryParse_rejects_malformed_paths(string path)
    {
        Assert.False(TagPath.TryParse(path, out _));
    }

    [Fact]
    public void ToAddress_uses_domain_zero()
    {
        _ = TagPath.TryParse("3/7/42", out var t);
        Assert.Equal(new LonAddress(0, 3, 7), t.ToAddress());
    }
}
