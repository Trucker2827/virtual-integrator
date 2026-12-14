using VirtualIntegrator.Core.Xif;

namespace VirtualIntegrator.Cli;

internal static class XifCommands
{
    public static int Info(string path)
    {
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"XIF file not found: {path}");
            return 2;
        }
        XifDocument doc;
        try
        {
            doc = XifParser.Parse(path);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"XIF parse failed: {ex.Message}");
            return 3;
        }

        Console.WriteLine($"File:       {doc.FileHeader}");
        Console.WriteLine($"ProgramId:  {doc.ProgramId}");
        Console.WriteLine($"Device:     {doc.DeviceName}");
        Console.WriteLine($"Variables:  {doc.Variables.Count}");
        foreach (var v in doc.Variables.Take(10))
        {
            Console.WriteLine($"  {v.Index,4}  {v.Name}");
        }
        if (doc.Variables.Count > 10)
        {
            Console.WriteLine($"  … {doc.Variables.Count - 10} more");
        }
        return 0;
    }
}
