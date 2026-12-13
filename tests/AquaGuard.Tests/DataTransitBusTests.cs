
using AquaGuard.Core;
using AquaGuard.Models;

namespace AquaGuard.Tests;

[TestClass]
public sealed class DataTransitBusTests
{
    private sealed class TestEndpoint(
        DeviceAddress address) : ICommandEndpoint, IQueryEndpoint
    {
        public DeviceAddress Address { get; } = address;

        public bool IsOn { get; private set; }

        public int CommandCount { get; private set; }

        public IDeviceResponse HandleCommand(
            IDeviceCommand command)
        {
            if (command is not EquipmentPowerCommand power)
            {
                throw new InvalidOperationException(
                    "Unsupported command.");
            }

            IsOn = power.IsOn;
            CommandCount++;

            return CreateStatus();
        }

        public IDeviceResponse HandleQuery(
            IDeviceQuery query)
        {
            if (query is not EquipmentStatusRequest)
            {
                throw new InvalidOperationException(
                    "Unsupported query.");
            }

            return CreateStatus();
        }

        private EquipmentStatusResponse CreateStatus()
        {
            return new EquipmentStatusResponse(
                Address,
                IsOn,
                null,
                null,
                null,
                DateTimeOffset.UtcNow);
        }
    }

    [TestMethod]
    public void EndpointCanBeRegistered()
    {
        var bus = new DataTransitBus();
        var address = new DeviceAddress("reef", "pump");

        bus.RegisterEndpoint(new TestEndpoint(address));

        Assert.IsTrue(bus.HasEndpoint(address));
        Assert.AreEqual(1, bus.RegisteredEndpointCount);
    }

    [TestMethod]
    public void DuplicateEndpointIsRejected()
    {
        var bus = new DataTransitBus();
        var address = new DeviceAddress("reef", "pump");

        bus.RegisterEndpoint(new TestEndpoint(address));

        Assert.ThrowsExactly<InvalidOperationException>(
            () => bus.RegisterEndpoint(
                new TestEndpoint(address)));
    }

    [TestMethod]
    public void CommandRoutesOnlyToSelectedHabitat()
    {
        var bus = new DataTransitBus();

        var reef = new TestEndpoint(
            new DeviceAddress("reef", "pump"));

        var freshwater = new TestEndpoint(
            new DeviceAddress("freshwater", "pump"));

        bus.RegisterEndpoint(reef);
        bus.RegisterEndpoint(freshwater);

        bus.SendCommand(
            new EquipmentPowerCommand(
                reef.Address,
                true));

        Assert.IsTrue(reef.IsOn);
        Assert.IsFalse(freshwater.IsOn);

        Assert.AreEqual(1, reef.CommandCount);
        Assert.AreEqual(0, freshwater.CommandCount);
    }

    [TestMethod]
    public void QueryReturnsTypedResponse()
    {
        var bus = new DataTransitBus();

        var endpoint = new TestEndpoint(
            new DeviceAddress("reef", "pump"));

        bus.RegisterEndpoint(endpoint);

        var response =
            bus.SendQuery<EquipmentStatusResponse>(
                new EquipmentStatusRequest(
                    endpoint.Address));

        Assert.AreEqual(endpoint.Address, response.Address);
        Assert.AreEqual(false, response.IsOn);
        Assert.AreEqual(0, endpoint.CommandCount);
    }

    [TestMethod]
    public void UnknownDestinationIsRejected()
    {
        var bus = new DataTransitBus();

        var address = new DeviceAddress(
            "unknown", "pump");

        Assert.ThrowsExactly<KeyNotFoundException>(
            () => bus.SendCommand(
                new EquipmentPowerCommand(
                    address,
                    true)));
    }

    [TestMethod]
    public void SuccessfulCommandPublishesResponse()
    {
        var bus = new DataTransitBus();

        var endpoint = new TestEndpoint(
            new DeviceAddress("reef", "pump"));

        bus.RegisterEndpoint(endpoint);

        IDeviceResponse? received = null;

        bus.ResponseReceived += response =>
            received = response;

        var result = bus.SendCommand(
            new EquipmentPowerCommand(
                endpoint.Address,
                true));

        Assert.AreSame(result, received);
    }

    [TestMethod]
    public void UnregisteredEndpointCannotReceiveCommands()
    {
        var bus = new DataTransitBus();

        var endpoint = new TestEndpoint(
            new DeviceAddress("reef", "pump"));

        bus.RegisterEndpoint(endpoint);

        Assert.IsTrue(
            bus.UnregisterEndpoint(endpoint.Address));

        Assert.IsFalse(bus.HasEndpoint(endpoint.Address));

        Assert.ThrowsExactly<KeyNotFoundException>(
            () => bus.SendCommand(
                new EquipmentPowerCommand(
                    endpoint.Address,
                    true)));
    }

    [TestMethod]
    public void InvalidAddressIsRejected()
    {
        var bus = new DataTransitBus();

        var endpoint = new TestEndpoint(
            new DeviceAddress("", "pump"));

        Assert.ThrowsExactly<ArgumentException>(
            () => bus.RegisterEndpoint(endpoint));
    }

    [TestMethod]
    public void IncorrectResponseTypeIsRejected()
    {
        var bus = new DataTransitBus();

        var endpoint = new TestEndpoint(
            new DeviceAddress("reef", "pump"));

        bus.RegisterEndpoint(endpoint);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => bus.SendQuery<SensorReadingResponse>(
                new EquipmentStatusRequest(
                    endpoint.Address)));
    }

    [TestMethod]
    public void FailedCommandDoesNotPublishResponse()
    {
        var bus = new DataTransitBus();

        var endpoint = new TestEndpoint(
            new DeviceAddress("reef", "pump"));

        bus.RegisterEndpoint(endpoint);

        int published = 0;

        bus.ResponseReceived += _ => published++;

        Assert.ThrowsExactly<InvalidOperationException>(
            () => bus.SendCommand(
                new FeedingCommand(
                    endpoint.Address,
                    2m)));

        Assert.AreEqual(0, published);
        Assert.AreEqual(0, endpoint.CommandCount);
    }
}
