
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using AquaGuard.Core;

namespace AquaGuard.Components;

public partial class ThresholdEditorView : UserControl
{
    private Hub? hub;
    private string? habitatId;

    private readonly Dictionary<string, List<ThresholdRow>>
        rowsByHabitat = new();

    private readonly Dictionary<string, DateTimeOffset>
        savedTimes = new();

    public ThresholdEditorView()
    {
        InitializeComponent();
    }

    internal void LoadHabitat(Hub source, Habitat? habitat)
    {
        hub = source;
        habitatId = habitat?.HabitatId;

        ThresholdRows.ItemsSource = null;

        EmptyMessage.Visibility = Visibility.Collapsed;

        if (habitat is null)
        {
            ShowEmptyMessage("Select a habitat.");
            UpdateTimestamp();
            return;
        }

        if (!rowsByHabitat.TryGetValue(habitatId!, out var rows))
        {
            rows = habitat.Sensors
                .OrderBy(sensor => SensorOrder(sensor.DeviceId))
                .Select(sensor =>
                {
                    var details = SensorDetails(sensor.DeviceId);

                    return new ThresholdRow(
                        sensor.DeviceId,
                        details.Name,
                        details.Unit,
                        source.GetSensorThresholds(
                            habitat.HabitatId,
                            sensor.DeviceId));
                })
                .ToList();

            rowsByHabitat[habitatId!] = rows;
        }

        ThresholdRows.ItemsSource = rows;

        if (rows.Count == 0)
            ShowEmptyMessage("No sensors configured for this habitat.");

        UpdateTimestamp();
    }

