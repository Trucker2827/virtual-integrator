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
            File.WriteAllBytes(Path.Combine(root, "_default.vbd"), BuildSyntheticOle());

            var floor1 = Path.Combine(root, "Floor 1");
            Directory.CreateDirectory(floor1);
            File.WriteAllBytes(Path.Combine(floor1, "_default.sub"), BuildSyntheticOle());
            File.WriteAllBytes(Path.Combine(floor1, "VAV-1-01.app"), BuildSyntheticOle());
            File.WriteAllBytes(Path.Combine(floor1, "VAV-1-02.app"), BuildSyntheticOle());

            var cameras = Path.Combine(root, "Cameras");
            Directory.CreateDirectory(cameras);
            File.WriteAllBytes(Path.Combine(cameras, "_default.vbd"), BuildSyntheticOle());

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

    private static byte[] BuildSyntheticOle()
    {
        var tmp = Path.GetTempFileName();
        try
        {
            using (var cf = new CompoundFile())
            {
                cf.RootStorage.AddStream("Graphics").SetData(new byte[] { 0x00 });
                cf.Save(tmp);
            }
            return File.ReadAllBytes(tmp);
        }
        finally
        {
            File.Delete(tmp);
        }
    }
}
