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
    public void Group_encodes_addrFmt_1_with_group_id_and_3_addr_bytes()
    {
        var msg = new LonMessage(
            new LonDestination.Group(0, 42),
            ServiceType.Unacknowledged,
            MessageCode.NmWink,
            ReadOnlyMemory<byte>.Empty);

        var buf = MsgOutBuffer.Encode(msg);

        // service=UNACKD (10<<4=0x20), addrFmt=GROUP (001) → 0x21
        Assert.Equal(0x21, buf[2]);
        Assert.Equal(0x03, buf[3]);
        Assert.Equal(42, buf[4]);
        Assert.Equal(MessageCode.NmWink, buf[^1]);
    }

    [Fact]
    public void Multicast_encodes_addrFmt_4_with_group_and_member()
    {
        var msg = new LonMessage(
            new LonDestination.Multicast(0, 7, 3),
            ServiceType.Acknowledged,
            MessageCode.NmWink,
            ReadOnlyMemory<byte>.Empty);

        var buf = MsgOutBuffer.Encode(msg);

        // Service=ACKD(00)<<4 = 0x00 | addrFmt=MULTICAST(100) = 0x04
        Assert.Equal(0x04, buf[2]);
        Assert.Equal(0x05, buf[3]);
        Assert.Equal(7, buf[4]);   // group
        Assert.Equal(3, buf[5]);   // member
        Assert.Equal(0, buf[8]);   // rx timer zero for non-REQUEST
        Assert.Equal(MessageCode.NmWink, buf[^1]);
    }

    [Fact]
    public void NeuronId_encodes_addrFmt_3_with_marker_and_11_addr_bytes()
    {
        var nid = LonDestination.NeuronId.FromId(0, 0, new byte[] { 0x11, 0x22, 0x33, 0x44, 0x55, 0x66 });
        var msg = new LonMessage(
            nid,
            ServiceType.Request,
            MessageCode.NmQueryId,
            ReadOnlyMemory<byte>.Empty);

        var buf = MsgOutBuffer.Encode(msg);

        // service=REQUEST (11<<4=0x30), addrFmt=NEURON_ID (011) → 0x33
        Assert.Equal(0x33, buf[2]);
        Assert.Equal(0x0B, buf[3]);
        Assert.Equal(0x00, buf[4]); // subnet
        Assert.Equal(0x01, buf[5]); // neuron-id marker
        Assert.Equal(new byte[] { 0x11, 0x22, 0x33, 0x44, 0x55, 0x66 }, buf[6..12]);
        // Receive-timer byte must be non-zero for REQUEST service
        Assert.NotEqual(0, buf[14]);
        Assert.Equal(MessageCode.NmQueryId, buf[^1]);
    }
}
