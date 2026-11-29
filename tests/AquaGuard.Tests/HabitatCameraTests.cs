using System.IO;
using AquaGuard.Core;

namespace AquaGuard.Tests;

[TestClass]
public sealed class HabitatCameraTests
{
    [TestMethod]
    public void SelectionMapsToItsOwnSnapshotAndUnavailableFeedClearsTheMapping()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            foreach (string habitat in new[] { "reef", "kelp" })
            {
                Directory.CreateDirectory(Path.Combine(root, habitat));
                File.WriteAllBytes(Path.Combine(root, habitat, "camera.png"), [1]);
            }
            var camera = new HabitatCamera(root);
            Assert.AreEqual(Path.Combine(root, "reef", "camera.png"), camera.FindSnapshot("reef"));
            Assert.AreEqual(Path.Combine(root, "kelp", "camera.png"), camera.FindSnapshot("kelp"));
            File.Delete(Path.Combine(root, "reef", "camera.png"));
            Assert.IsNull(camera.FindSnapshot("reef"));
            Assert.IsNotNull(camera.FindSnapshot("kelp"));
            Assert.IsNull(camera.FindSnapshot("../kelp"));
            Assert.IsNull(new HabitatCamera(null).FindSnapshot("reef"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
