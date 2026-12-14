namespace AquaGuard.Core;

internal sealed class ThresholdConfiguration
{
    private readonly Dictionary<
        (string HabitatId, string DeviceId),
        SensorThresholds?> thresholds = new();

    private readonly Dictionary<string, string> directories = new();

    internal bool ConfigurationFailed { get; set; }

    internal bool Contains(string habitatId, string deviceId)
        => thresholds.ContainsKey((habitatId, deviceId));

    internal void Register(
        string habitatId,
        string deviceId,
        SensorThresholds? initial)
        => thresholds.Add((habitatId, deviceId), initial);

    internal void RegisterDirectory(
        string habitatId,
        string directory)
        => directories[habitatId] = directory;

    internal SensorThresholds? Get(
        string habitatId,
        string deviceId)
        => thresholds.GetValueOrDefault((habitatId, deviceId));

    internal void Set(
        string habitatId,
        string deviceId,
        SensorThresholds value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (!value.IsValid)
        {
            throw new ArgumentException(
                "Invalid sensor threshold values.",
                "thresholds");
        }

        var key = (habitatId, deviceId);

        if (!thresholds.ContainsKey(key))
        {
            throw new InvalidOperationException(
                "Sensor input is not registered.");
        }

        if (directories.TryGetValue(habitatId, out string? directory))
        {
            var configuration =
                new Dictionary<string, SensorThresholds>();

            foreach (var entry in thresholds)
            {
                if (entry.Key.HabitatId == habitatId &&
                    entry.Value is { } existing)
                {
                    configuration[entry.Key.DeviceId] = existing;
                }
            }

            configuration[deviceId] = value;

            // Persist before updating in-memory configuration.
            ThresholdFileStore.SaveThresholds(
                directory,
                configuration);
        }

        thresholds[key] = value;
    }
}
