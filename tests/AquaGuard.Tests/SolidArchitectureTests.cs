using System.Security.Cryptography;
using System.Text;
using AquaGuard.Core;
using AquaGuard.Data;
using AquaGuard.Devices;
using AquaGuard.Devices.Equipment;
using AquaGuard.Devices.Sensors;
using AquaGuard.Models;

namespace AquaGuard.Tests;

[TestClass]
public sealed class SolidArchitectureTests
{
    private static AuthenticationService Staff()
    {
        var auth = new AuthenticationService(
            Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes("test-code"))));

        Assert.IsTrue(auth.TrySignIn("test-code"));
        return auth;
    }

    private sealed class Light(string id, string habitat)
        : DeviceBase(id, habitat, "Light"), IPowerControllable
    {
        public bool IsOn { get; private set; }
        public void TurnOn() => IsOn = true;
        public void TurnOff() => IsOn = false;
    }

    private sealed class FixedProvider : IDataProvider
    {
        public string? ReadNextRecord() => "24.5";
    }

    private sealed record TestSensor(
        string DeviceId,
        string HabitatId,
        string Name) : IDevice;

    private sealed class RecordingEquipmentHistory : IEquipmentHistory
    {
        public List<(string Setting, string Value)> Changes { get; } = new();

        public void LogEquipmentSetting(
            string habitatId, string deviceId, string setting, string value)
        {
            Changes.Add((setting, value));
        }
    }

    [TestMethod]
    public void NewPowerDeviceWorksWithoutChangingCoreServices()
    {
        var habitat = new Habitat("reef", "Reef");
        var light = new Light("light", "reef");

        habitat.AddEquipment(light);

        var hub = new Hub(Staff(), new DataTransitBus(), [habitat]);

        hub.SetEquipmentPower("reef", "light", true);

        Assert.IsTrue(light.IsOn);
        Assert.IsTrue(hub.GetEquipmentStatus("reef", "light").IsOn == true);

        hub.SetEquipmentPower("reef", "light", false);

        Assert.IsFalse(light.IsOn);
    }

    [TestMethod]
    public void SensorCanReadFromAnAlternativeProvider()
    {
        var sensor = new TemperatureSensor(
            "temperature", "reef", "Temperature", new FixedProvider());

        sensor.ReadNextReading();

        Assert.AreEqual(24.5, sensor.CurrentTemperature);
    }

    [TestMethod]
    public void EquipmentServiceAcceptsAnAlternativeHistoryStore()
    {
        var habitat = new Habitat("reef", "Reef");
        var pump = new CirculationPump("pump", "reef", "Pump");
        var history = new RecordingEquipmentHistory();

        habitat.AddEquipment(pump);

        var controls = new EquipmentControlService(Staff(), history);

        controls.SetPower(habitat, "pump", true);

        Assert.IsTrue(pump.IsOn);
        Assert.HasCount(1, history.Changes);
        Assert.AreEqual(("power", "On"), history.Changes[0]);
    }

    [TestMethod]
    public void SensorEndpointOnlyImplementsQueryCapability()
    {
        IDeviceEndpoint endpoint = new SensorEndpoint(
            new DeviceAddress("reef", "temperature"), () => 25, "C");

        Assert.IsTrue(endpoint is IQueryEndpoint);
        Assert.IsFalse(endpoint is ICommandEndpoint);
    }

    [TestMethod]
    public void FailedSensorDoesNotInterruptOtherReadings()
    {
        var habitat = new Habitat("reef", "Reef");
        habitat.AddSensor(new TestSensor("bad", "reef", "Bad"));
        habitat.AddSensor(new TestSensor("good", "reef", "Good"));

        var hub = new Hub(
            new AuthenticationService(null), new DataTransitBus(), [habitat]);

        hub.RegisterSensorInput("reef", "bad",
            () => throw new InvalidOperationException("Source failed"));

        hub.RegisterSensorInput("reef", "good", () => 26);

        var readings = hub.PollHabitatSensors();

        Assert.HasCount(2, readings);
        Assert.IsNull(readings.Single(r => r.DeviceId == "bad").Value);
        Assert.AreEqual(26.0,
            readings.Single(r => r.DeviceId == "good").Value);
    }

    [TestMethod]
    public void FailedObserverDoesNotInvalidateSuccessfulCommand()
    {
        var habitat = new Habitat("reef", "Reef");
        var pump = new CirculationPump("pump", "reef", "Pump");
        habitat.AddEquipment(pump);

        var bus = new DataTransitBus();
        var hub = new Hub(Staff(), bus, [habitat]);
        int responses = 0;
        int legacyMessages = 0;

        bus.ResponseReceived += _ =>
            throw new InvalidOperationException("Observer failed");

        bus.ResponseReceived += _ => responses++;

        bus.TelemetryReceived += _ =>
            throw new InvalidOperationException("Legacy observer failed");

        bus.TelemetryReceived += _ => legacyMessages++;

        hub.SetEquipmentPower("reef", "pump", true);

        Assert.IsTrue(pump.IsOn);
        Assert.AreEqual(1, responses);
        Assert.AreEqual(1, legacyMessages);
    }

    [TestMethod]
    public void SensorAndEquipmentCannotShareAnAddress()
    {
        var habitat = new Habitat("reef", "Reef");
        habitat.AddSensor(new TestSensor("same", "reef", "Sensor"));

        Assert.ThrowsExactly<ArgumentException>(() =>
            habitat.AddEquipment(
                new CirculationPump("same", "reef", "Pump")));

        var other = new Habitat("other", "Other");
        other.AddEquipment(
            new CirculationPump("same", "other", "Pump"));

        Assert.ThrowsExactly<ArgumentException>(() =>
            other.AddSensor(new TestSensor("same", "other", "Sensor")));
    }

    [TestMethod]
    public void FailedHabitatRegistrationRollsBackNewEndpoints()
    {
        var bus = new DataTransitBus();
        var hub = new Hub(
            new AuthenticationService(null), bus, []);

        var occupied = new DeviceAddress("reef", "occupied");

        bus.RegisterEndpoint(new SensorEndpoint(occupied, () => 25, null));

        var habitat = new Habitat("reef", "Reef");
        habitat.AddEquipment(
            new CirculationPump("first", "reef", "First"));

        habitat.AddEquipment(
            new CirculationPump("occupied", "reef", "Occupied"));

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            hub.RegisterHabitat(habitat));

        Assert.HasCount(0, hub.Habitats);
        Assert.IsTrue(bus.HasEndpoint(occupied));
        Assert.IsFalse(bus.HasEndpoint(new DeviceAddress("reef", "first")));
        Assert.AreEqual(1, bus.RegisteredEndpointCount);
    }
}
