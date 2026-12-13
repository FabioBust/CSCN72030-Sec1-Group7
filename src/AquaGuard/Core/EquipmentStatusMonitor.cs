using AquaGuard.Devices;
using AquaGuard.Devices.Equipment;

namespace AquaGuard.Core;

public class EquipmentStatusMonitor
{
    public EquipmentStatus GetStatus(DeviceBase device)
    {
        if (device is not IPowerControllable controllable)
        {
            throw new ArgumentException(
                "Unsupported equipment type.",
                nameof(device));
        }

        return new EquipmentStatus(
            device.DeviceId,
            device.HabitatId,
            device.Name,
            controllable.IsOn,
            (device as IPercentageControllable)?.Percentage);
    }
}
