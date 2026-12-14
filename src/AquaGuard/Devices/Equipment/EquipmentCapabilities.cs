namespace AquaGuard.Devices.Equipment;

public interface IPowerControllable : IDevice
{
    bool IsOn { get; }
    void TurnOn();
    void TurnOff();
}

public interface IPercentageControllable : IDevice
{
    int Percentage { get; }
    string SettingName { get; }
    string SettingKey { get; }
    void SetPercentage(int percentage);
}

public interface ITemperatureControllable : IDevice
{
    decimal? TargetTemperature { get; }
    void ValidateTarget(decimal target);
    void SetTargetTemperature(decimal target);
}

public interface IEnableControllable : IDevice
{
    bool IsEnabled { get; }
    void SetEnabled(bool enabled);
}

public interface IFeedingDevice : IEnableControllable
{
    bool CanFeed { get; }
    bool TryDispense(decimal simulatedDonationCad);
}
