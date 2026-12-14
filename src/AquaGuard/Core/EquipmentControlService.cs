using System.Globalization;
using AquaGuard.Data;
using AquaGuard.Devices;
using AquaGuard.Devices.Equipment;

namespace AquaGuard.Core;

public sealed class EquipmentControlService(
    AuthenticationService authentication)
{
    private readonly IEquipmentHistory? logger;

    internal EquipmentControlService(
        AuthenticationService authentication,
        IEquipmentHistory? logger)
        : this(authentication)
    {
        this.logger = logger;
    }

    internal string SetPercentage(
        Habitat habitat,
        string deviceId,
        int percentage)
    {
        authentication.RequireStaff();

        if (habitat.GetEquipment(deviceId)
            is not IPercentageControllable device)
        {
            throw new InvalidOperationException(
                "No equipment with a percentage setting matches the device ID.");
        }

        if (percentage is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(percentage),
                percentage,
                "Percentage must be between 0 and 100.");
        }

        if (device.Percentage != percentage)
        {
            logger?.LogEquipmentSetting(
                device.HabitatId,
                device.DeviceId,
                device.SettingKey,
                percentage.ToString(CultureInfo.InvariantCulture));
        }

        device.SetPercentage(percentage);

        return device.SettingName;
    }

    private void LogPower(
        IDevice device,
        string setting,
        bool previous,
        bool isOn)
    {
        if (previous != isOn)
        {
            logger?.LogEquipmentSetting(
                device.HabitatId,
                device.DeviceId,
                setting,
                isOn ? "On" : "Off");
        }
    }

    public void SetPower(
        Habitat habitat,
        string deviceId,
        bool isOn)
    {
        authentication.RequireStaff();

        switch (habitat.GetEquipment(deviceId))
        {
            case IPowerControllable device:
                LogPower(device, "power", device.IsOn, isOn);

                if (isOn)
                    device.TurnOn();
                else
                    device.TurnOff();

                break;

            case IEnableControllable enableDevice:
                LogPower(enableDevice, "enabled", enableDevice.IsEnabled, isOn);

                enableDevice.SetEnabled(isOn);

                break;

            default:
                throw new InvalidOperationException(
                    "No controllable equipment matches the device ID.");
        }
    }

    internal bool SetHeaterTarget(
        Habitat habitat,
        string deviceId,
        decimal target)
    {
        authentication.RequireStaff();

        if (habitat.GetEquipment(deviceId)
            is not ITemperatureControllable device)
        {
            throw new InvalidOperationException(
                "No heater/chiller matches the device ID.");
        }

        device.ValidateTarget(target);

        if (device.TargetTemperature == target)
            return false;

        logger?.LogEquipmentSetting(
            habitat.HabitatId,
            deviceId,
            "target_temperature_c",
            target.ToString("0.0", CultureInfo.InvariantCulture));

        device.SetTargetTemperature(target);

        return true;
    }
}
