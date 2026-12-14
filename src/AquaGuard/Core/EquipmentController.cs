using AquaGuard.Devices;
using AquaGuard.Devices.Equipment;

namespace AquaGuard.Core;

public class EquipmentController
{
    public void TurnOn(DeviceBase device)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (device is not IPowerControllable controllable)
        {
            throw new ArgumentException(
                "Unsupported equipment type.",
                nameof(device));
        }

        controllable.TurnOn();
    }

    public void TurnOff(DeviceBase device)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (device is not IPowerControllable controllable)
        {
            throw new ArgumentException(
                "Unsupported equipment type.",
                nameof(device));
        }

        controllable.TurnOff();
    }

    public void SetSetting(DeviceBase device, int percentage)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (percentage is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(percentage),
                "Setting must be between 0 and 100.");
        }

        if (device is not IPercentageControllable controllable)
        {
            throw new ArgumentException(
                "This equipment does not support adjustable settings.",
                nameof(device));
        }

        controllable.SetPercentage(percentage);
    }
}
