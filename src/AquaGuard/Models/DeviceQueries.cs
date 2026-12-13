
namespace AquaGuard.Models;

public interface IDeviceQuery
{
    DeviceAddress Address { get; }
}

public sealed record SensorReadingRequest(
    DeviceAddress Address) : IDeviceQuery;

public sealed record EquipmentStatusRequest(
    DeviceAddress Address) : IDeviceQuery;

public sealed record FeedingEligibilityRequest(
    DeviceAddress Address) : IDeviceQuery;
