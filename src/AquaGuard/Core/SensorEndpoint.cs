
using AquaGuard.Models;

namespace AquaGuard.Core;

internal sealed class SensorEndpoint : IDeviceEndpoint
{
    private readonly Func<double?> read;
    private readonly string? unit;

    public DeviceAddress Address { get; }

    public SensorEndpoint(
        DeviceAddress address,
        Func<double?> read,
        string? unit)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(read);

        Address = address;

        this.read = read;
        this.unit = unit;
    }

    public IDeviceResponse HandleCommand(
        IDeviceCommand command)
    {
        throw new InvalidOperationException(
            "Sensor endpoints do not support commands.");
    }

    public IDeviceResponse HandleQuery(
        IDeviceQuery query)
    {
        if (query is not SensorReadingRequest)
        {
            throw new InvalidOperationException(
                "Unsupported sensor query.");
        }

        if (query.Address != Address)
        {
            throw new InvalidOperationException(
                "The query address does not match the sensor.");
        }

        double? value = read();

        if (value.HasValue &&
            !double.IsFinite(value.Value))
        {
            value = null;
        }

        return new SensorReadingResponse(
            Address,
            value,
            unit,
            DateTimeOffset.UtcNow);
    }
}
