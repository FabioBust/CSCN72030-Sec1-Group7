
using AquaGuard.Models;

namespace AquaGuard.Core;

internal sealed class SensorEndpoint : IQueryEndpoint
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

        double? value;

        try
        {
            value = read();
        }
        catch (Exception ex)
        {
            // A failed source must not interrupt other sensors.
            System.Diagnostics.Trace.TraceError(
                $"Sensor {Address.HabitatId}/{Address.DeviceId}: {ex}");
            value = null;
        }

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
