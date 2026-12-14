
namespace AquaGuard.Models;

public interface IDeviceResponse
{
    DeviceAddress Address { get; }

    DateTimeOffset Timestamp { get; }
}

public sealed record SensorReadingResponse(
    DeviceAddress Address,
    double? Value,
    string? Unit,
    DateTimeOffset Timestamp) : IDeviceResponse;

public sealed record EquipmentStatusResponse(
    DeviceAddress Address,
    bool? IsOn,
    int? Percentage,
    decimal? TargetTemperature,
    bool? IsEnabled,
    DateTimeOffset Timestamp) : IDeviceResponse
{
    public string? CommandValue { get; init; }
}

public sealed record FeedingEligibilityResponse(
    DeviceAddress Address,
    bool CanFeed,
    DateTimeOffset Timestamp) : IDeviceResponse;

public sealed record FeedingResult(
    DeviceAddress Address,
    bool Accepted,
    DateTimeOffset Timestamp) : IDeviceResponse;
