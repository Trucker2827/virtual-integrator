using System.Text.RegularExpressions;

namespace VirtualIntegrator.Core.Xif;

// Minimum-viable XIF v4 parser. Extracts:
//   - the top-level file header line (tool + XIF version)
//   - the 8-byte LonMark Program ID (e.g. "80:00:2A:56:0A:03:04:02")
//   - the device self-doc string (starts with `"`) and its friendly name
//     (the text after the last ';' in the self-doc)
//   - every "VAR <name> <index> <flags...>" declaration
//
// Does NOT decode: capability bytes, SNVT/UNVT table, functional blocks,
// configuration-property blocks, or the per-VAR SNVT-type numeric payload.
// Those are tracked follow-ups.
public static partial class XifParser
{
    public static XifDocument Parse(string path) => ParseText(File.ReadAllText(path));

    public static XifDocument ParseText(string text)
    {
        string? fileHeader = null, programId = null, selfDoc = null, deviceName = null;
        var vars = new List<XifVariable>();

        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (line.Length == 0) continue;

            if (fileHeader is null && line.StartsWith("File:", StringComparison.Ordinal))
            {
                fileHeader = line;
                continue;
            }

            if (programId is null && ProgramIdRegex().IsMatch(line))
            {
                programId = line.Trim();
                continue;
            }

            if (selfDoc is null && line.StartsWith('"'))
            {
                selfDoc = line;
                var semi = line.LastIndexOf(';');
                if (semi >= 0 && semi + 1 < line.Length)
                {
                    deviceName = line[(semi + 1)..].Trim().TrimEnd('"');
                }
                continue;
            }

            if (line.StartsWith("VAR ", StringComparison.Ordinal))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 3 && int.TryParse(parts[2], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var index))
                {
                    var flags = new List<int>(parts.Length - 3);
                    for (int k = 3; k < parts.Length; k++)
                    {
                        if (int.TryParse(parts[k], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var f))
                        {
                            flags.Add(f);
                        }
                    }
                    vars.Add(new XifVariable(parts[1], index, flags));
                }
            }
        }

        return new XifDocument(fileHeader, programId, selfDoc, deviceName, vars);
    }

    [GeneratedRegex(@"^[0-9A-Fa-f]{2}(:[0-9A-Fa-f]{2}){7}\s*$")]
    private static partial Regex ProgramIdRegex();
}
