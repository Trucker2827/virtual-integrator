using VirtualIntegrator.Core.Lon.Protocol;

namespace VirtualIntegrator.Lon.OpenLdv;

// Encodes a LonTalk application message as the byte sequence expected by the
// Echelon Network Interface Unit (NIU) via OpenLDV. Layout follows the OpenLDV
// Programmer's Guide §4 and the public `izot/lon-stack-ex` header `ni_msg.h`:
//
//   byte 0  : niCmd  — 0x12 (niCOMM: app message out, non-priority queue)
//   byte 1  : length — length of everything that follows (max 254)
//   byte 2  : ExplicitMsgHdr byte 0
//               bit 7 : priority           (0 = non-priority)
//               bit 6 : alt-path           (0)
//               bits 5-4 : service type    (00=ACKD, 01=REPEATED, 10=UNACKD, 11=REQUEST)
//               bit 3 : authenticated      (0 unless app requests auth)
//               bits 2-0 : addrFmt         (000=BROADCAST, 001=GROUP, 010=SUBNET/NODE, 011=NEURON_ID, 100=MULTICAST)
//   byte 3  : ExplicitMsgHdr byte 1 — length of the following addressing bytes (not counting APDU)
//   bytes 4-N : addressing payload
//   byte N+1 : APDU code (application-layer message code)
//   bytes … : APDU data
//
// SUBNET/NODE addressing (addrFmt=2) uses these 5 address bytes:
//   [0] destination subnet
//   [1] destination node OR'd with 0x80 (the 0x80 flag marks "subnet/node" selector)
//   [2] retry count (low nibble) | repeat timer code (high nibble)
//   [3] transmit timer code
//   [4] receive timer code (only used for REQUEST; 0 for other service types)
//
// Reference bytes here are a best-effort reading of the public docs and will
// be verified against a real device when the first wire test lands. Each
// potentially-ambiguous field is called out below.
public static class MsgOutBuffer
{
    public const byte NiCommCode = 0x12;

    // Default transaction-layer timer indices (per OpenLDV §4; values are
    // indices into the standard timer tables, NOT raw milliseconds).
    private const byte DefaultRetryCount = 3;
    private const byte DefaultRepeatTimerIndex = 8;    // ~96 ms
    private const byte DefaultTransmitTimerIndex = 12; // ~1536 ms
    private const byte DefaultReceiveTimerIndex = 12;  // request-only

    public static byte[] Encode(LonMessage message)
    {
        var (addrFmt, addrBytes, writeAddr) = message.Destination switch
        {
            LonDestination.SubnetNode sn => ((byte)0x02, 5, (Action<byte[], int>)((buf, p) => WriteSubnetNodeAddressing(buf, p, sn, message.Service))),
            LonDestination.Broadcast bc => ((byte)0x00, 3, (Action<byte[], int>)((buf, p) => WriteBroadcastAddressing(buf, p, bc))),
            LonDestination.Group g => ((byte)0x01, 3, (Action<byte[], int>)((buf, p) => WriteGroupAddressing(buf, p, g))),
            LonDestination.NeuronId nid => ((byte)0x03, 11, (Action<byte[], int>)((buf, p) => WriteNeuronIdAddressing(buf, p, nid, message.Service))),
            LonDestination.Multicast mc => ((byte)0x04, 5, (Action<byte[], int>)((buf, p) => WriteMulticastAddressing(buf, p, mc, message.Service))),
            _ => throw new NotImplementedException(
                $"Address format {message.Destination.GetType().Name} not yet encoded."),
        };

        var apduLen = 1 + message.Payload.Length;
        const int hdrBytes = 2; // ExplicitMsgHdr (flags + addr-length)
        var payloadLen = hdrBytes + addrBytes + apduLen;

        if (payloadLen > 254)
        {
            throw new ArgumentException($"message too large for NIU packet: {payloadLen} bytes.", nameof(message));
        }

        var buffer = new byte[2 + payloadLen];
        int p = 0;
        buffer[p++] = NiCommCode;
        buffer[p++] = (byte)payloadLen;

        // ExplicitMsgHdr byte 0: flags + service + addrFmt
        byte flags = 0;
        if (message.Priority) flags |= 0x80;
        flags |= (byte)(((byte)message.Service & 0x03) << 4);
        if (message.Authenticated) flags |= 0x08;
        flags |= addrFmt;
        buffer[p++] = flags;

        buffer[p++] = (byte)addrBytes;
        writeAddr(buffer, p);
        p += addrBytes;

        buffer[p++] = message.Code;
        if (!message.Payload.IsEmpty)
        {
            message.Payload.Span.CopyTo(buffer.AsSpan(p));
        }
        return buffer;
    }

    private static void WriteSubnetNodeAddressing(byte[] buf, int p, LonDestination.SubnetNode sn, ServiceType service)
    {
        buf[p + 0] = sn.Subnet;
        buf[p + 1] = (byte)(sn.Node | 0x80);
        buf[p + 2] = (byte)((DefaultRepeatTimerIndex << 4) | (DefaultRetryCount & 0x0F));
        buf[p + 3] = DefaultTransmitTimerIndex;
        buf[p + 4] = service == ServiceType.Request ? DefaultReceiveTimerIndex : (byte)0;
    }

    private static void WriteBroadcastAddressing(byte[] buf, int p, LonDestination.Broadcast bc)
    {
        // Broadcast: 3 bytes [subnet][retry|repeat][tx_timer].
        // Subnet = 0 → domain-wide broadcast; subnet != 0 → that subnet only.
        buf[p + 0] = bc.Subnet;
        buf[p + 1] = (byte)((DefaultRepeatTimerIndex << 4) | (DefaultRetryCount & 0x0F));
        buf[p + 2] = DefaultTransmitTimerIndex;
    }

    private static void WriteGroupAddressing(byte[] buf, int p, LonDestination.Group g)
    {
        // Group: 3 bytes [group_id][retry|repeat][tx_timer].
        buf[p + 0] = g.GroupId;
        buf[p + 1] = (byte)((DefaultRepeatTimerIndex << 4) | (DefaultRetryCount & 0x0F));
        buf[p + 2] = DefaultTransmitTimerIndex;
    }

    private static void WriteNeuronIdAddressing(byte[] buf, int p, LonDestination.NeuronId nid, ServiceType service)
    {
        // NeuronId: 11 bytes [subnet][0x01 marker][6-byte neuron_id][retry|repeat][tx_timer][rx_timer].
        buf[p + 0] = nid.Subnet;
        buf[p + 1] = 0x01;
        nid.Id.CopyTo(buf, p + 2);
        buf[p + 8] = (byte)((DefaultRepeatTimerIndex << 4) | (DefaultRetryCount & 0x0F));
        buf[p + 9] = DefaultTransmitTimerIndex;
        buf[p + 10] = service == ServiceType.Request ? DefaultReceiveTimerIndex : (byte)0;
    }

    private static void WriteMulticastAddressing(byte[] buf, int p, LonDestination.Multicast mc, ServiceType service)
    {
        // Multicast (acknowledged group): 5 bytes [group_id][member_id][retry|repeat][tx_timer][rx_timer].
        buf[p + 0] = mc.GroupId;
        buf[p + 1] = mc.MemberId;
        buf[p + 2] = (byte)((DefaultRepeatTimerIndex << 4) | (DefaultRetryCount & 0x0F));
        buf[p + 3] = DefaultTransmitTimerIndex;
        buf[p + 4] = service == ServiceType.Request ? DefaultReceiveTimerIndex : (byte)0;
    }
}
