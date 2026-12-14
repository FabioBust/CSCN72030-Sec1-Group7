
namespace AquaGuard.Models;

public interface IDeviceCommand
{
    DeviceAddress Address { get; }
}

public sealed record EquipmentPowerCommand(
    DeviceAddress Address,
    bool IsOn) : IDeviceCommand;

public sealed record EquipmentPercentageCommand(
    DeviceAddress Address,
    int Percentage) : IDeviceCommand;

public sealed record HeaterTargetCommand(
    DeviceAddress Address,
    decimal TargetTemperature) : IDeviceCommand;

public sealed record FeedingCommand(
    DeviceAddress Address,
    decimal DonationCad) : IDeviceCommand;
