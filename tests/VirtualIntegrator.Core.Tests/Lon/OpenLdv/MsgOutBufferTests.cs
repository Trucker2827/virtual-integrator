using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;
using VirtualIntegrator.Lon.OpenLdv;
using Xunit;

namespace VirtualIntegrator.Core.Tests.Lon.OpenLdv;

public class MsgOutBufferTests
{
    [Fact]
    public void Wink_to_subnet_node_encodes_niCOMM_plus_repeated_service_plus_NM_wink()
    {
        var msg = LonMessage.Wink(new LonAddress(1, 2, 3));

        var buf = MsgOutBuffer.Encode(msg);

        Assert.Equal(MsgOutBuffer.NiCommCode, buf[0]);
        Assert.Equal((byte)(buf.Length - 2), buf[1]);
        // ExplicitMsgHdr byte 0: service=REPEATED (01 << 4) | addrFmt=SUBNET_NODE (010)
        //   = 0b0001_0010 = 0x12
        Assert.Equal(0x12, buf[2]);
        // ExplicitMsgHdr byte 1: 5 addressing bytes follow
        Assert.Equal(0x05, buf[3]);
        // Subnet 2
        Assert.Equal(0x02, buf[4]);
        // Node 3 | 0x80 selector flag
        Assert.Equal(0x83, buf[5]);
        // APDU: NM wink
        Assert.Equal(MessageCode.NmWink, buf[^1]);
    }

    [Fact]
    public void NvUpdate_encodes_ACKD_service_and_full_payload()
    {
        var value = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };
        var msg = LonMessage.NvUpdate(new LonAddress(2, 3, 4), 0x0007, value);

        var buf = MsgOutBuffer.Encode(msg);

        // Service = ACKD (00), bits 5-4 = 00; addrFmt = SUBNET_NODE (010), bits 2-0 = 010
        //   flags = 0b0000_0010 = 0x02
        Assert.Equal(0x02, buf[2]);
        // Last 6 bytes are APDU: [code][selector_low][4 value bytes]
        Assert.Equal(msg.Code, buf[^6]);
        Assert.Equal(new byte[] { 0x07, 0xDE, 0xAD, 0xBE, 0xEF }, buf[^5..].ToArray());
    }

    [Fact]
    public void NvFetch_encodes_REQUEST_service_and_non_zero_receive_timer()
    {
        var msg = LonMessage.NvFetch(new LonAddress(1, 1, 1), 0x0010);

        var buf = MsgOutBuffer.Encode(msg);

        // Service = REQUEST (11 << 4 = 0x30), addrFmt = SUBNET_NODE (010)
        //   flags = 0b0011_0010 = 0x32
        Assert.Equal(0x32, buf[2]);
        // Receive timer byte must be non-zero for REQUEST
        Assert.NotEqual(0, buf[8]);
    }

    [Fact]
    public void Broadcast_QueryId_encodes_addrFmt_0_with_3_addr_bytes()
    {
        var msg = new LonMessage(
            new LonDestination.Broadcast(0, 0),
            ServiceType.Request,
            MessageCode.NmQueryId,
            ReadOnlyMemory<byte>.Empty);

        var buf = MsgOutBuffer.Encode(msg);

        // Service=REQUEST(11)<<4 = 0x30 | addrFmt=BROADCAST(000) = 0x30
        Assert.Equal(0x30, buf[2]);
        Assert.Equal(0x03, buf[3]);
        Assert.Equal(MessageCode.NmQueryId, buf[^1]);
    }

    [Fact]
    public void Group_destinations_still_throw()
    {
        var msg = new LonMessage(
            new LonDestination.Group(0, 1),
            ServiceType.Unacknowledged,
            MessageCode.NmWink,
            ReadOnlyMemory<byte>.Empty);

        Assert.Throws<NotImplementedException>(() => MsgOutBuffer.Encode(msg));
    }
}
