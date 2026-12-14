using OpenMcdf;
using VirtualIntegrator.Core.Sites;
using Xunit;

namespace VirtualIntegrator.Core.Tests.Sites;

public class OleGraphicReaderTests
{
    [Fact]
    public void Reads_embedded_PNG_and_class_names_from_synthetic_vbd()
    {
        var temp = Path.GetTempFileName();
        try
        {
            CreateSyntheticCompoundFile(temp, "Graphics", BuildGraphicsStream());

            var (images, labels, classes, _) = OleGraphicReader.Read(temp);

            Assert.Single(images);
            Assert.Equal(ImageKind.Png, images[0].Kind);
            Assert.Contains("CHyperFrameOb", classes);
            Assert.Contains("FirstFloor", labels);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    [Fact]
    public void Missing_graphics_stream_returns_empty_collections()
    {
        var temp = Path.GetTempFileName();
        try
        {
            CreateSyntheticCompoundFile(temp, "Other", new byte[] { 1, 2, 3 });

            var (images, labels, classes, objects) = OleGraphicReader.Read(temp);
            Assert.Empty(images);
            Assert.Empty(labels);
            Assert.Empty(classes);
            Assert.Empty(objects);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    [Fact]
    public void ScanObjectMarkers_detects_MFC_style_class_markers_with_schema_and_length()
    {
        var temp = Path.GetTempFileName();
        try
        {
            using var ms = new MemoryStream();
            ms.Write(new byte[] { 0x00, 0x11, 0x22 });
            // Object 1: 0xFFFF schema=0 len=13 "CHyperFrameOb"
            ms.Write(new byte[] { 0xFF, 0xFF, 0x00, 0x00, 0x0D, 0x00 });
            ms.Write(System.Text.Encoding.ASCII.GetBytes("CHyperFrameOb"));
            // HyperFrame body: 02 CD CD BA <pascal 'Page1'> <w=800> <h=600>
            ms.Write(new byte[] { 0x02, 0xCD, 0xCD, 0xBA });
            ms.WriteByte(5); ms.Write(System.Text.Encoding.ASCII.GetBytes("Page1"));
            ms.Write(new byte[] { 0x20, 0x03, 0x58, 0x02 }); // w=0x0320=800, h=0x0258=600
            // Object 2: 0xFFFF schema=2 len=7 "CRectOb"
            ms.Write(new byte[] { 0xFF, 0xFF, 0x02, 0x00, 0x07, 0x00 });
            ms.Write(System.Text.Encoding.ASCII.GetBytes("CRectOb"));
            // Rect body: 04 CD CD BA <pascal 'Frame1'> <x=18> <y=230> <w=650> <h=518>
            ms.Write(new byte[] { 0x04, 0xCD, 0xCD, 0xBA });
            ms.WriteByte(6); ms.Write(System.Text.Encoding.ASCII.GetBytes("Frame1"));
            ms.Write(new byte[] { 0x12, 0x00, 0xE6, 0x00, 0x8A, 0x02, 0x06, 0x02 });

            CreateSyntheticCompoundFile(temp, "Graphics", ms.ToArray());

            var (_, _, _, objects) = OleGraphicReader.Read(temp);

            Assert.Equal(2, objects.Count);

            Assert.Equal("CHyperFrameOb", objects[0].ClassName);
            Assert.Equal("Page1", objects[0].InstanceName);
            Assert.Equal(new OleBounds(0, 0, 800, 600), objects[0].Bounds);

            Assert.Equal("CRectOb", objects[1].ClassName);
            Assert.Equal("Frame1", objects[1].InstanceName);
            Assert.Equal(new OleBounds(18, 230, 650, 518), objects[1].Bounds);
            Assert.StartsWith("04CDCDBA", objects[1].BodyPreviewHex);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private static void CreateSyntheticCompoundFile(string path, string streamName, byte[] data)
    {
        using var root = RootStorage.Create(path);
        using var stream = root.CreateStream(streamName);
        stream.Write(data, 0, data.Length);
    }

    private static byte[] BuildGraphicsStream()
    {
        using var ms = new MemoryStream();
        var label = System.Text.Encoding.ASCII.GetBytes("FirstFloor");
        ms.Write(label);
        ms.WriteByte(0);
        var cls = System.Text.Encoding.ASCII.GetBytes("CHyperFrameOb");
        ms.Write(cls);
        ms.WriteByte(0);
        byte[] png = {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
            0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
            0x89,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x44, 0x41, 0x54,
            0x78, 0x9C, 0x62, 0x00, 0x01, 0x00, 0x00, 0x05,
            0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4,
            0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44,
            0xAE, 0x42, 0x60, 0x82,
        };
        ms.Write(png);
        return ms.ToArray();
    }
}
