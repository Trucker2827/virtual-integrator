using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;
using VirtualIntegrator.Lon.OpenLdv;
using Xunit;

namespace VirtualIntegrator.Core.Tests.Lon.OpenLdv;

public class OpenLdvChannelTests
{
    [Fact]
    public void Matcher_accepts_response_from_expected_source()
    {
        var msg = new LonInboundMessage(
            InboundKind.Response,
            ServiceType.Request,
            Authenticated: false,
            Priority: false,
            Source: new LonAddress(0, 2, 3),
            Code: MessageCode.NmNvFetch,
            Payload: new byte[] { 0x42 });

        Assert.True(OpenLdvChannel.IsMatchingResponse(msg, new LonAddress(0, 2, 3)));
    }

    [Fact]
    public void Matcher_rejects_response_from_different_source()
    {
        var msg = new LonInboundMessage(
            InboundKind.Response,
            ServiceType.Request,
            false, false,
            new LonAddress(0, 2, 3),
            MessageCode.NmNvFetch,
            Array.Empty<byte>());

        Assert.False(OpenLdvChannel.IsMatchingResponse(msg, new LonAddress(0, 2, 4)));
    }

    [Fact]
    public void Matcher_rejects_non_response_kinds()
    {
        var incoming = new LonInboundMessage(
            InboundKind.Incoming,
            ServiceType.Unacknowledged,
            false, false,
            new LonAddress(0, 2, 3),
            0x80,
            Array.Empty<byte>());
        var completion = incoming with { Kind = InboundKind.Completion };

        Assert.False(OpenLdvChannel.IsMatchingResponse(incoming, new LonAddress(0, 2, 3)));
        Assert.False(OpenLdvChannel.IsMatchingResponse(completion, new LonAddress(0, 2, 3)));
    }
}
