namespace VirtualIntegrator.Core.Snvt;

// One Standard Network Variable Type from the LonMark SNVT Master List.
// Encoded value on the wire is big-endian. Scaled engineering value is
// computed as `raw * ScaleFactor + Offset` for the scalar encodings.
public sealed record SnvtDefinition(
    int Index,
    string Name,
    SnvtEncoding Encoding,
    double ScaleFactor,
    double Offset,
    string Units,
    string Description);

public enum SnvtEncoding
{
    UInt8,
    Int8,
    UInt16,
    Int16,
    UInt32,
    Int32,
    Float32,
    // Composite SNVT_switch { byte value, byte state } — decoded as a packed
    // double where the integer part carries `value` (0..200) and the fractional
    // part carries `state` (×0.01 → 0, 0.01, 0.02 for off/on/none). Keeps the
    // public API scalar; a richer struct model is a follow-up.
    SwitchStruct,
}
