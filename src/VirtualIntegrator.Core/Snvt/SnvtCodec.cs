using System.Buffers.Binary;

namespace VirtualIntegrator.Core.Snvt;

// Big-endian wire codec for scalar SNVT encodings. Returns NaN for a missing
// or too-short payload instead of throwing so callers can forward Bad-quality
// readings without a try/catch.
public static class SnvtCodec
{
    public static double Decode(SnvtDefinition def, ReadOnlySpan<byte> raw)
    {
        switch (def.Encoding)
        {
            case SnvtEncoding.UInt8:
                return raw.Length >= 1 ? raw[0] * def.ScaleFactor + def.Offset : double.NaN;
            case SnvtEncoding.Int8:
                return raw.Length >= 1 ? (sbyte)raw[0] * def.ScaleFactor + def.Offset : double.NaN;
            case SnvtEncoding.UInt16:
                return raw.Length >= 2 ? BinaryPrimitives.ReadUInt16BigEndian(raw) * def.ScaleFactor + def.Offset : double.NaN;
            case SnvtEncoding.Int16:
                return raw.Length >= 2 ? BinaryPrimitives.ReadInt16BigEndian(raw) * def.ScaleFactor + def.Offset : double.NaN;
            case SnvtEncoding.UInt32:
                return raw.Length >= 4 ? BinaryPrimitives.ReadUInt32BigEndian(raw) * def.ScaleFactor + def.Offset : double.NaN;
            case SnvtEncoding.Int32:
                return raw.Length >= 4 ? BinaryPrimitives.ReadInt32BigEndian(raw) * def.ScaleFactor + def.Offset : double.NaN;
            case SnvtEncoding.Float32:
                return raw.Length >= 4 ? BinaryPrimitives.ReadSingleBigEndian(raw) * def.ScaleFactor + def.Offset : double.NaN;
            case SnvtEncoding.SwitchStruct:
                if (raw.Length < 2) return double.NaN;
                // Pack as value.state (e.g. 150.01 = value 150, state 1)
                return raw[0] + raw[1] * 0.01;
            default:
                return double.NaN;
        }
    }

    public static byte[] Encode(SnvtDefinition def, double engineeringValue)
    {
        switch (def.Encoding)
        {
            case SnvtEncoding.UInt8:
                return new[] { (byte)Math.Clamp((engineeringValue - def.Offset) / def.ScaleFactor, 0, 255) };
            case SnvtEncoding.Int8:
                return new[] { unchecked((byte)(sbyte)Math.Clamp((engineeringValue - def.Offset) / def.ScaleFactor, -128, 127)) };
            case SnvtEncoding.UInt16:
                var u16 = (ushort)Math.Clamp((engineeringValue - def.Offset) / def.ScaleFactor, 0, 65535);
                var b16 = new byte[2];
                BinaryPrimitives.WriteUInt16BigEndian(b16, u16);
                return b16;
            case SnvtEncoding.Int16:
                var i16 = (short)Math.Clamp((engineeringValue - def.Offset) / def.ScaleFactor, short.MinValue, short.MaxValue);
                var b16s = new byte[2];
                BinaryPrimitives.WriteInt16BigEndian(b16s, i16);
                return b16s;
            case SnvtEncoding.UInt32:
                var u32 = (uint)Math.Clamp((engineeringValue - def.Offset) / def.ScaleFactor, 0, uint.MaxValue);
                var b32 = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(b32, u32);
                return b32;
            case SnvtEncoding.Int32:
                var i32 = (int)Math.Clamp((engineeringValue - def.Offset) / def.ScaleFactor, int.MinValue, int.MaxValue);
                var b32s = new byte[4];
                BinaryPrimitives.WriteInt32BigEndian(b32s, i32);
                return b32s;
            case SnvtEncoding.Float32:
                var f = (float)((engineeringValue - def.Offset) / def.ScaleFactor);
                var bf = new byte[4];
                BinaryPrimitives.WriteSingleBigEndian(bf, f);
                return bf;
            case SnvtEncoding.SwitchStruct:
                var value = (byte)Math.Clamp((int)Math.Round(engineeringValue), 0, 200);
                var state = (byte)Math.Clamp((int)Math.Round((engineeringValue - Math.Floor(engineeringValue)) * 100), 0, 2);
                return new[] { value, state };
            default:
                throw new NotSupportedException($"SNVT encoding {def.Encoding} not supported");
        }
    }
}
