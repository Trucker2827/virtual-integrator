using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;

namespace VirtualIntegrator.Lon.Ip852;

// Encodes / decodes the CEA-709.1 (LonTalk) layer-2 PDU wrapped by a CEA-852
// data packet. This is the on-the-wire format a real LonTalk device parses,
// distinct from the OpenLDV host-to-NIU `msg_out` envelope we use on Windows.
//
// The bit layout here follows the "LonTalk Protocol Specification v3.0"
// (free, public mirror at scadahacker.com) §7.5. It's a best-effort first
// pass — bit positions are matched to the spec text but bit-for-bit
// interoperability with a real device will only be verified once a live
// CEA-852 peer (e.g. an i.LON SmartServer) is on the bench. Address formats
// supported: SubnetNode (fmt=2a) and Broadcast (fmt=0). Group / NeuronId /
// Multicast still return NotImplementedException in the encoder.
//
// Layout:
//
//   NPCI header byte 0:
//     bit 7    priority
//     bit 6    alt-path
//     bits 5-4 delta backlog
//     bit 3    domain index (0 or 1)
//     bit 2    version
//     bits 1-0 pdu-format (0=TPDU / 1=SPDU / 2=AuthPDU / 3=APDU)
//
//   NPCI header byte 1:
//     bits 7-6 npdu address format (0=BCAST, 1=GROUP, 2=SUBNET/NODE, 3=NEURON_ID)
//     bits 5-4 service type       (0=ACKD, 1=REPEATED, 2=UNACKD, 3=REQUEST)
//     bit 3    authenticated
//     bits 2-0 length code / reserved (0 for v1)
//
//   Then addressing bytes (variable per format) + APDU: 1 byte code + 0..N data.
public static class LonTalkL2Pdu
{
    public const byte PduFormatApdu = 0x03;

    public static byte[] Encode(LonMessage message, byte sourceSubnet, byte sourceNode)
    {
        return message.Destination switch
        {
            LonDestination.SubnetNode sn => EncodeSubnetNode(message, sn, sourceSubnet, sourceNode),
            LonDestination.Broadcast bc => EncodeBroadcast(message, bc, sourceSubnet, sourceNode),
            _ => throw new NotImplementedException(
                $"L2 PDU encoding for {message.Destination.GetType().Name} is pending."),
        };
    }

    private static byte[] EncodeSubnetNode(LonMessage message, LonDestination.SubnetNode dst, byte srcSubnet, byte srcNode)
    {
        // SubnetNode addressing uses 4 bytes [src_subnet][src_node OR 0x80][dst_subnet][dst_node]
        // after the 2-byte NPCI header, then APDU code + payload.
        const int addrLen = 4;
        var apduLen = 1 + message.Payload.Length;
        var buf = new byte[2 + addrLen + apduLen];

        buf[0] = BuildNpciByte0(message);
        buf[1] = BuildNpciByte1(addrFmt: 0x02, message.Service, message.Authenticated);
        buf[2] = srcSubnet;
        buf[3] = (byte)(srcNode | 0x80);
        buf[4] = dst.Subnet;
        buf[5] = dst.Node;
        buf[6] = message.Code;
        if (!message.Payload.IsEmpty)
        {
            message.Payload.Span.CopyTo(buf.AsSpan(7));
        }
        return buf;
    }

    private static byte[] EncodeBroadcast(LonMessage message, LonDestination.Broadcast dst, byte srcSubnet, byte srcNode)
    {
        // Broadcast addressing uses 3 bytes [src_subnet][src_node OR 0x80][dst_subnet]
        // after the NPCI header. Subnet=0 means domain-wide.
        const int addrLen = 3;
        var apduLen = 1 + message.Payload.Length;
        var buf = new byte[2 + addrLen + apduLen];

        buf[0] = BuildNpciByte0(message);
        buf[1] = BuildNpciByte1(addrFmt: 0x00, message.Service, message.Authenticated);
        buf[2] = srcSubnet;
        buf[3] = (byte)(srcNode | 0x80);
        buf[4] = dst.Subnet;
        buf[5] = message.Code;
        if (!message.Payload.IsEmpty)
        {
            message.Payload.Span.CopyTo(buf.AsSpan(6));
        }
        return buf;
    }

    private static byte BuildNpciByte0(LonMessage message)
    {
        byte b = 0;
        if (message.Priority) b |= 0x80;
        b |= PduFormatApdu;
        return b;
    }

    private static byte BuildNpciByte1(byte addrFmt, ServiceType service, bool authenticated)
    {
        byte b = 0;
        b |= (byte)((addrFmt & 0x03) << 6);
        b |= (byte)(((byte)service & 0x03) << 4);
        if (authenticated) b |= 0x08;
        return b;
    }

    public static LonTalkL2Decoded Decode(ReadOnlySpan<byte> pdu)
    {
        if (pdu.Length < 2) throw new ArgumentException("PDU too short for NPCI header.", nameof(pdu));
        var hdr0 = pdu[0];
        var hdr1 = pdu[1];

        var priority = (hdr0 & 0x80) != 0;
        var addrFmt = (hdr1 >> 6) & 0x03;
        var service = (ServiceType)((hdr1 >> 4) & 0x03);
        var authenticated = (hdr1 & 0x08) != 0;

        return addrFmt switch
        {
            0x02 => DecodeSubnetNode(pdu, priority, service, authenticated),
            0x00 => DecodeBroadcast(pdu, priority, service, authenticated),
            _ => throw new NotImplementedException($"L2 PDU decode for addrFmt {addrFmt} is pending."),
        };
    }

    private static LonTalkL2Decoded DecodeSubnetNode(ReadOnlySpan<byte> pdu, bool priority, ServiceType service, bool authenticated)
    {
        if (pdu.Length < 7) throw new ArgumentException("SubnetNode L2 PDU requires ≥ 7 bytes.", nameof(pdu));
        var srcSubnet = pdu[2];
        var srcNode = (byte)(pdu[3] & 0x7F);
        var dstSubnet = pdu[4];
        var dstNode = pdu[5];
        var code = pdu[6];
        var payload = pdu[7..].ToArray();
        return new LonTalkL2Decoded(priority, service, authenticated,
            new LonSource.SubnetNode(srcSubnet, srcNode),
            new LonAddress(0, dstSubnet, dstNode),
            code, payload);
    }

    private static LonTalkL2Decoded DecodeBroadcast(ReadOnlySpan<byte> pdu, bool priority, ServiceType service, bool authenticated)
    {
        if (pdu.Length < 6) throw new ArgumentException("Broadcast L2 PDU requires ≥ 6 bytes.", nameof(pdu));
        var srcSubnet = pdu[2];
        var srcNode = (byte)(pdu[3] & 0x7F);
        var dstSubnet = pdu[4];
        var code = pdu[5];
        var payload = pdu[6..].ToArray();
        return new LonTalkL2Decoded(priority, service, authenticated,
            new LonSource.SubnetNode(srcSubnet, srcNode),
            new LonAddress(0, dstSubnet, 0),
            code, payload);
    }
}

public sealed record LonTalkL2Decoded(
    bool Priority,
    ServiceType Service,
    bool Authenticated,
    LonSource Source,
    LonAddress Destination,
    byte Code,
    ReadOnlyMemory<byte> Payload);
