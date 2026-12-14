using System.Buffers.Binary;

namespace VirtualIntegrator.Lon.Ip852;

// Encodes / decodes the fixed 16-byte CEA-852 header described in Ip852Header.
// Extended-header bytes (auth HMAC etc.) are carried verbatim but not yet
// cryptographically processed — see the module comment on Ip852Header.
public static class Ip852FrameCodec
{
    public const int FixedHeaderSize = 16;

    public static int Encode(Span<byte> buffer, Ip852Header header, ReadOnlySpan<byte> extendedHeader, ReadOnlySpan<byte> innerPdu)
    {
        if (extendedHeader.Length != header.ExtendedHeaderSize)
        {
            throw new ArgumentException(
                $"extendedHeader length {extendedHeader.Length} doesn't match header.ExtendedHeaderSize {header.ExtendedHeaderSize}.",
                nameof(extendedHeader));
        }
        var total = FixedHeaderSize + extendedHeader.Length + innerPdu.Length;
        if (buffer.Length < total)
        {
            throw new ArgumentException($"buffer too small: need {total}, got {buffer.Length}.", nameof(buffer));
        }

        buffer[0] = (byte)header.PacketType;
        buffer[1] = header.ProtocolCode;
        buffer[2] = (byte)((header.Version & 0x0F) << 4);
        buffer[3] = header.ExtendedHeaderSize;
        BinaryPrimitives.WriteUInt32LittleEndian(buffer[4..], header.Session);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer[8..], header.Sequence);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer[12..], header.TimestampMs);
        extendedHeader.CopyTo(buffer[FixedHeaderSize..]);
        innerPdu.CopyTo(buffer[(FixedHeaderSize + extendedHeader.Length)..]);
        return total;
    }

    public static Ip852Header DecodeHeader(ReadOnlySpan<byte> buffer, out int extendedHeaderOffset, out int innerPduOffset)
    {
        if (buffer.Length < FixedHeaderSize)
        {
            throw new ArgumentException($"packet too short for CEA-852 header: {buffer.Length} bytes.", nameof(buffer));
        }
        var header = new Ip852Header(
            PacketType: (Ip852PacketType)buffer[0],
            ProtocolCode: buffer[1],
            Version: (byte)((buffer[2] >> 4) & 0x0F),
            ExtendedHeaderSize: buffer[3],
            Session: BinaryPrimitives.ReadUInt32LittleEndian(buffer[4..]),
            Sequence: BinaryPrimitives.ReadUInt32LittleEndian(buffer[8..]),
            TimestampMs: BinaryPrimitives.ReadUInt32LittleEndian(buffer[12..]));
        extendedHeaderOffset = FixedHeaderSize;
        innerPduOffset = FixedHeaderSize + header.ExtendedHeaderSize;
        if (innerPduOffset > buffer.Length)
        {
            throw new ArgumentException(
                $"declared extended header size {header.ExtendedHeaderSize} overruns packet length {buffer.Length}.",
                nameof(buffer));
        }
        return header;
    }
}
