using System.Security.Cryptography;
using System.Text;
using AquaGuard.Core;
using AquaGuard.Devices.Equipment;
using AquaGuard.Models;

namespace AquaGuard.Tests;

[TestClass]
public sealed class FeedingBusTests
{
    private static AuthenticationService CreateAuth()
    {
        return new AuthenticationService(
            Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes("test-code"))));
    }

    private static Habitat CreateHabitat(string habitatId)
    {
        var habitat = new Habitat(
            habitatId,
            habitatId);

        habitat.AddEquipment(
            new FoodDispenser(
                "feeder",
                habitatId,
                "Food dispenser"));

        return habitat;
    }

    [TestMethod]
    public void FeedingEligibilityIsQueriedThroughBus()
    {
        var bus = new DataTransitBus();

        var hub = new Hub(
            CreateAuth(),
            bus,
            [CreateHabitat("reef")]);

        var responses = new List<IDeviceResponse>();

        bus.ResponseReceived += responses.Add;

        Assert.IsTrue(hub.CanFeed("reef"));

        Assert.HasCount(1, responses);

        Assert.IsInstanceOfType<FeedingEligibilityResponse>(
            responses[0]);

        var result =
            (FeedingEligibilityResponse)responses[0];

        Assert.AreEqual(
            new DeviceAddress("reef", "feeder"),
            result.Address);

        Assert.IsTrue(result.CanFeed);
    }

    [TestMethod]
    public void VisitorFeedingUsesTypedCommand()
    {
        var bus = new DataTransitBus();

        var hub = new Hub(
            CreateAuth(),
            bus,
            [CreateHabitat("reef")]);

        var responses = new List<IDeviceResponse>();

        bus.ResponseReceived += responses.Add;

        Assert.IsTrue(
            hub.RequestVisitorFeeding("reef", 2m));

        Assert.HasCount(1, responses);

        Assert.IsInstanceOfType<FeedingResult>(
            responses[0]);

        var result = (FeedingResult)responses[0];

        Assert.AreEqual(
            new DeviceAddress("reef", "feeder"),
            result.Address);

        Assert.IsTrue(result.Accepted);

        Assert.AreEqual(
            TimeSpan.Zero,
            result.Timestamp.Offset);
    }

    [TestMethod]
    public void InvalidDonationIsRejectedThroughBus()
    {
        var bus = new DataTransitBus();

        var hub = new Hub(
            CreateAuth(),
            bus,
            [CreateHabitat("reef")]);

        var responses = new List<IDeviceResponse>();

        bus.ResponseReceived += responses.Add;

        Assert.IsFalse(
            hub.RequestVisitorFeeding("reef", 1m));

        Assert.HasCount(1, responses);

        var result = (FeedingResult)responses[0];

        Assert.IsFalse(result.Accepted);

        Assert.IsTrue(hub.CanFeed("reef"));
    }

    [TestMethod]
    public void FeedingCooldownIsPreserved()
    {
        var hub = new Hub(
            CreateAuth(),
            new DataTransitBus(),
            [CreateHabitat("reef")]);

        Assert.IsTrue(
            hub.RequestVisitorFeeding("reef", 2m));

        Assert.IsFalse(hub.CanFeed("reef"));

        Assert.IsFalse(
            hub.RequestVisitorFeeding("reef", 2m));
    }

    [TestMethod]
    public void FeedingCommandsAreIsolatedByHabitat()
    {
        var hub = new Hub(
            CreateAuth(),
            new DataTransitBus(),
            [
                CreateHabitat("reef"),
                CreateHabitat("freshwater")
            ]);

        Assert.IsTrue(
            hub.RequestVisitorFeeding("reef", 2m));

        Assert.IsFalse(hub.CanFeed("reef"));

        Assert.IsTrue(hub.CanFeed("freshwater"));

        Assert.IsTrue(
            hub.RequestVisitorFeeding(
                "freshwater",
                2m));
    }

    [TestMethod]
    public void DisabledDispenserRejectsVisitorFeeding()
    {
        var auth = CreateAuth();

        var hub = new Hub(
            auth,
            new DataTransitBus(),
            [CreateHabitat("reef")]);

        Assert.IsTrue(auth.TrySignIn("test-code"));

        hub.SetEquipmentPower(
            "reef",
            "feeder",
            false);

        Assert.IsFalse(hub.CanFeed("reef"));

        Assert.IsFalse(
            hub.RequestVisitorFeeding("reef", 2m));
    }

    [TestMethod]
    public void MissingDispenserReturnsFalse()
    {
        var hub = new Hub(
            CreateAuth(),
            new DataTransitBus(),
            [new Habitat("reef", "Reef")]);

        Assert.IsFalse(hub.CanFeed("reef"));

        Assert.IsFalse(
            hub.RequestVisitorFeeding("reef", 2m));
    }

    [TestMethod]
    public void FeedingCommandCannotTargetPump()
    {
        var habitat = new Habitat("reef", "Reef");

        habitat.AddEquipment(
            new CirculationPump(
                "pump",
                "reef",
                "Pump"));

        var bus = new DataTransitBus();

        var hub = new Hub(
            CreateAuth(),
            bus,
            [habitat]);

        var address = new DeviceAddress(
            "reef",
            "pump");

        Assert.ThrowsExactly<InvalidOperationException>(
            () => bus.SendCommand(
                new FeedingCommand(address, 2m)));

        Assert.ThrowsExactly<InvalidOperationException>(
            () => bus.SendQuery<FeedingEligibilityResponse>(
                new FeedingEligibilityRequest(address)));
    }

    [TestMethod]
    public void VisitorCannotUseStaffEquipmentCommands()
    {
        var bus = new DataTransitBus();

        var hub = new Hub(
            CreateAuth(),
            bus,
            [CreateHabitat("reef")]);

        var address = new DeviceAddress(
            "reef",
            "feeder");

        Assert.ThrowsExactly<UnauthorizedAccessException>(
            () => bus.SendCommand(
                new EquipmentPowerCommand(
                    address,
                    false)));
    }
}