using AquaGuard.Data;
using AquaGuard.Models;
using Microsoft.Data.Sqlite;

namespace AquaGuard.Core
{
    internal sealed class SensorPollingService(
        DataTransitBus bus,
        ThresholdConfiguration configuration,
        ISensorHistory? sensorHistory,
        IAlarmHistory? alarmHistory)
    {
        private readonly AlertManager alertManager = new();
        private readonly List<AlarmTransition> pendingAlarmHistory = new();

        internal bool SensorLoggingFailed { get; private set; }
        internal bool AlarmLoggingFailed { get; private set; }
        internal IReadOnlyList<Alert> ActiveAlerts => alertManager.ActiveAlerts;

        internal IReadOnlyList<SensorDisplay> Poll(IEnumerable<Habitat> habitats)
        {
            var readings = new List<SensorDisplay>();

            List<LoggedSensorReading>? batch =
                sensorHistory is null ? null : new();

            foreach (var habitat in habitats)
            {
                foreach (var sensor in habitat.Sensors)
                {
                    var address = new DeviceAddress(
                        habitat.HabitatId,
                        sensor.DeviceId);

                    var thresholds = configuration.Get(
                        habitat.HabitatId,
                        sensor.DeviceId);

                    SensorReadingResponse response;

                    if (bus.HasEndpoint(address))
                    {
                        response =
                            bus.SendQuery<SensorReadingResponse>(
                                new SensorReadingRequest(address));
                    }
                    else
                    {
                        response = new SensorReadingResponse(
                            address,
                            null,
                            null,
                            DateTimeOffset.UtcNow);
                    }

                    double? value = response.Value;

                    DateTimeOffset timestamp =
                        response.Timestamp;

                    EnvironmentalSeverity? classification =
                        value is double valid &&
                        double.IsFinite(valid)
                            ? thresholds?.Classify(valid)
                            : null;

                    if (classification is { } severity)
                    {
                        var transition = alertManager.Evaluate(
                            habitat.HabitatId,
                            sensor.DeviceId,
                            severity,
                            timestamp);

                        if (alarmHistory is not null &&
                            transition is not null)
                        {
                            pendingAlarmHistory.Add(transition);
                        }
                    }

                    var display = new SensorDisplay(
                        habitat.HabitatId,
                        sensor.DeviceId,
                        value)
                    {
                        SensorName = sensor.Name,
                        Unit = response.Unit,
                        Classification = classification
                    };

                    readings.Add(display);

                    // Preserve existing telemetry subscribers
                    // during the message bus migration.

                    bus.Publish(new SystemMessage(
                        TelemetryKind.SensorReading,
                        display.HabitatId,
                        display.DeviceId,
                        value.HasValue
                            ? display.Reading
                            : null,
                        timestamp.UtcDateTime));

                    if (value is double measured &&
                        double.IsFinite(measured))
                    {
                        batch?.Add(new LoggedSensorReading(
                            display.HabitatId,
                            display.DeviceId,
                            measured,
                            display.Unit,
                            timestamp));
                    }
                }
            }

            // Persist sensor readings.

            if (sensorHistory is not null &&
                batch is { Count: > 0 })
            {
                try
                {
                    sensorHistory.LogSensorReadings(batch);

                    SensorLoggingFailed = false;
                }
                catch (SqliteException)
                {
                    SensorLoggingFailed = true;
                }
            }

            // Persist pending alarm transitions.

            if (alarmHistory is not null &&
                pendingAlarmHistory.Count > 0)
            {
                try
                {
                    alarmHistory.LogAlarmTransitions(
                        pendingAlarmHistory);

                    pendingAlarmHistory.Clear();

                    AlarmLoggingFailed = false;
                }
                catch (SqliteException)
                {
                    AlarmLoggingFailed = true;
                }
            }

            return readings;
        }


    }
}
