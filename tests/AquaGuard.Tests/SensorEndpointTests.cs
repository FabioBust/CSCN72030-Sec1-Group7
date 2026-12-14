
using AquaGuard.Core;
using AquaGuard.Devices;
using AquaGuard.Models;

namespace AquaGuard.Tests;

[TestClass]
public sealed class SensorEndpointTests
{
    [TestMethod]
    public void SensorQueryReturnsReadingThroughBus()
    {
        var bus = new DataTransitBus();

        var address = new DeviceAddress(
            "reef",
            "temperature");

        bus.RegisterEndpoint(
            new SensorEndpoint(
                address,
                () => 25.5,
                "°C"));

        var response =
            bus.SendQuery<SensorReadingResponse>(
                new SensorReadingRequest(address));

        Assert.AreEqual(address, response.Address);
        Assert.AreEqual(25.5, response.Value);
        Assert.AreEqual("°C", response.Unit);
        Assert.AreEqual(
            TimeSpan.Zero,
            response.Timestamp.Offset);
    }

    [TestMethod]
    public void SensorEndpointReportsUnavailableReading()
    {
        var bus = new DataTransitBus();

        var address = new DeviceAddress(
            "reef",
            "oxygen");

        bus.RegisterEndpoint(
            new SensorEndpoint(
                address,
                () => null,
                "mg/L"));

        var response =
            bus.SendQuery<SensorReadingResponse>(
                new SensorReadingRequest(address));

        Assert.IsNull(response.Value);
    }

    [TestMethod]
    public void NonFiniteReadingIsReportedAsUnavailable()
    {
        var bus = new DataTransitBus();

        var address = new DeviceAddress(
            "reef",
            "temperature");

        bus.RegisterEndpoint(
            new SensorEndpoint(
                address,
                () => double.NaN,
                "°C"));

        var response =
            bus.SendQuery<SensorReadingResponse>(
                new SensorReadingRequest(address));

        Assert.IsNull(response.Value);
    }

    [TestMethod]
    public void SensorRejectsEquipmentCommands()
    {
        var bus = new DataTransitBus();

        var address = new DeviceAddress(
            "reef",
            "temperature");

        bus.RegisterEndpoint(
            new SensorEndpoint(
                address,
                () => 25,
                "°C"));

        Assert.ThrowsExactly<InvalidOperationException>(
            () => bus.SendCommand(
                new EquipmentPowerCommand(
                    address,
                    true)));
    }

    [TestMethod]
    public void SensorsInDifferentHabitatsRemainIndependent()
    {
        var bus = new DataTransitBus();

        var reef = new DeviceAddress(
            "reef",
            "temperature");

        var freshwater = new DeviceAddress(
            "freshwater",
            "temperature");

        bus.RegisterEndpoint(
            new SensorEndpoint(
                reef,
                () => 27,
                "°C"));

        bus.RegisterEndpoint(
            new SensorEndpoint(
                freshwater,
                () => 22,
                "°C"));

        var reefReading =
            bus.SendQuery<SensorReadingResponse>(
                new SensorReadingRequest(reef));

        var freshwaterReading =
            bus.SendQuery<SensorReadingResponse>(
                new SensorReadingRequest(freshwater));

        Assert.AreEqual(27.0, reefReading.Value);
        Assert.AreEqual(22.0, freshwaterReading.Value);
    }

    [TestMethod]
    public void HubRegistersSensorEndpointWithBus()
    {
        var bus = new DataTransitBus();

        var habitat = new Habitat(
            "reef",
            "Reef");

        habitat.AddSensor(
            new TestSensor(
                "temperature",
                "reef",
                "Temperature"));

        var hub = new Hub(
            new AuthenticationService(null),
            bus,
            [habitat]);

        hub.RegisterSensorInput(
            "reef",
            "temperature",
            () => 26);

        Assert.IsTrue(
            bus.HasEndpoint(
                new DeviceAddress(
                    "reef",
                    "temperature")));
    }

    [TestMethod]
    public void HubPollingReceivesSensorResponseThroughBus()
    {
        var bus = new DataTransitBus();

        var habitat = new Habitat(
            "reef",
            "Reef");

        habitat.AddSensor(
            new TestSensor(
                "temperature",
                "reef",
                "Temperature"));

        var hub = new Hub(
            new AuthenticationService(null),
            bus,
            [habitat]);

        hub.RegisterSensorInput(
            "reef",
            "temperature",
            () => 26.5,
            "°C");

        var responses = new List<IDeviceResponse>();

        bus.ResponseReceived += responses.Add;

        var readings = hub.PollHabitatSensors();

        Assert.HasCount(1, readings);
        Assert.HasCount(1, responses);

        Assert.IsInstanceOfType<SensorReadingResponse>(
            responses[0]);

        var response =
            (SensorReadingResponse)responses[0];

        Assert.AreEqual(26.5, response.Value);
        Assert.AreEqual(26.5, readings[0].Value);
        Assert.AreEqual("°C", response.Unit);
    }

    private sealed record TestSensor(
        string DeviceId,
        string HabitatId,
        string Name) : IDevice;
}
