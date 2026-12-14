namespace VirtualIntegrator.Lon.Ip852;

// Header fields for a CEA-852 (LonTalk-over-IP) packet. Following the public
// Claroty Team82 research on the format + the izot/lon-stack-ex reference.
//
// Concrete byte layout: CNIP payload wraps an inner LonTalk L2 PDU and starts
// with:
//
//   byte  0        packetType      (0x01 = IP-852 data, 0x03 = RNI, 0x04 = LPA)
//   byte  1        protocolCode    (sender-side session-id low byte)
//   byte  2        versionFlags    (version in high nibble; reserved low)
//   byte  3        extHeaderSize   (bytes of extended header following)
//   uint32 session  (LE)           sender session identifier
//   uint32 sequence (LE)           per-sender monotonic counter
//   uint32 timestampMs (LE)        sender tick count, ms
//   byte[] extendedHeader  (extHeaderSize bytes — may carry HMAC when auth is on)
//   byte[] innerLonTalkPdu         the CEA-709 PDU itself
//
// This record captures the common header fields; the extended header + HMAC
// handling land with authentication support in a follow-up.
public readonly record struct Ip852Header(
    Ip852PacketType PacketType,
    byte ProtocolCode,
    byte Version,
    byte ExtendedHeaderSize,
    uint Session,
    uint Sequence,
    uint TimestampMs);

public enum Ip852PacketType : byte
{
    Ip852 = 0x01,
    Rni = 0x03,
    Lpa = 0x04,
}
