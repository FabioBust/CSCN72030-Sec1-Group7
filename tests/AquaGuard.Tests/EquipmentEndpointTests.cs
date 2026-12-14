
using System.Security.Cryptography;
using System.Text;
using AquaGuard.Core;
using AquaGuard.Devices.Equipment;
using AquaGuard.Models;

namespace AquaGuard.Tests;

[TestClass]
public sealed class EquipmentEndpointTests
{
    private static AuthenticationService CreateAuthentication()
    {
        return new AuthenticationService(
            Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes("test-code"))));
    }

    [TestMethod]
    public void HubRegistersEquipmentEndpoints()
    {
        var habitat = new Habitat("reef", "Reef");

        habitat.AddEquipment(
            new CirculationPump(
                "pump", "reef", "Pump"));

        habitat.AddEquipment(
            new FilterSystem(
                "filter", "reef", "Filter"));

        var bus = new DataTransitBus();

        var hub = new Hub(
            CreateAuthentication(),
            bus,
            [habitat]);

        Assert.IsTrue(bus.HasEndpoint(
            new DeviceAddress("reef", "pump")));

        Assert.IsTrue(bus.HasEndpoint(
            new DeviceAddress("reef", "filter")));

        Assert.AreEqual(
            2,
            bus.RegisteredEndpointCount);
    }

    [TestMethod]
    public void PowerCommandReturnsEquipmentStatus()
    {
        var auth = CreateAuthentication();

        Assert.IsTrue(auth.TrySignIn("test-code"));

        var habitat = new Habitat("reef", "Reef");

        var pump = new CirculationPump(
            "pump", "reef", "Pump");

        habitat.AddEquipment(pump);

        var bus = new DataTransitBus();

        var hub = new Hub(auth, bus, [habitat]);

        var responses = new List<IDeviceResponse>();

        bus.ResponseReceived += responses.Add;

        hub.SetEquipmentPower(
            "reef", "pump", true);

        Assert.IsTrue(pump.IsOn);
        Assert.HasCount(1, responses);

        Assert.IsInstanceOfType<EquipmentStatusResponse>(
            responses[0]);

        var status =
            (EquipmentStatusResponse)responses[0];

        Assert.AreEqual(true, status.IsOn);

        Assert.AreEqual(
            new DeviceAddress("reef", "pump"),
            status.Address);
    }

    [TestMethod]
    public void PercentageCommandRoutesToCorrectHabitat()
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

        reef.AddEquipment(reefPump);
        freshwater.AddEquipment(freshwaterPump);

        var bus = new DataTransitBus();

        var hub = new Hub(
            auth,
            bus,
            [reef, freshwater]);

        hub.SetEquipmentPercentage(
            "reef", "pump", 60);

        Assert.AreEqual(
            60,
            reefPump.SpeedPercentage);

        Assert.AreEqual(
            0,
            freshwaterPump.SpeedPercentage);
    }

    [TestMethod]
    public void HeaterCommandRoutesThroughBus()
    {
        var auth = CreateAuthentication();

        Assert.IsTrue(auth.TrySignIn("test-code"));

        var habitat = new Habitat("reef", "Reef");

        var heater = new HeaterChiller(
            "heater", "reef", "Heater");

        habitat.AddEquipment(heater);

        var bus = new DataTransitBus();

        var hub = new Hub(auth, bus, [habitat]);

        IDeviceResponse? response = null;

        bus.ResponseReceived += message =>
            response = message;

        hub.SetHeaterTarget(
            "reef", "heater", 24.5m);

        Assert.AreEqual(
            24.5m,
            heater.TargetTemperature);

        Assert.IsInstanceOfType<EquipmentStatusResponse>(
            response);

        Assert.AreEqual(
            24.5m,
            ((EquipmentStatusResponse)response!)
                .TargetTemperature);
    }

    [TestMethod]
    public void UnauthorizedDirectBusCommandIsRejected()
    {
        var auth = CreateAuthentication();

        var habitat = new Habitat("reef", "Reef");

        var pump = new CirculationPump(
            "pump", "reef", "Pump");

        habitat.AddEquipment(pump);

        var bus = new DataTransitBus();

        var hub = new Hub(auth, bus, [habitat]);

        int published = 0;

        bus.ResponseReceived += _ => published++;

        Assert.ThrowsExactly<UnauthorizedAccessException>(
            () => bus.SendCommand(
                new EquipmentPowerCommand(
                    new DeviceAddress("reef", "pump"),
                    true)));

        Assert.IsFalse(pump.IsOn);
        Assert.AreEqual(0, published);
    }

    [TestMethod]
    public void InvalidCommandDoesNotChangeEquipment()
    {
        var auth = CreateAuthentication();

        Assert.IsTrue(auth.TrySignIn("test-code"));

        var habitat = new Habitat("reef", "Reef");

        var pump = new CirculationPump(
            "pump", "reef", "Pump");

        pump.SetSpeed(40);

        habitat.AddEquipment(pump);

        var bus = new DataTransitBus();

        var hub = new Hub(auth, bus, [habitat]);

        int published = 0;

        bus.ResponseReceived += _ => published++;

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => hub.SetEquipmentPercentage(
                "reef", "pump", 150));

        Assert.AreEqual(40, pump.SpeedPercentage);
        Assert.AreEqual(0, published);
    }
}
