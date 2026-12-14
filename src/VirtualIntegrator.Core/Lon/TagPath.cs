namespace VirtualIntegrator.Core.Lon;

// Network variable item path convention for v1: "<subnet>/<node>/<nvIndex>"
// (decimal). Example: "2/3/5" → subnet 2, node 3, NV index 5.
// Future: richer paths like "building/floor/device/nv-name" via a catalog.
public readonly record struct TagPath(byte Subnet, byte Node, int NvIndex)
{
    public static bool TryParse(string itemPath, out TagPath result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(itemPath)) return false;
        var parts = itemPath.Split('/');
        if (parts.Length != 3) return false;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (!byte.TryParse(parts[0], System.Globalization.NumberStyles.Integer, inv, out var s)) return false;
        if (!byte.TryParse(parts[1], System.Globalization.NumberStyles.Integer, inv, out var n)) return false;
        if (!int.TryParse(parts[2], System.Globalization.NumberStyles.Integer, inv, out var i)) return false;
        if (i is < 0 or > 0x3FFF) return false;
        result = new TagPath(s, n, i);
        return true;
    }

    public LonAddress ToAddress() => new(0, Subnet, Node);

    public override string ToString() => $"{Subnet}/{Node}/{NvIndex}";
}
