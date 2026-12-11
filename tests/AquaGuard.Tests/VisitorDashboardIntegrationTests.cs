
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
        const string sensorDirectory =
            "AQUAGUARD_SENSOR_DATA_DIRECTORY";

        string? originalDirectory =
            Environment.GetEnvironmentVariable(sensorDirectory);

        string root = Directory
            .CreateTempSubdirectory("aquaguard-camera-")
            .FullName;

        try
        {
            WriteSnapshot(root, "test-habitat-1", 2);
            WriteSnapshot(root, "test-habitat-2", 3);

            Environment.SetEnvironmentVariable(
                sensorDirectory,
                root);

            var first = new Habitat(
                "test-habitat-1", "Test Habitat 1");

            var second = new Habitat(
                "test-habitat-2", "Test Habitat 2");

            var empty = new Habitat(
                "empty", "Empty");

            var hub = new Hub(
                new AuthenticationService(null),
                new DataTransitBus(),
                [first, second, empty]);

            var visitor = new VisitorWindow(hub, () => { });

            try
            {
                var selection = (ComboBox)
                    visitor.FindName("HabitatSelection");

                var image = (Image)
                    visitor.FindName("CameraImage");

                var status = (TextBlock)
                    visitor.FindName("CameraStatus");

                var cameraNav = (Button)
                    visitor.FindName("CameraNav");

                var cameraPage = (FrameworkElement)
                    visitor.FindName("CameraPage");

                // Navigate to the redesigned Camera & Feeding page.
                selection.SelectedItem = first;

                cameraNav.RaiseEvent(
                    new RoutedEventArgs(Button.ClickEvent));

                Assert.AreEqual(
                    Visibility.Visible,
                    cameraPage.Visibility);

                // Verify the first external snapshot.
                Assert.IsNotNull(image.Source);

                Assert.AreEqual(
                    2,
                    ((BitmapSource)image.Source).PixelWidth);

                Assert.AreEqual(
                    Visibility.Collapsed,
                    status.Visibility);

                // Verify switching to another habitat.
                selection.SelectedItem = second;

                Assert.IsNotNull(image.Source);

                Assert.AreEqual(
                    3,
                    ((BitmapSource)image.Source).PixelWidth);

                Assert.AreEqual(
                    Visibility.Collapsed,
                    status.Visibility);

                // Verify that a missing camera clears the previous image.
                selection.SelectedItem = empty;

                Assert.IsNull(image.Source);

                Assert.AreEqual(
                    "Camera unavailable for the selected habitat.",
                    status.Text);

                Assert.AreEqual(
                    Visibility.Visible,
                    status.Visibility);

                // Verify recovery after selecting an unavailable camera.
                selection.SelectedItem = first;

                Assert.IsNotNull(image.Source);

                Assert.AreEqual(
                    2,
                    ((BitmapSource)image.Source).PixelWidth);

                Assert.AreEqual(
                    Visibility.Collapsed,
                    status.Visibility);
            }
            finally
            {
                visitor.Close();
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                sensorDirectory,
                originalDirectory);

            Directory.Delete(root, recursive: true);
        }
    }

    private static void WriteSnapshot(
        string root,
        string habitatId,
        int width)
    {
        string directory = Directory
            .CreateDirectory(Path.Combine(root, habitatId))
            .FullName;

        var bitmap = BitmapSource.Create(
            width,
            1,
            96,
            96,
            PixelFormats.Gray8,
            null,
            new byte[width],
            width);

        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = File.Create(
            Path.Combine(directory, "camera.png"));

        encoder.Save(stream);
    }

    [STATestMethod]
    public void FeedingShowsEligibilityAndCooldownForTheSelectedHabitat()
    {
        string root = Directory
            .CreateTempSubdirectory("aquaguard-visitor-")
            .FullName;

        try
        {
            var logger = new DataLogger(
                Path.Combine(root, "history.db"));

            var clock = new FeedingClock();

            var kelp = new Habitat("kelp", "Kelp");
            var reef = new Habitat("reef", "Reef");

            var reefFeeder = new FoodDispenser(
                "food", "reef", "Feeder", clock)
            {
                Logger = logger
            };

            var kelpFeeder = new FoodDispenser(
                "food", "kelp", "Feeder", clock)
            {
                Logger = logger
            };

            // Explicitly establish the initial dispenser states.
            reefFeeder.SetEnabled(false);
            kelpFeeder.SetEnabled(false);

            reef.AddEquipment(reefFeeder);
            kelp.AddEquipment(kelpFeeder);

            const string code = "visitor-test";

            var auth = new AuthenticationService(
                Convert.ToHexString(
                    SHA256.HashData(
                        Encoding.UTF8.GetBytes(code))));

            var hub = new Hub(
                auth,
                new DataTransitBus(),
                [kelp, reef]);

            // Staff enables feeding for Reef only.
            Assert.IsTrue(auth.TrySignIn(code));

            hub.SetEquipmentPower("reef", "food", true);

            auth.TrySignIn(null);

            var visitor = new VisitorWindow(hub, () => { });

            try
            {
                var habitat = (ComboBox)
                    visitor.FindName("HabitatSelection");

                var feed = (Button)
                    visitor.FindName("FeedButton");

                var status = (TextBlock)
                    visitor.FindName("FeedingStatus");

                var availability = (TextBlock)
                    visitor.FindName("FeedingAvailabilityText");

                var explorerPage = (FrameworkElement)
                    visitor.FindName("ExplorerPage");

                var cameraPage = (FrameworkElement)
                    visitor.FindName("CameraPage");

                var cameraNav = (Button)
                    visitor.FindName("CameraNav");

                var explorerNav = (Button)
                    visitor.FindName("ExplorerNav");

                var cooldownProgress = (ProgressBar)
                    visitor.FindName("CooldownProgress");

                // Verify the initial Visitor Mode screen.
                Assert.AreEqual(
                    Visibility.Visible,
                    explorerPage.Visibility);

                Assert.AreEqual(
                    Visibility.Collapsed,
                    cameraPage.Visibility);

                // Navigate to Camera & Feeding.
                habitat.SelectedItem = kelp;

                cameraNav.RaiseEvent(
                    new RoutedEventArgs(Button.ClickEvent));

                Assert.AreEqual(
                    Visibility.Visible,
                    cameraPage.Visibility);

                Assert.AreEqual(
                    Visibility.Collapsed,
                    explorerPage.Visibility);

                // Kelp remains disabled.
                Assert.IsFalse(feed.IsEnabled);

                Assert.AreEqual(
                    "Temporarily unavailable",
                    availability.Text);

                // Reef has been enabled by staff.
                habitat.SelectedItem = reef;

                Assert.IsTrue(feed.IsEnabled);

                Assert.AreEqual(
                    "Available",
                    availability.Text);

                // Perform an eligible simulated feeding.
                feed.RaiseEvent(
                    new RoutedEventArgs(Button.ClickEvent));

                Assert.AreEqual(
                    "One simulated portion dispensed.",
                    status.Text);

                Assert.IsFalse(feed.IsEnabled);

                Assert.AreEqual(
                    Visibility.Visible,
                    cooldownProgress.Visibility);

                // Verify feeding was recorded for Reef only.
                Assert.HasCount(
                    1,
                    logger.ReadFeedings(
                        "reef",
                        "food",
                        clock.Now.AddDays(-1)));

                Assert.HasCount(
                    0,
                    logger.ReadFeedings(
                        "kelp",
                        "food",
                        clock.Now.AddDays(-1)));

                // Feeding must remain unavailable just before
                // the eight-second cooldown boundary.
                clock.Now += TimeSpan.FromSeconds(8)
                    - TimeSpan.FromTicks(1);

                habitat.SelectedItem = kelp;
                habitat.SelectedItem = reef;

                Assert.IsFalse(feed.IsEnabled);
                Assert.IsFalse(hub.CanFeed("reef"));

                // Feeding becomes available at eight seconds.
                clock.Now += TimeSpan.FromTicks(1);

                habitat.SelectedItem = kelp;
                habitat.SelectedItem = reef;

                Assert.IsTrue(feed.IsEnabled);
                Assert.IsTrue(hub.CanFeed("reef"));

                Assert.AreEqual(
                    "Available",
                    availability.Text);

                Assert.AreEqual(
                    Visibility.Collapsed,
                    cooldownProgress.Visibility);

                // Verify navigation back to Habitat Explorer.
                explorerNav.RaiseEvent(
                    new RoutedEventArgs(Button.ClickEvent));

                Assert.AreEqual(
                    Visibility.Visible,
                    explorerPage.Visibility);

                Assert.AreEqual(
                    Visibility.Collapsed,
                    cameraPage.Visibility);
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
        public DateTimeOffset Now { get; set; } =
            DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
