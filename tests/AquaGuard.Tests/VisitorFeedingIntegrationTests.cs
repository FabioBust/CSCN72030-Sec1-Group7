
using System.IO;
using AquaGuard.Core;
using AquaGuard.Data;
using AquaGuard.Devices.Equipment;

namespace AquaGuard.Tests;

[TestClass]
public sealed class VisitorFeedingIntegrationTests
{
    [TestMethod]
    [DataRow(19, true)]
    [DataRow(20, false)]
    public void ExactDailyPortionLimitUsesPersistedHistory(
        int count,
        bool allowed)
    {
        string folder = Directory
            .CreateTempSubdirectory()
            .FullName;

        try
        {
            var clock = new FeedingClock();

            var logger = new DataLogger(
                Path.Combine(folder, "history.db"));

            for (int i = 0; i < count; i++)
            {
                logger.LogFeeding(
                    "reef",
                    "food",
                    clock.Now.AddHours(-3).AddMinutes(-i));
            }

            var habitat = new Habitat("reef", "Reef");

            var dispenser = new FoodDispenser(
                "food",
                "reef",
                "Feeder",
                clock)
            {
                Logger = logger
            };

            dispenser.SetEnabled(true);

            habitat.AddEquipment(dispenser);

            var hub = new Hub(
                new AuthenticationService(null),
                new DataTransitBus(),
                [habitat]);

            Assert.AreEqual(
                allowed,
                hub.CanFeed("reef"));

            Assert.AreEqual(
                allowed,
                hub.RequestVisitorFeeding("reef", 2m));

            Assert.HasCount(
                count + (allowed ? 1 : 0),
                new DataLogger(
                    Path.Combine(folder, "history.db"))
                    .ReadFeedings(
                        "reef",
                        "food",
                        clock.Now.AddDays(-1)));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void HubRoutesDonationAndAppliesExactCooldownWithoutConsumingRejectedRequests()
    {
        var clock = new FeedingClock();

        var habitat = new Habitat("reef", "Reef");

        var dispenser = new FoodDispenser(
            "food",
            "reef",
            "Feeder",
            clock);

        habitat.AddEquipment(dispenser);

        var hub = new Hub(
            new AuthenticationService(null),
            new DataTransitBus(),
            [habitat]);

        // Verify the new default dispenser state.
        Assert.IsTrue(dispenser.IsEnabled);

        // Disabled dispensers must reject feeding requests.
        dispenser.SetEnabled(false);

        Assert.IsFalse(hub.CanFeed("reef"));

        Assert.IsFalse(
            hub.RequestVisitorFeeding("reef", 2m));

        // Enable the dispenser.
        dispenser.SetEnabled(true);

        Assert.IsTrue(hub.CanFeed("reef"));

        // Reject incorrect donation amounts.
        Assert.IsFalse(
            hub.RequestVisitorFeeding("reef", 1.99m));

        Assert.IsFalse(
            hub.RequestVisitorFeeding("reef", 2.01m));

        // Accept a valid simulated donation.
        Assert.IsTrue(
            hub.RequestVisitorFeeding("reef", 2m));

        // Reject an immediate repeat.
        Assert.IsFalse(hub.CanFeed("reef"));

        Assert.IsFalse(
            hub.RequestVisitorFeeding("reef", 2m));

        // Reject feeding one tick before eight seconds.
        clock.Now = clock.Now
            .AddSeconds(8)
            .AddTicks(-1);

        Assert.IsFalse(hub.CanFeed("reef"));

        Assert.IsFalse(
            hub.RequestVisitorFeeding("reef", 2m));

        // Accept feeding at exactly eight seconds.
        clock.Now = clock.Now.AddTicks(1);

        Assert.IsTrue(hub.CanFeed("reef"));

        Assert.IsTrue(
            hub.RequestVisitorFeeding("reef", 2m));
    }

    private sealed class FeedingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } =
            new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
