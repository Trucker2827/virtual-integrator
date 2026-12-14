using VirtualIntegrator.Core.Snvt;
using Xunit;

namespace VirtualIntegrator.Core.Tests.Snvt;

public class SnvtCodecTests
{
    [Fact]
    public void Temp_p_decodes_22_5_degrees_as_big_endian_int16_times_0_01()
    {
        // 22.5°C / 0.01 = 2250 → 0x08CA big-endian
        _ = SnvtLibrary.TryGet(105, out var def);
        var value = SnvtCodec.Decode(def!, new byte[] { 0x08, 0xCA });
        Assert.Equal(22.5, value, 3);
    }

    [Fact]
    public void Temp_p_encode_roundtrips()
    {
        _ = SnvtLibrary.TryGet(105, out var def);
        var encoded = SnvtCodec.Encode(def!, -17.78);
        var decoded = SnvtCodec.Decode(def!, encoded);
        Assert.Equal(-17.78, decoded, 2);
    }

    [Fact]
    public void Count_decodes_unsigned_big_endian()
    {
        _ = SnvtLibrary.TryGet(8, out var def);
        Assert.Equal(1000.0, SnvtCodec.Decode(def!, new byte[] { 0x03, 0xE8 }));
    }

    [Fact]
    public void Count_f_decodes_float_big_endian()
    {
        _ = SnvtLibrary.TryGet(51, out var def);
        var value = SnvtCodec.Decode(def!, new byte[] { 0x42, 0x48, 0x00, 0x00 }); // 50.0f BE
        Assert.Equal(50.0, value, 3);
    }

    [Fact]
    public void Switch_struct_packs_value_and_state_into_value_dot_state()
    {
        _ = SnvtLibrary.TryGet(95, out var def);
        var value = SnvtCodec.Decode(def!, new byte[] { 150, 1 });
        Assert.Equal(150.01, value, 3);
    }

    [Fact]
    public void Decode_short_buffer_returns_NaN()
    {
        _ = SnvtLibrary.TryGet(105, out var def);
        Assert.True(double.IsNaN(SnvtCodec.Decode(def!, new byte[] { 0x08 })));
    }

    [Fact]
    public void Lookup_by_name_is_case_insensitive()
    {
        Assert.True(SnvtLibrary.TryGet("snvt_temp_p", out var a) && a is not null);
        Assert.True(SnvtLibrary.TryGet("SNVT_TEMP_P", out var b) && b is not null);
        Assert.Equal(a!.Index, b!.Index);
    }
}
