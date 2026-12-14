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
    public async Task ScanAsync_yields_a_responder_that_sends_a_QueryId_reply_to_our_port()
    {
        // Peer listens for the broadcast; when it arrives, peer replies to the
        // sender with a synthetic QueryId response packet. The channel's
        // ScanAsync should yield the peer's (subnet, node) once.
        using var peer = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var peerEp = (IPEndPoint)peer.Client.LocalEndPoint!;

        var channel = new Ip852Channel(
            localEndpoint: new IPEndPoint(IPAddress.Loopback, 0),
            configServer: peerEp,
            sourceSubnet: 1, sourceNode: 2);

        var response = new LonMessage(
            new LonDestination.SubnetNode(0, 1, 2),
            ServiceType.Request,
            (byte)(MessageCode.NmQueryId | MessageCode.ResponseBit),
            ReadOnlyMemory<byte>.Empty);
        var innerPdu = LonTalkL2Pdu.Encode(response, sourceSubnet: 5, sourceNode: 7);
        var header = new Ip852Header(Ip852PacketType.Ip852, 0, 2, 0, 0xABCDEF01, 1, 0);
        var frame = new byte[Ip852FrameCodec.FixedHeaderSize + innerPdu.Length];
        Ip852FrameCodec.Encode(frame, header, ReadOnlySpan<byte>.Empty, innerPdu);

        var replyTask = Task.Run(async () =>
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var inbound = await peer.ReceiveAsync(cts.Token);
            await peer.SendAsync(frame, inbound.RemoteEndPoint);
        });

        var sources = new List<LonSource>();
        await foreach (var src in channel.ScanAsync())
        {
            sources.Add(src);
        }
        await replyTask;

        Assert.Single(sources);
        var sn = Assert.IsType<LonSource.SubnetNode>(sources[0]);
        Assert.Equal(5, sn.Subnet);
        Assert.Equal(7, sn.Node);

        await channel.DisposeAsync();
    }

    [Fact]
    public async Task RegisterAsync_sends_type_0x63_and_marks_Registered_on_any_CS_reply()
    {
        using var cs = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var csEp = (IPEndPoint)cs.Client.LocalEndPoint!;

        var channel = new Ip852Channel(
            new IPEndPoint(IPAddress.Loopback, 0), csEp,
            sourceSubnet: 7, sourceNode: 11);

        Assert.Equal(CsRegistrationState.NotRegistered, channel.RegistrationState);

        var ackTask = Task.Run(async () =>
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var r = await cs.ReceiveAsync(cts.Token);
            Assert.Equal(Ip852Channel.CsPacketTypeDeviceRegistration, r.Buffer[0]);
            Assert.Equal(7, r.Buffer[2]);
            Assert.Equal(11, r.Buffer[3]);
            await cs.SendAsync(new byte[] { 0x63, 0x02, 0x00 }, r.RemoteEndPoint);
        });

        var ok = await channel.RegisterAsync(TimeSpan.FromSeconds(2));
        await ackTask;

        Assert.True(ok);
        Assert.Equal(CsRegistrationState.Registered, channel.RegistrationState);

        await channel.DisposeAsync();
    }

    [Fact]
    public async Task RegisterAsync_times_out_to_Failed_when_CS_is_silent()
    {
        // Send to a port nobody listens on — reliably times out.
        var deadEp = new IPEndPoint(IPAddress.Loopback, 1);

        var channel = new Ip852Channel(
            new IPEndPoint(IPAddress.Loopback, 0), deadEp);

        var ok = await channel.RegisterAsync(TimeSpan.FromMilliseconds(250));

        Assert.False(ok);
        Assert.Equal(CsRegistrationState.Failed, channel.RegistrationState);
        Assert.NotNull(channel.RegistrationError);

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
