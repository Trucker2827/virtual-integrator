using System.Globalization;
using VirtualIntegrator.Core.Snvt;

namespace VirtualIntegrator.Cli;

internal static class SnvtCommands
{
    public static int List()
    {
        foreach (var e in SnvtLibrary.All.OrderBy(x => x.Index))
        {
            Console.WriteLine($"{e.Index,4}  {e.Name,-20}  {e.Encoding,-13}  scale={e.ScaleFactor,-6}  {e.Units,-4}  {e.Description}");
        }
        return 0;
    }

    public static int Decode(int index, string hex)
    {
        if (!SnvtLibrary.TryGet(index, out var def) || def is null)
        {
            Console.Error.WriteLine($"SNVT index {index} not in seed library.");
            return 2;
        }
        byte[] bytes;
        try { bytes = Convert.FromHexString(hex); }
        catch (FormatException ex) { Console.Error.WriteLine($"bad hex: {ex.Message}"); return 3; }
        var v = SnvtCodec.Decode(def, bytes);
        Console.WriteLine($"{def.Name}  raw={hex}  value={v.ToString("G", CultureInfo.InvariantCulture)} {def.Units}");
        return 0;
    }
}
