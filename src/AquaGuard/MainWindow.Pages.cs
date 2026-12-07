
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using AquaGuard.Core;
using AquaGuard.Devices.Equipment;
using Microsoft.Data.Sqlite;

namespace AquaGuard;

public partial class MainWindow
{
    // RESPONSIVE LAYOUT

    public static readonly DependencyProperty SensorColumnsProperty =
        DependencyProperty.Register(
            nameof(SensorColumns),
            typeof(int),
            typeof(MainWindow),
            new PropertyMetadata(5));

    public int SensorColumns
    {
        get => (int)GetValue(SensorColumnsProperty);
        set => SetValue(SensorColumnsProperty, value);
    }

    public static readonly DependencyProperty MonitoringColumnsProperty =
        DependencyProperty.Register(
            nameof(MonitoringColumns),
            typeof(int),
            typeof(MainWindow),
            new PropertyMetadata(5));

    public int MonitoringColumns
    {
        get => (int)GetValue(MonitoringColumnsProperty);
        set => SetValue(MonitoringColumnsProperty, value);
    }

    public static readonly DependencyProperty EquipmentColumnsProperty =
        DependencyProperty.Register(
            nameof(EquipmentColumns),
            typeof(int),
            typeof(MainWindow),
            new PropertyMetadata(3));

    public int EquipmentColumns
    {
        get => (int)GetValue(EquipmentColumnsProperty);
        set => SetValue(EquipmentColumnsProperty, value);
    }

    private void InitializePages()
    {
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        Loaded += (_, _) => UpdateResponsiveLayout();

        ShowStaffPage(0);
    }

    private void UpdateResponsiveLayout()
    {
        double width = ActualWidth;

        SensorColumns = width >= 1280 ? 5 : 3;

        MonitoringColumns = width >= 1450
            ? 5
            : width >= 1100 ? 3 : 2;

        EquipmentColumns = width >= 1350 ? 3 : 2;
    }

    // PAGE NAVIGATION

    private void ShowStaffPage(int pageIndex)
    {
        FrameworkElement[] pages =
        [
            DashboardPage,
            HabitatPage,
            EquipmentPage,
            AlarmsPage,
            ThresholdsPage,
            HistoryPage
        ];

        Button[] navigation =
        [
            DashboardNav,
            HabitatNav,
            EquipmentNav,
            AlarmsNav,
            ThresholdsNav,
            HistoryNav
        ];

        if (pageIndex < 0 || pageIndex >= pages.Length)
            return;

        for (int i = 0; i < pages.Length; i++)
        {
            bool selected = i == pageIndex;

            pages[i].Visibility = selected
                ? Visibility.Visible
                : Visibility.Collapsed;

            navigation[i].Tag = selected
                ? "Selected"
                : null;
        }

        Breadcrumb.Text = "AquaGuard / Staff";

        if (pages[pageIndex] is ScrollViewer scrollViewer)
            scrollViewer.ScrollToTop();

        UpdatePageSummaries();

        if (pageIndex == 5)
            ResetHistory();
    }

    // DISPLAY NAMES

    internal static string FormatSensorName(string name)
    {
        return name.Trim().ToLowerInvariant() switch
        {
            "temperature" => "Temperature",
            "ph" => "pH",
            "oxygen" => "Dissolved oxygen",
            "salinity" => "Salinity",
            "flow" => "Water flow",
            _ => name
        };
    }

    internal static string FormatHabitatName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "No habitat selected";

