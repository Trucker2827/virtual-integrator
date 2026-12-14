using VirtualIntegrator.Lon.Ip852;
using Xunit;

namespace VirtualIntegrator.Core.Tests.Lon.Ip852;

public class Ip852FrameCodecTests
{
    [Fact]
    public void Encode_then_decode_roundtrip_preserves_header_fields()
    {
        var header = new Ip852Header(
            PacketType: Ip852PacketType.Ip852,
            ProtocolCode: 0x07,
            Version: 2,
            ExtendedHeaderSize: 4,
            Session: 0xDEADBEEF,
            Sequence: 42,
            TimestampMs: 123_456);
        var ext = new byte[] { 0x11, 0x22, 0x33, 0x44 };
        var pdu = new byte[] { 0xAA, 0xBB, 0xCC };

        var buf = new byte[Ip852FrameCodec.FixedHeaderSize + ext.Length + pdu.Length];
        var written = Ip852FrameCodec.Encode(buf, header, ext, pdu);
        Assert.Equal(buf.Length, written);

        var decoded = Ip852FrameCodec.DecodeHeader(buf, out var extStart, out var pduStart);
        Assert.Equal(header, decoded);
        Assert.Equal(Ip852FrameCodec.FixedHeaderSize, extStart);
        Assert.Equal(Ip852FrameCodec.FixedHeaderSize + ext.Length, pduStart);
        Assert.Equal(ext, buf[extStart..(extStart + ext.Length)]);
        Assert.Equal(pdu, buf[pduStart..]);
    }

    [Fact]
    public void Decode_rejects_truncated_packet()
    {
        var tooShort = new byte[8];
        Assert.Throws<ArgumentException>(() => Ip852FrameCodec.DecodeHeader(tooShort, out _, out _));
    }

    [Fact]
    public void Decode_rejects_declared_extended_header_overrun()
    {
        var buf = new byte[Ip852FrameCodec.FixedHeaderSize + 2];
        buf[3] = 10; // extHeaderSize claims 10 bytes but only 2 remain
        Assert.Throws<ArgumentException>(() => Ip852FrameCodec.DecodeHeader(buf, out _, out _));
    }

    [Fact]
    public void Encode_rejects_extended_header_length_mismatch()
    {
        var header = new Ip852Header(Ip852PacketType.Ip852, 0, 2, 4, 0, 0, 0);
        var ext = new byte[] { 0x11, 0x22 }; // only 2 bytes but header says 4
        var buf = new byte[32];
        Assert.Throws<ArgumentException>(() => Ip852FrameCodec.Encode(buf, header, ext, Array.Empty<byte>()));
    }
}
