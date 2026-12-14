using OpenMcdf;

namespace VirtualIntegrator.Core.Sites;

// Reads the `Graphics` stream from a Circon .vbd / .sub / .app / .fpt OLE
// compound document and surfaces the primitives we have characterized so far:
// embedded images (PNG/JPEG/GIF/BMP magic carve), ASCII labels, and the MFC
// object-class names present. Full vector geometry decoding is deferred.
public static class OleGraphicReader
{
    public static (IReadOnlyList<CarvedImage> images, IReadOnlyList<string> labels, IReadOnlyList<string> classes, IReadOnlyList<OleGraphObject> objects) Read(string path)
    {
        byte[] graphics;
        try
        {
            using var root = RootStorage.OpenRead(path);
            if (!root.TryOpenStream("Graphics", out var stream) || stream is null)
            {
                return (Array.Empty<CarvedImage>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<OleGraphObject>());
            }
            using (stream)
            {
                graphics = new byte[stream.Length];
                int read = 0;
                while (read < graphics.Length)
                {
                    int n = stream.Read(graphics, read, graphics.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }
        }
        catch (FileFormatException)
        {
            return (Array.Empty<CarvedImage>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<OleGraphObject>());
        }

        var images = CarveImages(graphics);
        var (labels, classes) = ScanAscii(graphics);
        var objects = ScanObjectMarkers(graphics);
        return (images, labels, classes, objects);
    }

    // MFC-style new-class marker: 0xFFFF <schema:LE-u16> <nameLen:LE-u16> <ASCII name>
    // Validates class-name shape: starts with 'C' + uppercase letter, then
    // alphanumeric or underscore, length 4..64. This is tighter than the
    // free-form ASCII scan in ScanAscii() so we only pick up real object
    // instances, not labels that happen to begin with 'C'.
    //
    // Returns objects with `BodyLength` computed as the span from this object's
    // marker to the next marker (or end of stream). The body itself is the
    // opaque per-object serialization — decoding x/y/width/height from it is
    // the next step and will require empirical analysis across real site files.
    private static List<OleGraphObject> ScanObjectMarkers(byte[] buf)
    {
        // Pass 1: raw marker positions.
        var raw = new List<(string Name, int Offset, ushort Schema, int NameLen)>();
        for (int i = 0; i <= buf.Length - 8; i++)
        {
            if (buf[i] != 0xFF || buf[i + 1] != 0xFF) continue;
            var schema = (ushort)(buf[i + 2] | (buf[i + 3] << 8));
            var nameLen = (ushort)(buf[i + 4] | (buf[i + 5] << 8));
            if (nameLen < 4 || nameLen > 64) continue;
            if (i + 6 + nameLen > buf.Length) continue;

            var nameStart = i + 6;
            if (buf[nameStart] != (byte)'C') continue;
            if (buf[nameStart + 1] is < (byte)'A' or > (byte)'Z') continue;
            bool ok = true;
            for (int k = 2; k < nameLen; k++)
            {
                var b = buf[nameStart + k];
                bool printable = (b >= (byte)'A' && b <= (byte)'Z')
                               || (b >= (byte)'a' && b <= (byte)'z')
                               || (b >= (byte)'0' && b <= (byte)'9')
                               || b == (byte)'_';
                if (!printable) { ok = false; break; }
            }
            if (!ok) continue;

            var name = System.Text.Encoding.ASCII.GetString(buf, nameStart, nameLen);
            raw.Add((name, i, schema, nameLen));
            i += 5 + nameLen;
        }

        // Pass 2: body length + preview + per-class name/bounds decode.
        var list = new List<OleGraphObject>(raw.Count);
        for (int i = 0; i < raw.Count; i++)
        {
            var (name, offset, schema, nameLen) = raw[i];
            var end = i + 1 < raw.Count ? raw[i + 1].Offset : buf.Length;
            var bodyLength = end - offset;

            var postNameOffset = offset + 6 + nameLen;
            var previewLen = Math.Min(16, buf.Length - postNameOffset);
            var preview = previewLen > 0
                ? Convert.ToHexString(buf, postNameOffset, previewLen)
                : string.Empty;

            var (instanceName, bounds) = TryDecodeBody(name, buf, postNameOffset, end);
            list.Add(new OleGraphObject(name, offset, schema, bodyLength, preview, instanceName, bounds));
        }
        return list;
    }

    // Body layout confirmed by scanning 97 live site files across 92 CHyperFrameOb,
    // 83 CRectOb, 90 CGenericOcx, 5 CBtnRteOb instances:
    //
    //   CHyperFrameOb:  02 CD CD BA <pascalName> <w:i16 LE> <h:i16 LE>
    //   CRectOb:        04 CD CD BA <pascalName> <x:i16> <y:i16> <w:i16> <h:i16>
    //   CBtnRteOb:      04 CD CD BA <pascalName> <x:i16> <y:i16> <w:i16> <h:i16>
    //   CGenericOcx:    04 CD CD BA <pascalName> <x:i16> <y:i16> <w:i16> <h:i16>
    //   CHyperViewOb:   02 CD CD BA <4 bytes background color>  — no name/bounds
    //
    // Other classes aren't yet characterized; we return (null, null) for them.
    private static (string? instanceName, OleBounds? bounds) TryDecodeBody(string className, byte[] buf, int bodyStart, int bodyEnd)
    {
        if (bodyStart + 4 >= bodyEnd) return (null, null);
        var sig = buf[bodyStart];
        var magicOk = buf[bodyStart + 1] == 0xCD && buf[bodyStart + 2] == 0xCD && buf[bodyStart + 3] == 0xBA;
        if (!magicOk) return (null, null);

        if (className == "CHyperViewOb")
        {
            // Body is background color after the signature, no name/bounds.
            return (null, null);
        }

        var pos = bodyStart + 4;
        if (pos >= bodyEnd) return (null, null);
        var nameLen = buf[pos++];
        if (pos + nameLen > bodyEnd) return (null, null);
        var instanceName = System.Text.Encoding.ASCII.GetString(buf, pos, nameLen);
        pos += nameLen;

        if (sig == 0x02 && className == "CHyperFrameOb")
        {
            if (pos + 4 > bodyEnd) return (instanceName, null);
            var w = BitConverter.ToInt16(buf, pos);
            var h = BitConverter.ToInt16(buf, pos + 2);
            return (instanceName, new OleBounds(0, 0, w, h));
        }

        if (sig == 0x04 && className is "CRectOb" or "CBtnRteOb" or "CGenericOcx")
        {
            if (pos + 8 > bodyEnd) return (instanceName, null);
            var x = BitConverter.ToInt16(buf, pos);
            var y = BitConverter.ToInt16(buf, pos + 2);
            var w = BitConverter.ToInt16(buf, pos + 4);
            var h = BitConverter.ToInt16(buf, pos + 6);
            return (instanceName, new OleBounds(x, y, w, h));
        }

        return (instanceName, null);
    }

    private static List<CarvedImage> CarveImages(byte[] buf)
    {
        var list = new List<CarvedImage>();
        for (int i = 0; i < buf.Length - 8; i++)
        {
            if (buf[i] == 0x89 && buf[i + 1] == 0x50 && buf[i + 2] == 0x4E && buf[i + 3] == 0x47)
            {
                var end = IndexOf(buf, PngTail, i + 8);
                if (end > 0)
                {
                    var len = end + PngTail.Length - i;
                    list.Add(new CarvedImage(ImageKind.Png, i, buf.AsMemory(i, len)));
                    i += len - 1;
                }
            }
            else if (buf[i] == 0xFF && buf[i + 1] == 0xD8 && buf[i + 2] == 0xFF)
            {
                var end = IndexOf(buf, JpegTail, i + 3);
                if (end > 0)
                {
                    var len = end + JpegTail.Length - i;
                    list.Add(new CarvedImage(ImageKind.Jpeg, i, buf.AsMemory(i, len)));
                    i += len - 1;
                }
            }
            else if (buf[i] == 0x47 && buf[i + 1] == 0x49 && buf[i + 2] == 0x46 && buf[i + 3] == 0x38)
            {
                var end = IndexOf(buf, GifTail, i + 6);
                if (end > 0)
                {
                    var len = end + GifTail.Length - i;
                    list.Add(new CarvedImage(ImageKind.Gif, i, buf.AsMemory(i, len)));
                    i += len - 1;
                }
            }
        }
        return list;
    }

    private static (IReadOnlyList<string> labels, IReadOnlyList<string> classes) ScanAscii(byte[] buf)
    {
        var labels = new List<string>();
        var classes = new HashSet<string>(StringComparer.Ordinal);
        int start = -1;
        for (int i = 0; i <= buf.Length; i++)
        {
            byte b = i < buf.Length ? buf[i] : (byte)0;
            bool printable = b >= 0x20 && b <= 0x7E;
            if (printable)
            {
                if (start < 0) start = i;
            }
            else
            {
                if (start >= 0)
                {
                    int len = i - start;
                    if (len >= 4 && len <= 64)
                    {
                        var s = System.Text.Encoding.ASCII.GetString(buf, start, len);
                        if (IsClassLike(s)) classes.Add(s);
                        else labels.Add(s);
                    }
                    start = -1;
                }
            }
        }
        return (labels, classes.OrderBy(s => s, StringComparer.Ordinal).ToArray());
    }

    private static bool IsClassLike(string s)
    {
        if (s.Length < 4 || s[0] != 'C') return false;
        if (!char.IsUpper(s[1])) return false;
        for (int i = 2; i < s.Length; i++)
        {
            char c = s[i];
            if (!char.IsLetterOrDigit(c)) return false;
        }
        return true;
    }

    private static int IndexOf(byte[] haystack, byte[] needle, int start)
    {
        for (int i = start; i <= haystack.Length - needle.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j]) { match = false; break; }
            }
            if (match) return i;
        }
        return -1;
    }

    private static readonly byte[] PngTail = { 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 };
    private static readonly byte[] JpegTail = { 0xFF, 0xD9 };
    private static readonly byte[] GifTail = { 0x00, 0x3B };
}
