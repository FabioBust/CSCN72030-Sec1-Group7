using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AquaGuard.Core;
using AquaGuard.Data;
using AquaGuard.Devices.Equipment;

namespace AquaGuard.Tests;

[TestClass]
public sealed class VisitorDashboardIntegrationTests
{
    [STATestMethod]
    [DoNotParallelize]
    public void CameraSwitchesSnapshotsAndClearsThePreviousImageWhenUnavailable()
    {
        const string sensorDirectory = "AQUAGUARD_SENSOR_DATA_DIRECTORY";
        string? originalDirectory = Environment.GetEnvironmentVariable(sensorDirectory);
        string root = Directory.CreateTempSubdirectory("aquaguard-camera-").FullName;
        try
        {
            WriteSnapshot(root, "reef", 2);
            WriteSnapshot(root, "kelp", 3);
            Environment.SetEnvironmentVariable(sensorDirectory, root);
            var reef = new Habitat("reef", "Reef");
            var kelp = new Habitat("kelp", "Kelp");
            var empty = new Habitat("empty", "Empty");
            var hub = new Hub(new AuthenticationService(null), new DataTransitBus(), [reef, kelp, empty]);
            var visitor = new VisitorWindow(hub, () => { });
            try
            {
                var selection = (ComboBox)visitor.FindName("HabitatSelection");
                var image = (Image)visitor.FindName("CameraImage");
                var status = (TextBlock)visitor.FindName("CameraStatus");

                selection.SelectedItem = reef;
                Assert.AreEqual(2, ((BitmapSource)image.Source).PixelWidth);
                Assert.AreEqual(string.Empty, status.Text);
                selection.SelectedItem = kelp;
                Assert.AreEqual(3, ((BitmapSource)image.Source).PixelWidth);
                Assert.AreEqual(string.Empty, status.Text);
                selection.SelectedItem = empty;
                Assert.IsNull(image.Source);
                Assert.AreEqual("Camera unavailable for the selected habitat.", status.Text);
            }
            finally
            {
                visitor.Close();
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(sensorDirectory, originalDirectory);
            Directory.Delete(root, recursive: true);
        }
    }

    private static void WriteSnapshot(string root, string habitatId, int width)
    {
        string directory = Directory.CreateDirectory(Path.Combine(root, habitatId)).FullName;
        var bitmap = BitmapSource.Create(width, 1, 96, 96, PixelFormats.Gray8, null, new byte[width], width);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(directory, "camera.png"));
        encoder.Save(stream);
    }

    [STATestMethod]
    public void FeedingShowsEligibilityAndCooldownForTheSelectedHabitat()
    {
        string root = Directory.CreateTempSubdirectory("aquaguard-visitor-").FullName;
        try
        {
            var logger = new DataLogger(Path.Combine(root, "history.db"));
            var clock = new FeedingClock();
            var kelp = new Habitat("kelp", "Kelp");
            var reef = new Habitat("reef", "Reef");
            reef.AddEquipment(new FoodDispenser("food", "reef", "Feeder", clock) { Logger = logger });
            kelp.AddEquipment(new FoodDispenser("food", "kelp", "Feeder", clock) { Logger = logger });

            const string code = "visitor-test";
            var auth = new AuthenticationService(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code))));
            var hub = new Hub(auth, new DataTransitBus(), [kelp, reef]);
            Assert.IsTrue(auth.TrySignIn(code));
            hub.SetEquipmentPower("reef", "food", true);
            auth.TrySignIn(null);

            var visitor = new VisitorWindow(hub, () => { });
            try
            {
                var habitat = (ComboBox)visitor.FindName("HabitatSelection");
                var feed = (Button)visitor.FindName("FeedButton");
                var status = (TextBlock)visitor.FindName("FeedingStatus");
                habitat.SelectedItem = kelp;
                Assert.IsFalse(feed.IsEnabled);
                habitat.SelectedItem = reef;
                Assert.IsTrue(feed.IsEnabled);
                Assert.AreEqual("Feeding is available.", status.Text);

                feed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.AreEqual("One simulated portion dispensed.", status.Text);
                Assert.IsFalse(feed.IsEnabled);
                Assert.HasCount(1, logger.ReadFeedings("reef", "food", clock.Now.AddDays(-1)));
                Assert.HasCount(0, logger.ReadFeedings("kelp", "food", clock.Now.AddDays(-1)));

                clock.Now += TimeSpan.FromHours(2) - TimeSpan.FromTicks(1);
                habitat.SelectedItem = kelp;
                habitat.SelectedItem = reef;
                Assert.IsFalse(feed.IsEnabled);
                Assert.AreEqual("Feeding is unavailable.", status.Text);

                clock.Now += TimeSpan.FromTicks(1);
                habitat.SelectedItem = kelp;
                habitat.SelectedItem = reef;
                Assert.IsTrue(feed.IsEnabled);
                Assert.AreEqual("Feeding is available.", status.Text);
            }
            finally
            {
                visitor.Close();
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class FeedingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