    private void SaveRow(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ThresholdRow row } ||
            hub is null ||
            habitatId is null ||
            !row.CanSave ||
            !row.TryGetThresholds(out var thresholds) ||
            thresholds is null)
        {
            return;
        }

        if (!rowsByHabitat.TryGetValue(habitatId, out var rows) ||
            !rows.Contains(row))
        {
            return;
        }

        try
        {
            hub.SetSensorThresholds(
                habitatId,
                row.DeviceId,
                thresholds);

            row.MarkSaved(thresholds);

            savedTimes[habitatId] = DateTimeOffset.UtcNow;

            UpdateTimestamp();
        }
        catch (Exception ex) when (
            ex is IOException or
            UnauthorizedAccessException or
            ArgumentException or
            InvalidOperationException or
            KeyNotFoundException)
        {
            row.SetSaveError(
                $"Could not save thresholds: {ex.Message}");
        }
    }

    private void DiscardRow(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ThresholdRow row })
            row.Discard();
    }

    private void UpdateTimestamp()
    {
        LastSaved.Text =
            habitatId is not null &&
            savedTimes.TryGetValue(habitatId, out var time)
                ? $"Last saved: {time.ToLocalTime():dd MMM yyyy, HH:mm:ss}"
                : "Last saved: Not recorded this session";
    }

    private void ShowEmptyMessage(string message)
    {
        EmptyMessage.Text = message;
        EmptyMessage.Visibility = Visibility.Visible;
    }

    private static int SensorOrder(string id) => id switch
    {
        "temperature" => 0,
        "ph" => 1,
        "oxygen" => 2,
        "salinity" => 3,
        "flow" => 4,
        _ => 99
    };

    private static (string Name, string Unit)
        SensorDetails(string id) => id switch
        {
            "temperature" => ("Temperature", "°C"),
            "ph" => ("pH", "Unitless"),
            "oxygen" => ("Dissolved oxygen", "mg/L"),
            "salinity" => ("Salinity", "ppt"),
            "flow" => ("Water flow", "L/min"),
            _ => (id, "")
        };

    public sealed class ThresholdRow : INotifyPropertyChanged
    {
        private SensorThresholds? saved;
        private readonly string[] values = new string[4];
        private string? saveError;

        public string DeviceId { get; }
        public string Name { get; }
        public string Unit { get; }

        public bool SaveSucceeded { get; private set; }

        public string WarningLowLabel => $"{Name} warning low";
        public string NormalLowLabel => $"{Name} normal low";
        public string NormalHighLabel => $"{Name} normal high";
        public string WarningHighLabel => $"{Name} warning high";
        public string SaveLabel => $"Save {Name} thresholds";
        public string DiscardLabel => $"Discard {Name} changes";

        public string WarningLow
        {
            get => values[0];
            set => SetValue(0, value);
        }

        public string NormalLow
        {
            get => values[1];
            set => SetValue(1, value);
        }

        public string NormalHigh
        {
            get => values[2];
            set => SetValue(2, value);
        }

        public string WarningHigh
        {
            get => values[3];
            set => SetValue(3, value);
        }

        public string ConfigurationStatus =>
            saved is null ? "Not configured" : "";

        public bool IsDirty
        {
            get
            {
                string[] original = GetSavedValues();

                return values.Where((value, index) =>
                    !Equivalent(value, original[index])).Any();
            }
        }

        public bool CanSave =>
            IsDirty && TryGetThresholds(out _);

        public bool HasError =>
            saveError is not null ||
            (IsDirty && !TryGetThresholds(out _));

        public string Feedback
        {
            get
            {
                if (saveError is not null)
                    return saveError;

                if (IsDirty && !TryGetThresholds(out _))
                {
                    return values.Any(value => !TryParse(value, out _))
                        ? "Enter a valid number in all four fields."
                        : "Required order: Warning low ≤ Normal low ≤ Normal high ≤ Warning high.";
                }

                return SaveSucceeded
                    ? "Thresholds saved successfully."
                    : "";
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        internal ThresholdRow(
            string deviceId,
            string name,
            string unit,
            SensorThresholds? thresholds)
        {
            DeviceId = deviceId;
            Name = name;
            Unit = unit;
            saved = thresholds;

            Discard();
        }

        private void SetValue(int index, string value)
        {
            if (values[index] == value)
                return;

            values[index] = value;
            saveError = null;
            SaveSucceeded = false;

            NotifyChanged();
        }

        internal bool TryGetThresholds(
            out SensorThresholds? thresholds)
        {
            thresholds = null;

            if (!TryParse(WarningLow, out double warningLow) ||
                !TryParse(NormalLow, out double normalLow) ||
                !TryParse(NormalHigh, out double normalHigh) ||
                !TryParse(WarningHigh, out double warningHigh))
            {
                return false;
            }

            var candidate = new SensorThresholds
            {
                WarningLow = warningLow,
                NormalLow = normalLow,
                NormalHigh = normalHigh,
                WarningHigh = warningHigh
            };

            if (!candidate.IsValid)
                return false;

            thresholds = candidate;

            return true;
        }

        internal void MarkSaved(SensorThresholds thresholds)
        {
            saved = thresholds;
            saveError = null;
            SaveSucceeded = true;

            Array.Copy(GetSavedValues(), values, 4);

            NotifyChanged();
        }

        internal void SetSaveError(string message)
        {
            saveError = message;
            SaveSucceeded = false;

            NotifyChanged();
        }

        internal void Discard()
        {
            Array.Copy(GetSavedValues(), values, 4);

            saveError = null;
            SaveSucceeded = false;

            NotifyChanged();
        }

        private string[] GetSavedValues()
        {
            return saved is null
                ? ["", "", "", ""]
                :
                [
                    Format(saved.WarningLow),
                    Format(saved.NormalLow),
                    Format(saved.NormalHigh),
                    Format(saved.WarningHigh)
                ];
        }

        private static string Format(double value) =>
            value.ToString("G", CultureInfo.CurrentCulture);

        private static bool TryParse(string value, out double number) =>
            double.TryParse(
                value,
                NumberStyles.Float,
                CultureInfo.CurrentCulture,
                out number)
            && double.IsFinite(number);

        private static bool Equivalent(string first, string second)
        {
            return first.Trim() == second.Trim() ||
                (TryParse(first, out double a) &&
                 TryParse(second, out double b) &&
                 a == b);
        }

        private void NotifyChanged()
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(string.Empty));
        }
    }
}
