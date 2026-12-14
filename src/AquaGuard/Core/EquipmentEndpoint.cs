using AquaGuard.Devices;
using AquaGuard.Devices.Equipment;
using AquaGuard.Models;
using System.Globalization;

namespace AquaGuard.Core;

internal sealed class EquipmentEndpoint : IDeviceEndpoint
{
    private readonly Habitat habitat;
    private readonly IDevice equipment;
    private readonly EquipmentControlService controls;

    public DeviceAddress Address { get; }

    public EquipmentEndpoint(
        Habitat habitat,
        IDevice equipment,
        EquipmentControlService controls)
    {
        ArgumentNullException.ThrowIfNull(habitat);
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(controls);

        if (equipment.HabitatId != habitat.HabitatId)
        {
            throw new ArgumentException(
                "Equipment belongs to a different habitat.",
                nameof(equipment));
        }

        this.habitat = habitat;
        this.equipment = equipment;
        this.controls = controls;

        Address = new DeviceAddress(
            habitat.HabitatId,
            equipment.DeviceId);
    }

    public IDeviceResponse HandleCommand(
        IDeviceCommand command)
    {
        ValidateAddress(command.Address);

        string? commandValue;

        switch (command)
        {
            case FeedingCommand feeding:

                if (equipment is not FoodDispenser dispenser)
                {
                    throw new InvalidOperationException(
                        "Device does not support feeding.");
                }

                bool accepted = dispenser.TryDispense(
                    feeding.DonationCad);

                return new FeedingResult(
                    Address,
                    accepted,
                    DateTimeOffset.UtcNow);

            case EquipmentPowerCommand power:

                controls.SetPower(
                    habitat,
                    equipment.DeviceId,
                    power.IsOn);

                commandValue = power.IsOn
                    ? "On"
                    : "Off";

                break;

            case EquipmentPercentageCommand percentage:

                string setting = controls.SetPercentage(
                    habitat,
                    equipment.DeviceId,
                    percentage.Percentage);

                commandValue =
                    $"{setting}: " +
                    percentage.Percentage.ToString(
                        CultureInfo.InvariantCulture) + "%";

                break;

            case HeaterTargetCommand heater:

                bool changed = controls.SetHeaterTarget(
                    habitat,
                    equipment.DeviceId,
                    heater.TargetTemperature);

                commandValue = changed
                    ? heater.TargetTemperature.ToString(
                        "0.0",
                        CultureInfo.InvariantCulture)
                    : null;

                break;

            default:

                throw new InvalidOperationException(
                    "Unsupported equipment command.");
        }

        return CreateStatus() with
        {
            CommandValue = commandValue
        };
    }

    public IDeviceResponse HandleQuery(
        IDeviceQuery query)
    {
        ValidateAddress(query.Address);

        switch (query)
        {
            case EquipmentStatusRequest:
                return CreateStatus();

            case FeedingEligibilityRequest:

                if (equipment is not FoodDispenser dispenser)
                {
                    throw new InvalidOperationException(
                        "Device does not support feeding.");
                }

                return new FeedingEligibilityResponse(
                    Address,
                    dispenser.CanFeed,
                    DateTimeOffset.UtcNow);

            default:

                throw new InvalidOperationException(
                    "Unsupported equipment query.");
        }
    }

    private EquipmentStatusResponse CreateStatus()
    {
        var timestamp = DateTimeOffset.UtcNow;

        return equipment switch
        {
            CirculationPump pump =>
                new EquipmentStatusResponse(
                    Address,
                    pump.IsOn,
                    pump.SpeedPercentage,
                    null,
                    null,
                    timestamp),

            FilterSystem filter =>
                new EquipmentStatusResponse(
                    Address,
                    filter.IsOn,
                    null,
                    null,
                    null,
                    timestamp),

            Aerator aerator =>
                new EquipmentStatusResponse(
                    Address,
                    aerator.IsOn,
                    aerator.OutputPercentage,
                    null,
                    null,
                    timestamp),

            HeaterChiller heater =>
                new EquipmentStatusResponse(
                    Address,
                    null,
                    null,
                    heater.TargetTemperature,
                    null,
                    timestamp),

            FoodDispenser feeder =>
                new EquipmentStatusResponse(
                    Address,
                    null,
                    null,
                    null,
                    feeder.IsEnabled,
                    timestamp),

            _ => throw new InvalidOperationException(
                "Unsupported equipment type.")
        };
    }

    private void ValidateAddress(DeviceAddress address)
    {
        if (address != Address)
        {
            throw new InvalidOperationException(
                "The message address does not match " +
                "the equipment endpoint.");
        }
    }
}