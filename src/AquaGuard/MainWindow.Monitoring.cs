using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using AquaGuard.Components;
using Microsoft.Data.Sqlite;

namespace AquaGuard;

public partial class MainWindow
{
    private DateTimeOffset lastMonitoringHistoryRefresh =
        DateTimeOffset.MinValue;

    private string? lastMonitoringHistoryKey;

    private const int MonitoringHistoryLimit = 12000;

    private void InitializeMonitoring()
    {
        MonitoringView.SelectionUpdated += (_, _) =>
        {
            lastMonitoringHistoryRefresh =
                DateTimeOffset.MinValue;

            UpdateMonitoringView();
        };
    }

    private void UpdateMonitoringView()
    {
        if (MonitoringView is null ||
            HabitatPage is null ||
            HabitatPage.Visibility != Visibility.Visible)
        {
            return;
        }

        var readings =
            GetOrderedReadingsForSelectedHabitat();

        string deviceId =
            MonitoringView.SelectedDeviceId;

        var reading = readings.FirstOrDefault(
            item => item.DeviceId == deviceId);

        var configuredThresholds =
            SelectedHabitat is null
                ? null
                : hub.GetSensorThresholds(
                    SelectedHabitat.HabitatId,
                    deviceId);

        HabitatMonitoringView.ThresholdRange? range =
            configuredThresholds is null
                ? null
                : new HabitatMonitoringView.ThresholdRange(
                    configuredThresholds.WarningLow,
                    configuredThresholds.NormalLow,
                    configuredThresholds.NormalHigh,
                    configuredThresholds.WarningHigh);

        if (reading is not null)
        {
            var details =
                GetSensorCardDetails(reading);

            MonitoringView.UpdateCurrentReading(
                FormatSensorName(
                    reading.SensorName ?? reading.DeviceId),
                reading.Value,
                reading.Unit ?? "",
                GetReadingStatus(reading),
                details.Updated,
                range);
        }
        else
        {
            MonitoringView.UpdateCurrentReading(
                FormatSensorName(deviceId),
                null,
                "",
                "No Data",
                "Reading unavailable",
                range);
        }

        MonitoringView.UpdateInsights(
            readings.Count(item =>
                GetReadingStatus(item) == "Critical"),

            readings.Count(item =>
                GetReadingStatus(item) == "Warning"),

            readings.Count(item =>
                GetReadingStatus(item) == "No Data"),

            readings.Count(item =>
                GetReadingStatus(item) == "Unconfigured"));

        RefreshMonitoringHistory();
    }

    private void RefreshMonitoringHistory()
    {
        DateTimeOffset now =
            DateTimeOffset.UtcNow;

        string? habitatId =
            SelectedHabitat?.HabitatId;

        string key =
            $"{habitatId}|"
            + $"{MonitoringView.SelectedDeviceId}|"
            + $"{MonitoringView.SelectedMinutes}";

        bool selectionChanged =
            key != lastMonitoringHistoryKey;

        // Reuse the existing polling cycle.
        // Avoid querying the database every second.

        if (!selectionChanged &&
            now - lastMonitoringHistoryRefresh
                < TimeSpan.FromSeconds(5))
        {
            return;
        }

        lastMonitoringHistoryKey = key;

        lastMonitoringHistoryRefresh = now;

        if (habitatId is null)
        {
            MonitoringView.UpdateHistory(
                [],
                [],
                now,
                "Select a habitat to view sensor history.");

            return;
        }

        DateTimeOffset from =
            now.AddMinutes(
                -MonitoringView.SelectedMinutes);

        var points =
            new List<HabitatMonitoringView.TrendPoint>();

        var events =
            new List<HabitatMonitoringView.SensorEvent>();

        try
        {
            var rows = hub.ReadHabitatHistory(
                habitatId,
                now,
                0,
                MonitoringHistoryLimit + 1);

            bool limitReached = false;

            int processed = 0;

            foreach (var row in rows)
            {
                if (!DateTimeOffset.TryParse(
                        row.TimestampUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out DateTimeOffset timestamp))
                {
                    continue;
                }

                if (timestamp < from)
                    break;

                if (processed >= MonitoringHistoryLimit)
                {
                    limitReached = true;
                    break;
                }

                processed++;

                if (row.Kind == "Sensor reading" &&
                    row.DeviceId ==
                        MonitoringView.SelectedDeviceId &&
                    double.TryParse(
                        row.Value,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out double value) &&
                    double.IsFinite(value))
                {
                    points.Add(
                        new HabitatMonitoringView.TrendPoint(
                            timestamp,
                            value));
                }

                if (row.Kind == "Alarm" &&
                    events.Count < 4)
                {
                    string status = row.Value;

                    string description =
                        $"{FormatSensorName(row.DeviceId)}"
                        + $" — {row.Setting}";

                    events.Add(
                        new HabitatMonitoringView.SensorEvent(
                            timestamp
                                .ToUniversalTime()
                                .ToString("HH:mm:ss"),

                            description,

                            status,

                            GetMonitoringStatusBrush(status)));
                }
            }

            MonitoringView.UpdateHistory(
                points,
                events,
                now,
                limitReached
                    ? "Showing the most recent recorded data; "
                      + "history retrieval limit reached."
                    : null);
        }
        catch (SqliteException)
        {
            MonitoringView.UpdateHistory(
                [],
                [],
                now,
                "Recorded history is currently unavailable.");
        }
    }

    private Brush GetMonitoringStatusBrush(
        string status)
    {
        string resource = status switch
        {
            "Critical" => "critical",
            "Warning" => "warning",
            "Normal" => "normal",
            _ => "muted"
        };

        return TryFindResource(
            $"AquaGuard.Brush.{resource}") as Brush
            ?? Brushes.Gray;
    }
}