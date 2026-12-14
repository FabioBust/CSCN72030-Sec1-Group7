using System.IO;
using System.Text.Json;

namespace AquaGuard.Core;

internal static class ThresholdFileStore
{
    internal static void SaveThresholds(
        string directory,
        Dictionary<string, SensorThresholds> thresholds)
    {
        if (thresholds.Values.Any(value => !value.IsValid))
        {
            throw new ArgumentException(
                "Invalid sensor threshold values.");
        }

        string path = Path.Combine(
            directory, "thresholds.json");

        string temporaryPath = Path.Combine(
            directory, $"{Guid.NewGuid()}.tmp");

        var options = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        string json = JsonSerializer.Serialize(
            thresholds, options);

        try
        {
            File.WriteAllText(temporaryPath, json);

            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }



    internal static Dictionary<string, SensorThresholds> Load(
        string directory,
        out bool configurationFailed)
    {
        configurationFailed = false;

        string path = Path.Combine(directory, "thresholds.json");

        if (!File.Exists(path))
            return [];

        try
        {
            var thresholds =
                JsonSerializer.Deserialize<
                    Dictionary<string, SensorThresholds>>(
                    File.ReadAllText(path));

            if (thresholds is not null &&
                thresholds.Values.All(value => value is { IsValid: true }))
            {
                return thresholds;
            }
        }
        catch (Exception ex) when (
            ex is IOException or
            UnauthorizedAccessException or
            JsonException)
        {
            // Invalid or unavailable threshold configuration.
        }

        configurationFailed = true;

        return [];
    }
}