        return CultureInfo.CurrentCulture.TextInfo
            .ToTitleCase(name.Trim());
    }

    private static int GetSensorOrder(string deviceId)
    {
        return deviceId.Trim().ToLowerInvariant() switch
        {
            "temperature" => 0,
            "ph" => 1,
            "oxygen" => 2,
            "salinity" => 3,
            "flow" => 4,
            _ => 99
        };
    }

    private List<SensorDisplay>
        GetOrderedReadingsForSelectedHabitat()
    {
        return latestReadings
            .Where(reading =>
                reading.HabitatId == SelectedHabitat?.HabitatId)
            .OrderBy(reading =>
                GetSensorOrder(reading.DeviceId))
            .ThenBy(reading =>
                FormatSensorName(
                    reading.SensorName ?? reading.DeviceId))
            .ToList();
    }

    // READING FRESHNESS

    private readonly Dictionary<
        (string HabitatId, string DeviceId),
        DateTimeOffset> lastValidReadings = new();

    private void RecordReadingFreshness()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (SensorDisplay reading in latestReadings)
        {
            if (reading.Value is double value &&
                double.IsFinite(value))
            {
                lastValidReadings[
                    (reading.HabitatId, reading.DeviceId)] = now;
            }
        }
    }

    internal (string Range, string Updated)
        GetSensorCardDetails(SensorDisplay reading)
    {
        var thresholds = hub.GetSensorThresholds(
            reading.HabitatId,
            reading.DeviceId);

        string range = thresholds is null
            ? "Range not configured"
            : $"Normal: {thresholds.NormalLow:F1}"
              + $"–{thresholds.NormalHigh:F1} {reading.Unit}";

        bool hasTimestamp = lastValidReadings.TryGetValue(
            (reading.HabitatId, reading.DeviceId),
            out DateTimeOffset updated);

        bool available =
            reading.Value is double value &&
            double.IsFinite(value);

        string timestamp;

        if (!available)
        {
            timestamp = hasTimestamp
                ? $"Last valid: {updated:HH:mm:ss} UTC"
                : "Reading unavailable";
        }
        else
        {
            timestamp = hasTimestamp
                ? $"Updated {updated:HH:mm:ss} UTC"
                : "Update time unavailable";
        }

        return (range.TrimEnd(), timestamp);
    }

    private static string GetReadingStatus(
        SensorDisplay reading)
    {
        if (reading.Value is not double value ||
            !double.IsFinite(value))
        {
            return "No Data";
        }

        return reading.Classification?.ToString()
            ?? "Unconfigured";
    }

    private sealed record ReadingFreshnessRow(
        string Name,
        string Status,
        string Time);

    // DASHBOARD AND MONITORING SUMMARIES

    private void UpdatePageSummaries()
    {
        if (DashboardAlarmSummaryCounts is null ||
            DashboardAlarmNotice is null ||
            ReadingFreshness is null ||
            CriticalCount is null ||
            WarningCount is null ||
            NoDataCount is null ||
            MissingDataNotice is null ||
            MissingDataText is null)
        {
            return;
        }

        var readings =
            GetOrderedReadingsForSelectedHabitat();

        var alarms = hub.ActiveAlerts
            .Where(alarm =>
                alarm.HabitatId == SelectedHabitat?.HabitatId)
            .ToList();

        int critical = alarms.Count(alarm =>
            alarm.Severity == EnvironmentalSeverity.Critical);

        int warning = alarms.Count(alarm =>
            alarm.Severity == EnvironmentalSeverity.Warning);

        int noData = readings.Count(reading =>
            reading.Value is not double value ||
            !double.IsFinite(value));

        int unconfigured = readings.Count(reading =>
            reading.Value is double value &&
            double.IsFinite(value) &&
            reading.Classification is null);

        CriticalCount.Text = critical.ToString();
        WarningCount.Text = warning.ToString();
        NoDataCount.Text = noData.ToString();

        DashboardAlarmSummaryCounts.Text =
            $"{critical} critical · {warning} warning · "
            + $"{alarms.Count} active";

        var notices = new List<string>();

        if (SelectedHabitat is null)
        {
            notices.Add("No habitat configured.");
        }
        else if (readings.Count == 0)
        {
            notices.Add("Sensor readings are not yet available.");
        }
        else
        {
            if (alarms.Count == 0)
                notices.Add("No active environmental alarms.");

            if (noData > 0)
                notices.Add(
                    $"{noData} unavailable reading(s).");

            if (unconfigured > 0)
                notices.Add(
                    $"{unconfigured} reading(s) without classification.");
        }

        DashboardAlarmNotice.Text =
            string.Join(" ", notices);

        DashboardAlarmNotice.Visibility =
            notices.Count == 0
                ? Visibility.Collapsed
                : Visibility.Visible;

        MissingDataNotice.Visibility =
            noData > 0 || unconfigured > 0
                ? Visibility.Visible
                : Visibility.Collapsed;

        var monitoringNotices = new List<string>();

        if (noData > 0)
        {
            monitoringNotices.Add(
                $"{noData} sensor reading(s) unavailable. "
                + "Existing alarms are retained until valid "
                + "readings can be evaluated.");
        }

        if (unconfigured > 0)
        {
            monitoringNotices.Add(
                $"{unconfigured} sensor reading(s) have no "
                + "configured classification. Review thresholds.");
        }

        MissingDataText.Text =
            string.Join(" ", monitoringNotices);

        ReadingFreshness.ItemsSource = readings
            .Select(reading =>
            {
                var details = GetSensorCardDetails(reading);

                return new ReadingFreshnessRow(
                    FormatSensorName(
                        reading.SensorName ?? reading.DeviceId),
                    GetReadingStatus(reading),
                    details.Updated);
            })
            .ToList();

        UpdateEquipmentPresentation();
    }

    // LIVE EQUIPMENT STATUS

    private void UpdateEquipmentPresentation()
    {
        if (PumpCurrent is null ||
            AeratorCurrent is null ||
            HeaterCurrent is null ||
            FilterCurrent is null ||
            FeederCurrent is null ||
            HeaterApply is null ||
            PumpStatusText is null ||
            AeratorStatusText is null ||
            FilterStatusText is null ||
            HeaterStatusText is null ||
            FeederStatusText is null ||
            EquipmentOverviewText is null)
        {
            return;
        }

        var equipment = SelectedHabitat?.Equipment;

        var pump = equipment?
            .OfType<CirculationPump>()
            .SingleOrDefault();

        var aerator = equipment?
            .OfType<Aerator>()
            .SingleOrDefault();

        var heater = equipment?
            .OfType<HeaterChiller>()
            .SingleOrDefault();

        var filter = equipment?
            .OfType<FilterSystem>()
            .SingleOrDefault();

        var feeder = equipment?
            .OfType<FoodDispenser>()
            .SingleOrDefault();

        decimal? heaterTarget =
            heater?.TargetTemperature;

        EquipmentOverviewText.Text =
            SelectedHabitat is null
                ? "No habitat selected."
                : "Device overview for the selected habitat.";

        PumpCurrent.Text = pump is null
            ? "Unavailable — device not configured"
            : $"{(pump.IsOn ? "On" : "Off")}"
              + $" · Current speed: {pump.SpeedPercentage}%";

        AeratorCurrent.Text = aerator is null
            ? "Unavailable — device not configured"
            : $"{(aerator.IsOn ? "On" : "Off")}"
              + $" · Current output: {aerator.OutputPercentage}%";

        HeaterCurrent.Text = heater is null
            ? "Unavailable — device not configured"
            : heaterTarget.HasValue
                ? $"Current target: {heaterTarget.Value:F1} °C"
                : "No target configured";

        FilterCurrent.Text = filter is null
            ? "Unavailable — device not configured"
            : $"Current state: {(filter.IsOn ? "On" : "Off")}";

        FeederCurrent.Text = feeder is null
            ? "Unavailable — device not configured"
            : $"Current state: "
              + $"{(feeder.IsEnabled ? "Enabled" : "Disabled")}";

        PumpStatusText.Text = pump is null
            ? "Unavailable"
            : pump.IsOn ? "On" : "Off";

        AeratorStatusText.Text = aerator is null
            ? "Unavailable"
            : aerator.IsOn ? "On" : "Off";

        FilterStatusText.Text = filter is null
            ? "Unavailable"
            : filter.IsOn ? "On" : "Off";

        HeaterStatusText.Text = heater is null
            ? "Unavailable"
            : heaterTarget.HasValue
                ? $"{heaterTarget.Value:F1} °C"
                : "No target";

        FeederStatusText.Text = feeder is null
            ? "Unavailable"
            : feeder.IsEnabled ? "Enabled" : "Disabled";

        HeaterApply.IsEnabled = heater is not null;
    }

    // ALARM INSPECTION

    internal void InspectEnvironmentalAlarm(Alert alarm)
    {
        var habitat = hub.Habitats.FirstOrDefault(
            item => item.HabitatId == alarm.HabitatId);

        if (habitat is null)
            return;

        HabitatSelection.SelectedItem = habitat;

        ShowStaffPage(1);
    }

    // THRESHOLD EDITING

    private void DiscardThresholdChanges(
        object sender,
        RoutedEventArgs e)
    {
        LoadSensorThresholds();

        if (ThresholdSensorSelection.SelectedItem is not null)
        {
            ThresholdFeedback.Text =
                "Unsaved changes discarded.";
        }
    }

    // HISTORY

    private const int HistoryPageSize = 100;

    private int historyOffset;

    private DateTimeOffset historyThrough =
        DateTimeOffset.UtcNow;

    private void ResetHistory()
    {
        historyOffset = 0;
        historyThrough = DateTimeOffset.UtcNow;

        LoadHistoryPage(0);
    }

    private void LoadHistoryPage(int offset)
    {
        if (SelectedHabitat is not { } habitat)
        {
            HistoryRecords.ItemsSource = null;

            HistoryStatus.Text =
                "Select a configured habitat to view its history.";

            HistoryPreviousButton.IsEnabled = false;
            HistoryNextButton.IsEnabled = false;

            return;
        }

        try
        {
            int requestedOffset = Math.Max(0, offset);

            var rows = hub.ReadHabitatHistory(
                habitat.HabitatId,
                historyThrough,
                requestedOffset,
                HistoryPageSize + 1);

            historyOffset = requestedOffset;

            HistoryRecords.ItemsSource =
                rows.Take(HistoryPageSize).ToList();

            HistoryPreviousButton.IsEnabled =
                historyOffset > 0;

            HistoryNextButton.IsEnabled =
                rows.Count > HistoryPageSize;

            if (rows.Count == 0)
            {
                HistoryStatus.Text =
                    "No history records are available "
                    + "for the selected habitat.";
            }
            else
            {
                int first = historyOffset + 1;

                int last = historyOffset
                    + Math.Min(HistoryPageSize, rows.Count);

                int pageNumber =
                    historyOffset / HistoryPageSize + 1;

                HistoryStatus.Text =
                    $"Page {pageNumber} · Records {first}–{last}"
                    + " · Newest first · SQLite";
            }
        }
        catch (SqliteException)
        {
            HistoryRecords.ItemsSource = null;

            HistoryStatus.Text =
                "History unavailable. Could not read SQLite records. "
                + "Select Refresh history to retry.";

            HistoryPreviousButton.IsEnabled = false;
            HistoryNextButton.IsEnabled = false;
        }
    }

    private void RefreshHistory(
        object sender,
        RoutedEventArgs e)
    {
        ResetHistory();
    }

    private void PreviousHistory(
        object sender,
        RoutedEventArgs e)
    {
        LoadHistoryPage(
            historyOffset - HistoryPageSize);
    }

    private void NextHistory(
        object sender,
        RoutedEventArgs e)
    {
        LoadHistoryPage(
            historyOffset + HistoryPageSize);
    }
}

// DISPLAY CONVERTER
// Changes the displayed habitat name without changing
// the actual habitat object or its identifier.

public sealed class HabitatNameDisplayConverter : IValueConverter
{
    public object Convert(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        return MainWindow.FormatHabitatName(value as string);
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
