
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using AquaGuard.Core;
using AquaGuard.Data;
using AquaGuard.Devices.Equipment;

namespace AquaGuard.Tests;

[TestClass]
public sealed class VisitorDashboardIntegrationTests
{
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
