namespace VirtualIntegrator.Core.Snvt;

// Curated seed of commonly-used SNVTs from the LonMark SNVT & SCPT Master
// List v15 (snvtscpt.pdf, Nov 2014). Partial on purpose — a follow-up will
// generate the full ~200-entry table from the Master List PDF.
public static class SnvtLibrary
{
    private static readonly SnvtDefinition[] s_entries =
    {
        new(  1, "SNVT_amp",         SnvtEncoding.Int16,       0.1,   0.0, "A",   "Current"),
        new(  8, "SNVT_count",       SnvtEncoding.UInt16,      1.0,   0.0, "",    "Count 0..65535"),
        new(  9, "SNVT_count_inc",   SnvtEncoding.Int16,       1.0,   0.0, "",    "Count delta"),
        new( 27, "SNVT_power",       SnvtEncoding.UInt16,      0.1,   0.0, "W",   "Power"),
        new( 30, "SNVT_press",       SnvtEncoding.Int16,       0.1,   0.0, "kPa", "Pressure"),
        new( 51, "SNVT_count_f",     SnvtEncoding.Float32,     1.0,   0.0, "",    "Count (float)"),
        new( 53, "SNVT_flow_f",      SnvtEncoding.Float32,     1.0,   0.0, "L/s", "Flow (float)"),
        new( 63, "SNVT_temp_f",      SnvtEncoding.Float32,     1.0,   0.0, "°C",  "Temperature (float)"),
        new( 81, "SNVT_lev_percent", SnvtEncoding.Int16,       0.005, 0.0, "%",   "Percent -163.835..163.830"),
        new( 95, "SNVT_switch",      SnvtEncoding.SwitchStruct,0.5,   0.0, "%",   "Switch value 0..200 (×0.5%) + state"),
        new(105, "SNVT_temp_p",      SnvtEncoding.Int16,       0.01,  0.0, "°C",  "Temperature (HVAC)"),
        new(107, "SNVT_time_sec",    SnvtEncoding.UInt16,      0.1,   0.0, "s",   "Time (seconds)"),
        new(108, "SNVT_hvac_mode",   SnvtEncoding.UInt8,       1.0,   0.0, "",    "HVAC mode enum"),
        new(109, "SNVT_occupancy",   SnvtEncoding.UInt8,       1.0,   0.0, "",    "Occupancy enum"),
        new(124, "SNVT_time_hour",   SnvtEncoding.UInt16,      1.0,   0.0, "h",   "Time (hours)"),
    };

    private static readonly Dictionary<int, SnvtDefinition> s_byIndex = s_entries.ToDictionary(e => e.Index);
    private static readonly Dictionary<string, SnvtDefinition> s_byName = s_entries.ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyCollection<SnvtDefinition> All => s_entries;
    public static bool TryGet(int index, out SnvtDefinition? def) => (def = s_byIndex.GetValueOrDefault(index)) is not null;
    public static bool TryGet(string name, out SnvtDefinition? def) => (def = s_byName.GetValueOrDefault(name)) is not null;
}
