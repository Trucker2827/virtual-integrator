using OpenMcdf;
using VirtualIntegrator.Core.Sites;
using Xunit;

namespace VirtualIntegrator.Core.Tests.Sites;

public class SiteLoaderTests
{
    [Fact]
    public void Load_walks_subsystem_tree_and_counts_pages_and_devices()
    {
        var root = Directory.CreateTempSubdirectory("vi-site-").FullName;
        try
        {
            WriteSyntheticOle(Path.Combine(root, "_default.vbd"));

            var floor1 = Path.Combine(root, "Floor 1");
            Directory.CreateDirectory(floor1);
            WriteSyntheticOle(Path.Combine(floor1, "_default.sub"));
            WriteSyntheticOle(Path.Combine(floor1, "VAV-1-01.app"));
            WriteSyntheticOle(Path.Combine(floor1, "VAV-1-02.app"));

            var cameras = Path.Combine(root, "Cameras");
            Directory.CreateDirectory(cameras);
            WriteSyntheticOle(Path.Combine(cameras, "_default.vbd"));

            var project = SiteLoader.Load(root);

            Assert.Equal(2, project.Subsystems.Count);
            var floor = project.Subsystems.Single(s => s.Name == "Floor 1");
            Assert.Single(floor.Pages);
            Assert.Equal(2, floor.Devices.Count);
            Assert.Equal(new[] { "VAV-1-01", "VAV-1-02" }, floor.Devices.Select(d => d.Name).OrderBy(n => n));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void WriteSyntheticOle(string path)
    {
        using var root = RootStorage.Create(path);
        using var stream = root.CreateStream("Graphics");
        stream.Write(new byte[] { 0x00 }, 0, 1);
        root.Commit();
    }
}
