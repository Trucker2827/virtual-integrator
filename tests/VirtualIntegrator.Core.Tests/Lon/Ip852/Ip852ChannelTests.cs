using System.Net;
using System.Net.Sockets;
using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;
using VirtualIntegrator.Lon.Ip852;
using Xunit;

namespace VirtualIntegrator.Core.Tests.Lon.Ip852;

public class Ip852ChannelTests
{
    [Fact]
    public async Task WriteNvAsync_sends_CEA_852_header_plus_LonTalk_L2_PDU_over_UDP()
    {
        // Spin up a peer UDP socket on an OS-chosen port, send a write to it,
        // decode and assert the structure.
        using var peer = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var peerEndpoint = (IPEndPoint)peer.Client.LocalEndPoint!;

        var channel = new Ip852Channel(
            localEndpoint: new IPEndPoint(IPAddress.Loopback, 0),
            configServer: peerEndpoint,
            sourceSubnet: 1, sourceNode: 2);

        await channel.WriteNvAsync(new LonAddress(0, 10, 20), nvIndex: 5, new byte[] { 0xAA, 0xBB });

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var result = await peer.ReceiveAsync(cts.Token);
        var packet = result.Buffer;

        var header = Ip852FrameCodec.DecodeHeader(packet, out _, out var pduOffset);
        Assert.Equal(Ip852PacketType.Ip852, header.PacketType);
        Assert.Equal(channel.SessionId, header.Session);
        Assert.Equal(1u, header.Sequence);

        var decoded = LonTalkL2Pdu.Decode(packet.AsSpan(pduOffset));
        Assert.Equal(ServiceType.Acknowledged, decoded.Service);
        var src = Assert.IsType<LonSource.SubnetNode>(decoded.Source);
        Assert.Equal(1, src.Subnet);
        Assert.Equal(2, src.Node);
        Assert.Equal(new LonAddress(0, 10, 20), decoded.Destination);

        await channel.DisposeAsync();
    }

    [Fact]
    public async Task Sequence_counter_increments_per_send()
    {
        using var peer = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var peerEndpoint = (IPEndPoint)peer.Client.LocalEndPoint!;

        var channel = new Ip852Channel(
            new IPEndPoint(IPAddress.Loopback, 0), peerEndpoint);

        await channel.WriteNvAsync(new LonAddress(0, 1, 1), 1, new byte[] { 0x01 });
        await channel.WriteNvAsync(new LonAddress(0, 1, 2), 1, new byte[] { 0x02 });

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var a = Ip852FrameCodec.DecodeHeader((await peer.ReceiveAsync(cts.Token)).Buffer, out _, out _);
        var b = Ip852FrameCodec.DecodeHeader((await peer.ReceiveAsync(cts.Token)).Buffer, out _, out _);
        Assert.Equal(1u, a.Sequence);
        Assert.Equal(2u, b.Sequence);

        await channel.DisposeAsync();
    }
}
