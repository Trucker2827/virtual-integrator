using VirtualIntegrator.Core.Lon.Protocol;
using VirtualIntegrator.Lon.OpenLdv;
using Xunit;

namespace VirtualIntegrator.Core.Tests.Lon.OpenLdv;

public class MsgInBufferTests
{
    [Fact]
    public void Decodes_niINCOMING_subnet_node_source_and_apdu()
    {
        // niINCOMING + len=11 (everything after the length byte: 2 header + 4 addr + 1 code + 4 payload)
        // flags: service=UNACKD (10<<4=0x20), addrFmt=SUBNET/NODE (010) → 0x22
        // addr len = 4, src 2/5, dst 1/3
        // APDU: code=0x80 (NV update, selector=0), 4 payload bytes
        byte[] packet =
        {
            0x18, 0x0B,
            0x22, 0x04,
            0x02, 0x05, 0x01, 0x03,
            0x80, 0xDE, 0xAD, 0xBE, 0xEF,
        };

        var msg = MsgInBuffer.Decode(packet);

        Assert.Equal(InboundKind.Incoming, msg.Kind);
        Assert.Equal(ServiceType.Unacknowledged, msg.Service);
        Assert.False(msg.Authenticated);
        Assert.False(msg.Priority);
        Assert.Equal(2, msg.Source.Subnet);
        Assert.Equal(5, msg.Source.Node);
        Assert.Equal(0x80, msg.Code);
        Assert.Equal(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }, msg.Payload.ToArray());
    }

    [Fact]
    public void Decodes_niRESPONSE_as_Response_kind_and_preserves_service()
    {
        // niRESPONSE, REQUEST service, SUBNET/NODE, APDU: NmWink response (code OR'd with 0x20 response bit)
        // length = 7 (2 header + 4 addr + 1 code, no payload)
        byte[] packet =
        {
            0x16, 0x07,
            0x32, 0x04,
            0x01, 0x02, 0x03, 0x04,
            MessageCode.NmWink | MessageCode.ResponseBit,
        };

        var msg = MsgInBuffer.Decode(packet);

        Assert.Equal(InboundKind.Response, msg.Kind);
        Assert.Equal(ServiceType.Request, msg.Service);
        Assert.Equal(MessageCode.NmWink | MessageCode.ResponseBit, msg.Code);
        Assert.Empty(msg.Payload.ToArray());
    }

    [Fact]
    public void Rejects_unknown_niCmd()
    {
        byte[] packet = { 0xFF, 0x02, 0x00, 0x00 };
        Assert.Throws<ArgumentException>(() => MsgInBuffer.Decode(packet));
    }

    [Fact]
    public void Non_subnet_node_source_addressing_throws()
    {
        // addrFmt = BROADCAST (000) — not yet supported inbound
        byte[] packet = { 0x18, 0x04, 0x20, 0x02, 0x00, 0x00, 0x70 };
        Assert.Throws<NotImplementedException>(() => MsgInBuffer.Decode(packet));
    }

    [Fact]
    public void Truncated_packet_throws()
    {
        byte[] packet = { 0x18, 0x0C, 0x22 };
        Assert.Throws<ArgumentException>(() => MsgInBuffer.Decode(packet));
    }
}
