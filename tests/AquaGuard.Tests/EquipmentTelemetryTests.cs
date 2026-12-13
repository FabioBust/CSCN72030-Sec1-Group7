
using System.Security.Cryptography;
using System.Text;
using AquaGuard.Core;
using AquaGuard.Devices.Equipment;
using AquaGuard.Models;

namespace AquaGuard.Tests;

[TestClass]
public sealed class EquipmentTelemetryTests
{
    private static AuthenticationService CreateAuthentication()
    {
        return new AuthenticationService(
            Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes("test-code"))));
    }

    [TestMethod]
    public void EquipmentStatusIsRetrievedThroughBus()
    {
        var auth = CreateAuthentication();
        Assert.IsTrue(auth.TrySignIn("test-code"));

        var habitat = new Habitat("reef", "Reef");

        var pump = new CirculationPump(
            "pump", "reef", "Pump");

        pump.TurnOn();
        pump.SetSpeed(45);

        habitat.AddEquipment(pump);

        var bus = new DataTransitBus();
        var hub = new Hub(auth, bus, [habitat]);

        var responses = new List<IDeviceResponse>();

        bus.ResponseReceived += responses.Add;

        var status = hub.GetEquipmentStatus(
            "reef", "pump");

        Assert.AreEqual(
            new DeviceAddress("reef", "pump"),
            status.Address);

        Assert.IsTrue(status.IsOn == true);
        Assert.AreEqual(45, status.Percentage);
        Assert.HasCount(1, responses);
        Assert.AreSame(status, responses[0]);
    }

    [TestMethod]
    public void PollingReturnsAllFiveEquipmentStatuses()
    {
        var auth = CreateAuthentication();
        Assert.IsTrue(auth.TrySignIn("test-code"));

        var habitat = new Habitat("reef", "Reef");

        var pump = new CirculationPump(
            "pump", "reef", "Pump");

        var filter = new FilterSystem(
            "filter", "reef", "Filter");

        var aerator = new Aerator(
            "aerator", "reef", "Aerator");

        var heater = new HeaterChiller(
            "heater", "reef", "Heater");

        var feeder = new FoodDispenser(
            "feeder", "reef", "Feeder");

        pump.TurnOn();
        pump.SetSpeed(40);

        filter.TurnOn();

        aerator.SetOutput(60);

        heater.SetTargetTemperature(25.5m);

        feeder.SetEnabled(false);

        habitat.AddEquipment(pump);
        habitat.AddEquipment(filter);
        habitat.AddEquipment(aerator);
        habitat.AddEquipment(heater);
        habitat.AddEquipment(feeder);

        var bus = new DataTransitBus();
        var hub = new Hub(auth, bus, [habitat]);

        var responses = new List<IDeviceResponse>();

        bus.ResponseReceived += responses.Add;

        var statuses = hub.PollEquipmentStatuses("reef")
            .ToDictionary(
                status => status.Address.DeviceId);

        Assert.HasCount(5, statuses);
        Assert.HasCount(5, responses);

        Assert.IsTrue(statuses["pump"].IsOn == true);
        Assert.AreEqual(40, statuses["pump"].Percentage);

        Assert.IsTrue(statuses["filter"].IsOn == true);

        Assert.IsTrue(statuses["aerator"].IsOn == true);
        Assert.AreEqual(
            60,
            statuses["aerator"].Percentage);

        Assert.AreEqual(
            25.5m,
            statuses["heater"].TargetTemperature);

        Assert.IsTrue(
            statuses["feeder"].IsEnabled == false);
    }

    [TestMethod]
    public void EquipmentStatusReflectsLatestCommand()
    {
        var auth = CreateAuthentication();
        Assert.IsTrue(auth.TrySignIn("test-code"));

        var habitat = new Habitat("reef", "Reef");

        habitat.AddEquipment(
            new CirculationPump(
                "pump", "reef", "Pump"));

        var bus = new DataTransitBus();
        var hub = new Hub(auth, bus, [habitat]);

        var initial = hub.GetEquipmentStatus(
            "reef", "pump");

        Assert.IsTrue(initial.IsOn == false);
        Assert.AreEqual(0, initial.Percentage);

        hub.SetEquipmentPower(
            "reef", "pump", true);

        hub.SetEquipmentPercentage(
            "reef", "pump", 75);

        var updated = hub.GetEquipmentStatus(
            "reef", "pump");

        Assert.IsTrue(updated.IsOn == true);
        Assert.AreEqual(75, updated.Percentage);
    }

    [TestMethod]
    public void EquipmentTelemetryIsIsolatedByHabitat()
    {
        var auth = CreateAuthentication();
        Assert.IsTrue(auth.TrySignIn("test-code"));

        var reef = new Habitat("reef", "Reef");

        var freshwater = new Habitat(
            "freshwater", "Freshwater");

        var reefPump = new CirculationPump(
            "pump", "reef", "Pump");

        var freshwaterPump = new CirculationPump(
            "pump", "freshwater", "Pump");

        reefPump.SetSpeed(80);
        freshwaterPump.SetSpeed(25);

        reef.AddEquipment(reefPump);
        freshwater.AddEquipment(freshwaterPump);

        var hub = new Hub(
            auth,
            new DataTransitBus(),
            [reef, freshwater]);

        var reefStatus = hub.GetEquipmentStatus(
            "reef", "pump");

        var freshwaterStatus = hub.GetEquipmentStatus(
            "freshwater", "pump");

        Assert.AreEqual(80, reefStatus.Percentage);
        Assert.AreEqual(25, freshwaterStatus.Percentage);
    }

    [TestMethod]
    public void UnauthorizedEquipmentStatusRequestIsRejected()
    {
        var auth = CreateAuthentication();

        var habitat = new Habitat("reef", "Reef");

        habitat.AddEquipment(
            new CirculationPump(
                "pump", "reef", "Pump"));

        var bus = new DataTransitBus();
        var hub = new Hub(auth, bus, [habitat]);

        int published = 0;

        bus.ResponseReceived += _ => published++;

        Assert.ThrowsExactly<UnauthorizedAccessException>(
            () => hub.GetEquipmentStatus(
                "reef", "pump"));

        Assert.ThrowsExactly<UnauthorizedAccessException>(
            () => hub.PollEquipmentStatuses("reef"));

        Assert.AreEqual(0, published);
    }

    [TestMethod]
    public void UnknownEquipmentStatusRequestIsRejected()
    {
        var auth = CreateAuthentication();
        Assert.IsTrue(auth.TrySignIn("test-code"));

        var habitat = new Habitat("reef", "Reef");

        var hub = new Hub(
            auth,
            new DataTransitBus(),
            [habitat]);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => hub.GetEquipmentStatus(
                "reef", "unknown"));
    }

    [TestMethod]
    public void EquipmentStatusContainsUtcTimestamp()
    {
        var auth = CreateAuthentication();
        Assert.IsTrue(auth.TrySignIn("test-code"));

        var habitat = new Habitat("reef", "Reef");

        habitat.AddEquipment(
            new FilterSystem(
                "filter", "reef", "Filter"));

        var hub = new Hub(
            auth,
            new DataTransitBus(),
            [habitat]);

        var before = DateTimeOffset.UtcNow;

        var status = hub.GetEquipmentStatus(
            "reef", "filter");

        var after = DateTimeOffset.UtcNow;

        Assert.AreEqual(
            TimeSpan.Zero,
            status.Timestamp.Offset);

        Assert.IsTrue(status.Timestamp >= before);
        Assert.IsTrue(status.Timestamp <= after);
    }
}
