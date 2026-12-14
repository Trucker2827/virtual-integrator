using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;
using VirtualIntegrator.Lon.Ip852;
using Xunit;

namespace VirtualIntegrator.Core.Tests.Lon.Ip852;

public class LonTalkL2PduTests
{
    [Fact]
    public void SubnetNode_round_trip_preserves_endpoints_service_and_apdu()
    {
        var msg = LonMessage.NvUpdate(new LonAddress(0, 10, 20), 5, new byte[] { 0xDE, 0xAD });

        var bytes = LonTalkL2Pdu.Encode(msg, sourceSubnet: 1, sourceNode: 2);
        var decoded = LonTalkL2Pdu.Decode(bytes);

        Assert.Equal(ServiceType.Acknowledged, decoded.Service);
        var src = Assert.IsType<LonSource.SubnetNode>(decoded.Source);
        Assert.Equal(1, src.Subnet);
        Assert.Equal(2, src.Node);
        Assert.Equal(new LonAddress(0, 10, 20), decoded.Destination);
        Assert.Equal(msg.Code, decoded.Code);
    }

    [Fact]
    public void Broadcast_QueryId_encodes_addrFmt_0_in_NPCI()
    {
        var msg = new LonMessage(
            new LonDestination.Broadcast(0, 0),
            ServiceType.Request,
            MessageCode.NmQueryId,
            ReadOnlyMemory<byte>.Empty);

        var bytes = LonTalkL2Pdu.Encode(msg, sourceSubnet: 1, sourceNode: 2);

        // NPCI byte 1: bits 7-6 addrFmt (00 = broadcast), bits 5-4 service (11 = REQUEST)
        //   = 0b0011_0000 = 0x30
        Assert.Equal(0x30, bytes[1]);
        Assert.Equal(MessageCode.NmQueryId, bytes[5]);
    }

    [Fact]
    public void SubnetNode_source_sets_0x80_selector_flag_in_wire_bytes()
    {
        var msg = LonMessage.Wink(new LonAddress(0, 10, 20));

        var bytes = LonTalkL2Pdu.Encode(msg, sourceSubnet: 1, sourceNode: 2);

        Assert.Equal(0x82, bytes[3]); // source node 2 with 0x80 flag
    }

    [Fact]
    public void Priority_flag_round_trips_through_NPCI_byte_0()
    {
        var msg = new LonMessage(
            new LonDestination.SubnetNode(0, 1, 1),
            ServiceType.Unacknowledged,
            0x70,
            ReadOnlyMemory<byte>.Empty,
            Priority: true);

        var bytes = LonTalkL2Pdu.Encode(msg, 1, 1);
        var decoded = LonTalkL2Pdu.Decode(bytes);

        Assert.Equal(0x80, bytes[0] & 0x80);
        Assert.True(decoded.Priority);
    }

    [Fact]
    public void Unsupported_address_format_throws_on_encode_and_decode()
    {
        var msg = new LonMessage(new LonDestination.Group(0, 1), ServiceType.Unacknowledged, 0x70, ReadOnlyMemory<byte>.Empty);
        Assert.Throws<NotImplementedException>(() => LonTalkL2Pdu.Encode(msg, 0, 0));

        // NPCI byte 1 with addrFmt=01 (GROUP) — decoder not wired yet.
        var pdu = new byte[] { 0x03, 0b0100_0000, 0, 0, 0, 0x70 };
        Assert.Throws<NotImplementedException>(() => LonTalkL2Pdu.Decode(pdu));
    }
}
