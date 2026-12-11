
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

    // SENSOR MONITORING

    private void ShowReadings()
    {
        latestReadings = hub.PollHabitatSensors();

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
        ShowSelectedReadings();

        var heater = SelectedHabitat?.Equipment
            .OfType<HeaterChiller>()
            .SingleOrDefault();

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

        var feeder = SelectedHabitat?.Equipment
            .OfType<FoodDispenser>()
            .SingleOrDefault();

        FeederToggle.IsEnabled =
            feeder is not null;

        FeederToggle.Content =
            feeder?.IsEnabled == true
                ? "Disable food dispenser"
                : "Enable food dispenser";

        var pump = SelectedHabitat?.Equipment
            .OfType<CirculationPump>()
            .SingleOrDefault();

        PumpToggle.IsEnabled =
            PumpSpeed.IsEnabled =
            PumpApply.IsEnabled =
                pump is not null;

        PumpToggle.Content =
            pump?.IsOn == true
                ? "Turn pump off"
                : "Turn pump on";

        PumpSpeed.Text =
            pump?.SpeedPercentage
                .ToString(CultureInfo.CurrentCulture)
            ?? "";

        var filter = SelectedHabitat?.Equipment
            .OfType<FilterSystem>()
            .SingleOrDefault();

        FilterToggle.IsEnabled =
            filter is not null;

        FilterToggle.Content =
            filter?.IsOn == true
                ? "Turn filter off"
                : "Turn filter on";

        var aerator = SelectedHabitat?.Equipment
            .OfType<Aerator>()
            .SingleOrDefault();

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
            aerator?.OutputPercentage
                .ToString(CultureInfo.CurrentCulture)
            ?? "";

        SetEquipmentFeedback("", null);

        ThresholdEditor.LoadHabitat(hub, SelectedHabitat);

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
                target,
                logger);

            HeaterTarget.Text =
                target.ToString(
                    "0.0",
                    CultureInfo.CurrentCulture);

            SetEquipmentFeedback(
                $"{heater.Name} target: {target:0.0} °C.",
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

        if (!TryApplyLoggedChange(
            feeder.Name,
            () => hub.SetEquipmentPower(
                habitat.HabitatId,
                feeder.DeviceId,
                !feeder.IsEnabled)))
        {
            return;
        }

        FeederToggle.Content =
            feeder.IsEnabled
                ? "Disable food dispenser"
                : "Enable food dispenser";

        SetEquipmentFeedback(
            $"{feeder.Name}: " +
            $"{(feeder.IsEnabled ? "enabled" : "disabled")}.",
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

        if (!TryApplyLoggedChange(
            pump.Name,
            () => hub.SetEquipmentPower(
                habitat.HabitatId,
                pump.DeviceId,
                !pump.IsOn)))
        {
            return;
        }

        PumpToggle.Content =
            pump.IsOn
                ? "Turn pump off"
                : "Turn pump on";

        PumpSpeed.Text =
            pump.SpeedPercentage
                .ToString(
                    CultureInfo.CurrentCulture);

        SetEquipmentFeedback(
            $"{pump.Name}: " +
            $"{(pump.IsOn ? "on" : "off")}.",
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
            PumpSpeed.Text =
                pump.SpeedPercentage
                    .ToString(
                        CultureInfo.CurrentCulture);

            PumpToggle.Content =
                pump.IsOn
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

        if (!TryApplyLoggedChange(
            filter.Name,
            () => hub.SetEquipmentPower(
                habitat.HabitatId,
                filter.DeviceId,
                !filter.IsOn)))
        {
            return;
        }

        FilterToggle.Content =
            filter.IsOn
                ? "Turn filter off"
                : "Turn filter on";

        SetEquipmentFeedback(
            $"{filter.Name}: " +
            $"{(filter.IsOn ? "on" : "off")}.",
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

        if (!TryApplyLoggedChange(
            aerator.Name,
            () => hub.SetEquipmentPower(
                habitat.HabitatId,
                aerator.DeviceId,
                !aerator.IsOn)))
        {
            return;
        }

        AeratorToggle.Content =
            aerator.IsOn
                ? "Turn aerator off"
                : "Turn aerator on";

        AeratorOutput.Text =
            aerator.OutputPercentage
                .ToString(
                    CultureInfo.CurrentCulture);

        SetEquipmentFeedback(
            $"{aerator.Name}: " +
            $"{(aerator.IsOn ? "on" : "off")}.",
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
            AeratorToggle.Content =
                aerator.IsOn
                    ? "Turn aerator off"
                    : "Turn aerator on";

            AeratorOutput.Text =
                aerator.OutputPercentage
                    .ToString(
                        CultureInfo.CurrentCulture);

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
