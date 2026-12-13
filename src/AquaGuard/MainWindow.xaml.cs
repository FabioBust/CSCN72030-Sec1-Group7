
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AquaGuard.Core;
using AquaGuard.Data;
using AquaGuard.Devices;
using AquaGuard.Devices.Equipment;
using AquaGuard.Models;
using Microsoft.Data.Sqlite;

namespace AquaGuard;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer refresh = new()
    {
        Interval = TimeSpan.FromSeconds(1)
    };

    private readonly Hub hub;
    private readonly DataLogger logger;
    private readonly Action returnToLogin;

    private IReadOnlyList<SensorDisplay> latestReadings = [];

    private readonly Dictionary<DeviceAddress, EquipmentStatusResponse>
        latestEquipmentStatuses = new();

    internal MainWindow(
        AuthenticationService authentication,
        Hub hub,
        DataLogger logger,
        string? sourceError,
        Action returnToLogin)
    {
        authentication.RequireStaff();

        this.hub = hub;
        this.logger = logger;
        this.returnToLogin = returnToLogin;

        InitializeComponent();

        InitializeEquipmentPanel();

        SensorStatus.Text = sourceError ??
            (hub.Habitats.Count == 0
                ? "No habitats configured."
                : "");

        HabitatSelection.ItemsSource = hub.Habitats;

        HabitatSelection.SelectedIndex =
            hub.Habitats.Count == 0 ? -1 : 0;

        UpdateSelection();

        InitializePages();

        refresh.Tick += (_, _) => ShowReadings();

        Loaded += (_, _) =>
        {
            ShowReadings();

            refresh.Start();
        };

        Closed += (_, _) => refresh.Stop();
    }

    private Habitat? SelectedHabitat =>
        HabitatSelection.SelectedItem as Habitat;

    // EQUIPMENT TELEMETRY

    private void PollSelectedEquipment()
    {
        latestEquipmentStatuses.Clear();

        if (SelectedHabitat is not { } habitat)
            return;

        var statuses = hub.PollEquipmentStatuses(
            habitat.HabitatId);

        foreach (var status in statuses)
        {
            latestEquipmentStatuses[status.Address] =
                status;
        }
    }

    private EquipmentStatusResponse? FindEquipmentStatus(
        IDevice? device)
    {
        if (device is null)
            return null;

        var address = new DeviceAddress(
            device.HabitatId,
            device.DeviceId);

        return latestEquipmentStatuses
            .GetValueOrDefault(address);
    }

    private EquipmentStatusResponse? GetSelectedEquipmentStatus<T>()
        where T : class, IDevice
    {
        var device = SelectedHabitat?.Equipment
            .OfType<T>()
            .SingleOrDefault();

        return FindEquipmentStatus(device);
    }

    private EquipmentStatusResponse RefreshDeviceStatus(
        IDevice device)
    {
        var status = hub.GetEquipmentStatus(
            device.HabitatId,
            device.DeviceId);

        latestEquipmentStatuses[status.Address] =
            status;

        return status;
    }

    // SENSOR MONITORING

    private void ShowReadings()
    {
        latestReadings = hub.PollHabitatSensors();

        PollSelectedEquipment();

        RecordReadingFreshness();

        ShowSelectedReadings();

        SensorLoggingStatus.Text =
            hub.SensorLoggingFailed
                ? "Sensor history could not be saved to SQLite."
                : "";

        AlarmStatus.Text = string.Join(" ", new[]
        {
            hub.ThresholdConfigurationFailed
                ? "Some threshold settings could not be loaded."
                : "",

            hub.AlarmLoggingFailed
                ? "Alarm history is waiting for SQLite storage."
                : ""
        }.Where(message => message.Length > 0));
    }

    private void ShowSelectedReadings()
    {
        SensorReadings.ItemsSource =
            GetOrderedReadingsForSelectedHabitat();

        ActiveAlarms.ItemsSource = hub.ActiveAlerts
            .Where(alert =>
                alert.HabitatId ==
                SelectedHabitat?.HabitatId)

            .OrderByDescending(alert =>
                alert.Severity ==
                EnvironmentalSeverity.Critical)

            .ThenByDescending(alert =>
                alert.Timestamp)

            .ToList();

        UpdatePageSummaries();

        RefreshEquipmentPanel();
    }

    // HABITAT SELECTION

    private void SelectHabitat(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (SensorReadings is null ||
            ActiveAlarms is null ||
            ThresholdEditor is null ||
            HeaterTarget is null ||
            CommandFeedback is null)
        {
            return;
        }

        UpdateSelection();

        if (HistoryPage is not null &&
            HistoryPage.Visibility ==
            Visibility.Visible)
        {
            ResetHistory();
        }
    }

    private void UpdateSelection()
    {
        PollSelectedEquipment();

        ShowSelectedReadings();

        var heater =
            GetSelectedEquipmentStatus<HeaterChiller>();

        HeaterTarget.Text =
            heater?.TargetTemperature?
                .ToString(
                    "0.0",
                    CultureInfo.CurrentCulture)
            ?? "";

        HeaterTarget.IsEnabled =
            heater is not null;

        HeaterApply.IsEnabled =
            heater is not null;

        var feeder =
            GetSelectedEquipmentStatus<FoodDispenser>();

        FeederToggle.IsEnabled =
            feeder is not null;

        FeederToggle.Content =
            feeder?.IsEnabled == true
                ? "Disable food dispenser"
                : "Enable food dispenser";

        var pump =
            GetSelectedEquipmentStatus<CirculationPump>();

        PumpToggle.IsEnabled =
            PumpSpeed.IsEnabled =
            PumpApply.IsEnabled =
                pump is not null;

        PumpToggle.Content =
            pump?.IsOn == true
                ? "Turn pump off"
                : "Turn pump on";

        PumpSpeed.Text =
            pump?.Percentage?
                .ToString(CultureInfo.CurrentCulture)
            ?? "";

        var filter =
            GetSelectedEquipmentStatus<FilterSystem>();

        FilterToggle.IsEnabled =
            filter is not null;

        FilterToggle.Content =
            filter?.IsOn == true
                ? "Turn filter off"
                : "Turn filter on";

        var aerator =
            GetSelectedEquipmentStatus<Aerator>();

        AeratorToggle.IsEnabled =
            aerator is not null;

        AeratorToggle.Content =
            aerator?.IsOn == true
                ? "Turn aerator off"
                : "Turn aerator on";

        AeratorOutput.IsEnabled =
            AeratorApply.IsEnabled =
                aerator is not null;

        AeratorOutput.Text =
            aerator?.Percentage?
                .ToString(CultureInfo.CurrentCulture)
            ?? "";

        SetEquipmentFeedback("", null);

        ThresholdEditor.LoadHabitat(
            hub,
            SelectedHabitat);

        UpdateEquipmentPresentation();

        RefreshEquipmentPanel();
    }

    // STAFF NAVIGATION

    private void NavigateDashboard(
        object sender,
        RoutedEventArgs e)
    {
        ShowStaffPage(0);
    }

    private void OpenHabitatClick(
        object sender,
        RoutedEventArgs e)
    {
        ShowStaffPage(1);
    }

    private void OpenEquipmentClick(
        object sender,
        RoutedEventArgs e)
    {
        PollSelectedEquipment();

        ShowStaffPage(2);

        RefreshEquipmentPanel();
    }

    private void OpenAlarmsClick(
        object sender,
        RoutedEventArgs e)
    {
        ShowStaffPage(3);
    }

    private void OpenThresholdsClick(
        object sender,
        RoutedEventArgs e)
    {
        ShowStaffPage(4);
    }

    private void ShowHistory(
        object sender,
        RoutedEventArgs e)
    {
        ShowStaffPage(5);
    }

    // HEATER CONTROL

    private void ApplyTarget(
        object sender,
        RoutedEventArgs e)
    {
        if (SelectedHabitat is not { } habitat ||
            habitat.Equipment.OfType<HeaterChiller>()
                .SingleOrDefault() is not { } heater)
        {
            return;
        }

        string input = HeaterTarget.Text;

        const NumberStyles styles =
            NumberStyles.AllowLeadingSign |
            NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowLeadingWhite |
            NumberStyles.AllowTrailingWhite;

        if (!decimal.TryParse(
            input,
            styles,
            CultureInfo.CurrentCulture,
            out decimal target))
        {
            ShowInvalidTarget(input);

            return;
        }

        try
        {
            hub.SetHeaterTarget(
                habitat.HabitatId,
                heater.DeviceId,
                target);

            var status = RefreshDeviceStatus(heater);

            HeaterTarget.Text =
                status.TargetTemperature?
                    .ToString(
                        "0.0",
                        CultureInfo.CurrentCulture)
                ?? "";

            SetEquipmentFeedback(
                $"{heater.Name} target: " +
                $"{status.TargetTemperature:0.0} °C.",
                true);

            UpdateEquipmentPresentation();

            RefreshEquipmentPanel();
        }
        catch (ArgumentOutOfRangeException)
        {
            ShowInvalidTarget(input);
        }
        catch (SqliteException)
        {
            SetEquipmentFeedback(
                $"Could not log the {heater.Name} change. " +
                "The previous setting was kept.",
                false);

            RefreshEquipmentPanel();
        }
    }

    private void ShowInvalidTarget(string input)
    {
        SetEquipmentFeedback(
            $"Invalid heater/chiller target “{input}”. " +
            "Enter 15.0–32.0 °C in 0.5 °C increments.",
            false);
    }

    // FOOD DISPENSER

    private void ToggleFeeder(
        object sender,
        RoutedEventArgs e)
    {
        if (SelectedHabitat is not { } habitat ||
            habitat.Equipment.OfType<FoodDispenser>()
                .SingleOrDefault() is not { } feeder)
        {
            return;
        }

        var current = RefreshDeviceStatus(feeder);

        if (current.IsEnabled is not bool isEnabled)
            return;

        if (!TryApplyLoggedChange(
            feeder.Name,
            () => hub.SetEquipmentPower(
                habitat.HabitatId,
                feeder.DeviceId,
                !isEnabled)))
        {
            return;
        }

        var status = RefreshDeviceStatus(feeder);

        FeederToggle.Content =
            status.IsEnabled == true
                ? "Disable food dispenser"
                : "Enable food dispenser";

        SetEquipmentFeedback(
            $"{feeder.Name}: " +
            $"{(status.IsEnabled == true ? "enabled" : "disabled")}.",
            true);

        UpdateEquipmentPresentation();

        RefreshEquipmentPanel();
    }

    // MODE SELECTION

    private void BackToLogin(
        object sender,
        RoutedEventArgs e)
    {
        refresh.Stop();

        returnToLogin();

        Close();
    }

    // CIRCULATION PUMP

    private void TogglePump(
        object sender,
        RoutedEventArgs e)
    {
        if (SelectedHabitat is not { } habitat ||
            habitat.Equipment.OfType<CirculationPump>()
                .SingleOrDefault() is not { } pump)
        {
            return;
        }

        var current = RefreshDeviceStatus(pump);

        if (current.IsOn is not bool isOn)
            return;

        if (!TryApplyLoggedChange(
            pump.Name,
            () => hub.SetEquipmentPower(
                habitat.HabitatId,
                pump.DeviceId,
                !isOn)))
        {
            return;
        }

        var status = RefreshDeviceStatus(pump);

        PumpToggle.Content =
            status.IsOn == true
                ? "Turn pump off"
                : "Turn pump on";

        PumpSpeed.Text =
            status.Percentage?
                .ToString(
                    CultureInfo.CurrentCulture)
            ?? "";

        SetEquipmentFeedback(
            $"{pump.Name}: " +
            $"{(status.IsOn == true ? "on" : "off")}.",
            true);

        UpdateEquipmentPresentation();

        RefreshEquipmentPanel();
    }

    private void ApplyPumpSpeed(
        object sender,
        RoutedEventArgs e)
    {
        var pump = SelectedHabitat?.Equipment
            .OfType<CirculationPump>()
            .SingleOrDefault();

        if (ApplyPercentage(
                pump,
                "speed",
                PumpSpeed.Text)
            && pump is not null)
        {
            var status = RefreshDeviceStatus(pump);

            PumpSpeed.Text =
                status.Percentage?
                    .ToString(
                        CultureInfo.CurrentCulture)
                ?? "";

            PumpToggle.Content =
                status.IsOn == true
                    ? "Turn pump off"
                    : "Turn pump on";

            UpdateEquipmentPresentation();

            RefreshEquipmentPanel();
        }
    }

    // FILTER

    private void ToggleFilter(
        object sender,
        RoutedEventArgs e)
    {
        if (SelectedHabitat is not { } habitat ||
            habitat.Equipment.OfType<FilterSystem>()
                .SingleOrDefault() is not { } filter)
        {
            return;
        }

        var current = RefreshDeviceStatus(filter);

        if (current.IsOn is not bool isOn)
            return;

        if (!TryApplyLoggedChange(
            filter.Name,
            () => hub.SetEquipmentPower(
                habitat.HabitatId,
                filter.DeviceId,
                !isOn)))
        {
            return;
        }

        var status = RefreshDeviceStatus(filter);

        FilterToggle.Content =
            status.IsOn == true
                ? "Turn filter off"
                : "Turn filter on";

        SetEquipmentFeedback(
            $"{filter.Name}: " +
            $"{(status.IsOn == true ? "on" : "off")}.",
            true);

        UpdateEquipmentPresentation();

        RefreshEquipmentPanel();
    }

    // AERATOR

    private void ToggleAerator(
        object sender,
        RoutedEventArgs e)
    {
        if (SelectedHabitat is not { } habitat ||
            habitat.Equipment.OfType<Aerator>()
                .SingleOrDefault() is not { } aerator)
        {
            return;
        }

        var current = RefreshDeviceStatus(aerator);

        if (current.IsOn is not bool isOn)
            return;

        if (!TryApplyLoggedChange(
            aerator.Name,
            () => hub.SetEquipmentPower(
                habitat.HabitatId,
                aerator.DeviceId,
                !isOn)))
        {
            return;
        }

        var status = RefreshDeviceStatus(aerator);

        AeratorToggle.Content =
            status.IsOn == true
                ? "Turn aerator off"
                : "Turn aerator on";

        AeratorOutput.Text =
            status.Percentage?
                .ToString(
                    CultureInfo.CurrentCulture)
            ?? "";

        SetEquipmentFeedback(
            $"{aerator.Name}: " +
            $"{(status.IsOn == true ? "on" : "off")}.",
            true);

        UpdateEquipmentPresentation();

        RefreshEquipmentPanel();
    }

    private void ApplyAeratorOutput(
        object sender,
        RoutedEventArgs e)
    {
        var aerator = SelectedHabitat?.Equipment
            .OfType<Aerator>()
            .SingleOrDefault();

        if (ApplyPercentage(
                aerator,
                "output",
                AeratorOutput.Text)
            && aerator is not null)
        {
            var status = RefreshDeviceStatus(aerator);

            AeratorToggle.Content =
                status.IsOn == true
                    ? "Turn aerator off"
                    : "Turn aerator on";

            AeratorOutput.Text =
                status.Percentage?
                    .ToString(
                        CultureInfo.CurrentCulture)
                ?? "";

            UpdateEquipmentPresentation();

            RefreshEquipmentPanel();
        }
    }

    // EQUIPMENT PERCENTAGES

    private bool ApplyPercentage(
        IDevice? device,
        string setting,
        string input)
    {
        if (device is null)
            return false;

        if (!int.TryParse(
                input,
                NumberStyles.Integer,
                CultureInfo.CurrentCulture,
                out int percentage)
            || percentage is < 0 or > 100)
        {
            SetEquipmentFeedback(
                $"Invalid {device.Name} {setting} “{input}”. " +
                "Enter a whole number from 0 to 100.",
                false);

            return false;
        }

        if (!TryApplyLoggedChange(
            device.Name,
            () => hub.SetEquipmentPercentage(
                device.HabitatId,
                device.DeviceId,
                percentage)))
        {
            return false;
        }

        SetEquipmentFeedback(
            $"{device.Name} {setting}: {percentage}%.",
            true);

        return true;
    }

    // SQLITE EQUIPMENT LOGGING

    private bool TryApplyLoggedChange(
        string deviceName,
        Action apply)
    {
        try
        {
            apply();

            return true;
        }
        catch (SqliteException)
        {
            SetEquipmentFeedback(
                $"Could not log the {deviceName} change. " +
                "The previous setting was kept.",
                false);

            RefreshEquipmentPanel();

            return false;
        }
    }
}
