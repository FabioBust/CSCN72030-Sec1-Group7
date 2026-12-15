using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AquaGuard.Components;
using AquaGuard.Core;
using AquaGuard.Data;

namespace AquaGuard.Tests;

[TestClass]
[DoNotParallelize]
public sealed class AdditionalCoverageTests
{
    private static T Find<T>(FrameworkElement view, string name)
        where T : FrameworkElement
        => view.FindName(name) as T
            ?? throw new InvalidOperationException($"Could not find control: {name}");

    private static string Text(FrameworkElement view, string name)
        => Find<TextBlock>(view, name).Text;

    private static void Click(FrameworkElement view, string name)
        => Find<Button>(view, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static HabitatMonitoringView CreateMonitoringView()
    {
        var view = new HabitatMonitoringView();
        var trend = Find<Canvas>(view, "TrendCanvas");
        var threshold = Find<Canvas>(view, "ThresholdCanvas");
        trend.Measure(new Size(600, 166));
        trend.Arrange(new Rect(0, 0, 600, 166));
        threshold.Measure(new Size(400, 48));
        threshold.Arrange(new Rect(0, 0, 400, 48));
        view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        return view;
    }

    private static HabitatMonitoringView.ThresholdRange Range() => new(15, 20, 25, 30);

    private static AuthenticationService StaffAuthentication()
    {
        const string code = "coverage-test-code";
        var auth = new AuthenticationService(Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(code))));
        Assert.IsTrue(auth.TrySignIn(code));
        return auth;
    }

    [STATestMethod]
    public void MonitoringDisplaysNormalAndAbnormalReadings()
    {
        var view = CreateMonitoringView();
        var scenarios = new[]
        {
            (22d, "Normal", "within the normal range"),
            (17d, "Warning", "Below the normal range"),
            (27d, "Warning", "Above the normal range"),
            (10d, "Critical", "Below the lower warning limit"),
            (35d, "Critical", "Above the upper warning limit"),
            (22d, "Unknown", "Current classification")
        };
        foreach (var (value, status, description) in scenarios)
        {
            view.UpdateCurrentReading("Temperature", value, "C", status, "12:00 UTC", Range());
            Assert.AreEqual("Temperature", Text(view, "CurrentSensorName"));
            Assert.AreEqual(status, Text(view, "CurrentStatus"));
            Assert.AreEqual("C", Text(view, "CurrentUnit"));
            StringAssert.Contains(Text(view, "ThresholdDescription"), description);
        }
    }

    [STATestMethod]
    public void MonitoringHandlesMissingInvalidAndUnconfiguredReadings()
    {
        var view = CreateMonitoringView();
        foreach (double? value in new double?[] { null, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            view.UpdateCurrentReading("Temperature", value, "C", "No Data", "Unavailable", Range());
            Assert.AreEqual("\u2014", Text(view, "CurrentValue"));
            StringAssert.Contains(Text(view, "TrendDirection"), "unavailable");
        }
        view.UpdateCurrentReading("Temperature", 22, "C", "Unconfigured", "12:00 UTC", null);
        StringAssert.Contains(Text(view, "ThresholdDescription"), "not been configured");
        view.UpdateCurrentReading("Temperature", 22, "C", "Unconfigured", "",
            new HabitatMonitoringView.ThresholdRange(30, 20, 10, 5));
        StringAssert.Contains(Text(view, "ThresholdDescription"), "not been configured");
    }

    [STATestMethod]
    public void MonitoringFiltersHistoryAndPreservesRecordingGaps()
    {
        var view = CreateMonitoringView();
        view.UpdateCurrentReading("Temperature", 24, "C", "Normal", "", Range());
        var now = DateTimeOffset.UtcNow;
        view.UpdateHistory(
            [new(now.AddMinutes(-10), 99), new(now.AddSeconds(-8), 20),
             new(now.AddSeconds(-6), 21), new(now, 24),
             new(now.AddSeconds(1), 99), new(now.AddSeconds(-1), double.NaN)], [], now);
        StringAssert.Contains(Text(view, "ChartStatus"), "3 recorded readings");
        StringAssert.Contains(Text(view, "TrendDirection"), "Rising");
        var canvas = Find<Canvas>(view, "TrendCanvas");
        var segments = canvas.Children.OfType<System.Windows.Shapes.Polyline>().ToArray();
        Assert.HasCount(1, segments);
        Assert.HasCount(2, segments[0].Points);
        Assert.IsTrue(canvas.Children.OfType<System.Windows.Shapes.Ellipse>().Any());
    }

    [STATestMethod]
    public void MonitoringIdentifiesRisingFallingAndStableTrends()
    {
        var view = CreateMonitoringView();
        view.UpdateCurrentReading("Temperature", 22, "C", "Normal", "", Range());
        foreach (var (first, last, expected) in new[]
        {
            (20d, 24d, "Rising"), (24d, 20d, "Falling"), (22d, 22d, "No net change")
        })
        {
            var now = DateTimeOffset.UtcNow;
            view.UpdateHistory([new(now.AddSeconds(-2), first), new(now, last)], [], now);
            StringAssert.Contains(Text(view, "TrendDirection"), expected);
        }
        var timestamp = DateTimeOffset.UtcNow;
        view.UpdateHistory([new(timestamp, 22)], [], timestamp);
        StringAssert.Contains(Text(view, "TrendDirection"), "Collecting");
        view.UpdateHistory([new(timestamp.AddSeconds(-40), 21), new(timestamp.AddSeconds(-30), 22)], [], timestamp);
        StringAssert.Contains(Text(view, "TrendDirection"), "Recent recorded data unavailable");
    }

    [STATestMethod]
    public void MonitoringFormatsEventsAndLimitsRecentEventCount()
    {
        var view = CreateMonitoringView();
        view.UpdateHistory([], [
            new("12:00", "Temperature \u2014 raised", "Critical", Brushes.Red),
            new("12:01", "Temperature \u2014 updated", "Warning", Brushes.Orange),
            new("12:02", "Temperature \u2014 cleared", "Normal", Brushes.Green),
            new("12:03", "Temperature \u2014 custom", "Unknown", Brushes.Gray),
            new("12:04", "Extra event", "Normal", Brushes.Green)
        ], DateTimeOffset.UtcNow);
        var events = Find<ItemsControl>(view, "RecentEvents").Items.Cast<HabitatMonitoringView.SensorEvent>().ToArray();
        Assert.AreEqual(4, events.Length);
        Assert.AreEqual("Temperature: Critical alarm raised", events[0].Description);
        Assert.AreEqual("Temperature: alarm updated to Warning", events[1].Description);
        Assert.AreEqual("Cleared", events[2].Status);
        Assert.AreEqual("Temperature: custom", events[3].Description);
    }

    [STATestMethod]
    public void MonitoringDisplaysEmptyHistoryAndDatabaseErrors()
    {
        var view = CreateMonitoringView();
        view.UpdateHistory([], [], DateTimeOffset.UtcNow);
        StringAssert.Contains(Text(view, "ChartStatus"), "No recorded readings");
        StringAssert.Contains(Text(view, "EventsStatus"), "No recorded alarm events");
        const string error = "Recorded history is currently unavailable.";
        view.UpdateHistory([], [], DateTimeOffset.UtcNow, error);
        Assert.AreEqual(error, Text(view, "ChartStatus"));
        Assert.AreEqual(error, Text(view, "EventsStatus"));
    }

    [STATestMethod]
    public void MonitoringUpdatesSensorSelectionAndTimeRanges()
    {
        var view = CreateMonitoringView();
        Assert.AreEqual("temperature", view.SelectedDeviceId);
        int notifications = 0;
        view.SelectionUpdated += (_, _) => notifications++;
        var tabs = Find<WrapPanel>(view, "SensorTabs");
        var ph = tabs.Children.OfType<Button>().Single(button => Equals(button.CommandParameter, "ph"));
        ph.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.AreEqual("ph", view.SelectedDeviceId);
        Assert.AreEqual("Selected", ph.Tag);
        Assert.AreEqual(1, notifications);
        ph.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.AreEqual(1, notifications);
        var combo = Find<ComboBox>(view, "TimeRangeSelection");
        int[] expectedMinutes = [1, 5, 15, 30];
        for (int index = 0; index < expectedMinutes.Length; index++)
        {
            combo.SelectedIndex = index;
            Assert.AreEqual(expectedMinutes[index], view.SelectedMinutes);
        }
    }

    [STATestMethod]
    public void MonitoringInsightsReportSensorCounts()
    {
        var view = CreateMonitoringView();
        view.UpdateInsights(0, 0, 0, 0);
        StringAssert.Contains(Text(view, "CriticalInsight"), "No sensors");
        StringAssert.Contains(Text(view, "WarningInsight"), "No sensors");
        view.UpdateInsights(1, 1, 2, 3);
        StringAssert.Contains(Text(view, "CriticalInsight"), "1 sensor");
        StringAssert.Contains(Text(view, "WarningInsight"), "1 sensor");
        StringAssert.Contains(Text(view, "DataInsight"), "2 unavailable");
        StringAssert.Contains(Text(view, "DataInsight"), "3 unconfigured");
        view.UpdateInsights(3, 4, 0, 0);
        StringAssert.Contains(Text(view, "CriticalInsight"), "3 sensors");
        StringAssert.Contains(Text(view, "WarningInsight"), "4 sensors");
    }

    [TestMethod]
    public void ThresholdEditorValidatesDiscardsAndSavesRowChanges()
    {
        var thresholds = new SensorThresholds { WarningLow = 15, NormalLow = 20, NormalHigh = 25, WarningHigh = 30 };
        var row = new ThresholdEditorView.ThresholdRow("temperature", "Temperature", "C", thresholds);
        Assert.IsFalse(row.IsDirty);
        Assert.IsFalse(row.CanSave);
        Assert.IsFalse(row.HasError);
        row.NormalLow = "invalid";
        Assert.IsTrue(row.IsDirty);
        Assert.IsTrue(row.HasError);
        Assert.IsFalse(row.CanSave);
        StringAssert.Contains(row.Feedback, "valid number");
        row.NormalLow = "40";
        Assert.IsFalse(row.CanSave);
        StringAssert.Contains(row.Feedback, "Required order");
        row.NormalLow = "21";
        Assert.IsTrue(row.CanSave);
        Assert.IsTrue(row.TryGetThresholds(out var updated));
        Assert.IsNotNull(updated);
        row.MarkSaved(updated!);
        Assert.IsTrue(row.SaveSucceeded);
        Assert.IsFalse(row.IsDirty);
        StringAssert.Contains(row.Feedback, "successfully");
        row.WarningHigh = "35";
        Assert.IsTrue(row.IsDirty);
        row.SetSaveError("Simulated save failure");
        Assert.IsTrue(row.HasError);
        row.Discard();
        Assert.AreEqual("30", row.WarningHigh);
        Assert.IsFalse(row.IsDirty);
        Assert.IsFalse(row.HasError);
    }

    [STATestMethod]
    public void StaffNavigationDisplaysOnlyTheSelectedPage()
    {
        string root = Directory.CreateTempSubdirectory("aquaguard-coverage-").FullName;
        try
        {
            var auth = StaffAuthentication();
            var logger = new DataLogger(Path.Combine(root, "history.db"));
            var hub = new Hub(auth, new DataTransitBus(), [], null, logger);
            var window = new MainWindow(auth, hub, logger, null, () => { });
            try
            {
                string[] names = ["Dashboard", "Habitat", "Equipment", "Alarms", "Thresholds", "History"];
                foreach (string selected in names)
                {
                    Click(window, selected + "Nav");
                    foreach (string name in names)
                    {
                        Assert.AreEqual(name == selected ? Visibility.Visible : Visibility.Collapsed,
                            Find<FrameworkElement>(window, name + "Page").Visibility);
                        Assert.AreEqual(name == selected ? "Selected" : null,
                            Find<Button>(window, name + "Nav").Tag);
                    }
                }
                StringAssert.Contains(Text(window, "HistoryStatus"), "Select a configured habitat");
            }
            finally { window.Close(); }
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [STATestMethod]
    public void StaffHistoryFiltersEquipmentAndFeedingEvents()
    {
        string root = Directory.CreateTempSubdirectory("aquaguard-coverage-history-").FullName;
        try
        {
            var auth = StaffAuthentication();
            var logger = new DataLogger(Path.Combine(root, "history.db"));
            var habitat = new Habitat("reef", "Reef");
            var hub = new Hub(auth, new DataTransitBus(), [habitat], null, logger);
            logger.LogEquipmentSetting("reef", "circulation-pump", "speed_percentage", "40");
            logger.LogFeeding("reef", "food-dispenser", DateTimeOffset.UtcNow.AddMinutes(-1));
            var window = new MainWindow(auth, hub, logger, null, () => { });
            try
            {
                Click(window, "HistoryNav");
                var grid = Find<DataGrid>(window, "HistoryRecords");
                // Count the bound records, not the optional new-item placeholder.
                int Count() => grid.ItemsSource?.Cast<object>().Count() ?? 0;
                Assert.AreEqual(2, Count());
                Click(window, "HistoryEquipmentFilter");
                Assert.AreEqual(1, Count());
                Click(window, "HistoryFeedingFilter");
                Assert.AreEqual(1, Count());
                Click(window, "HistoryAlarmFilter");
                Assert.AreEqual(0, Count());
                StringAssert.Contains(Text(window, "HistoryStatus"), "No matching events");
                Click(window, "HistoryAllFilter");
                Assert.AreEqual(2, Count());
            }
            finally { window.Close(); }
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [STATestMethod]
    public void HabitatHistoryWindowPagesRecordsAndHandlesEmptyHistory()
    {
        string root = Directory.CreateTempSubdirectory("aquaguard-coverage-history-window-").FullName;
        try
        {
            var auth = StaffAuthentication();
            var logger = new DataLogger(Path.Combine(root, "history.db"));
            var reef = new Habitat("reef", "Reef");
            var kelp = new Habitat("kelp", "Kelp");
            var hub = new Hub(auth, new DataTransitBus(), [reef, kelp], null, logger);

            var empty = new HabitatHistoryWindow(hub, reef);
            try
            {
                StringAssert.Contains(Text(empty, "Status"), "No history records");
                Assert.IsFalse(Find<Button>(empty, "Newer").IsEnabled);
                Assert.IsFalse(Find<Button>(empty, "Older").IsEnabled);
            }
            finally { empty.Close(); }

            var start = DateTimeOffset.UtcNow.AddMinutes(-10);
            var readings = Enumerable.Range(0, 101)
                .Select(i => new LoggedSensorReading("reef", "temperature", 20 + i, "C", start.AddSeconds(i)))
                .Append(new LoggedSensorReading("kelp", "temperature", 999, "C", start.AddSeconds(102)))
                .ToArray();
            logger.LogSensorReadings(readings);

            var window = new HabitatHistoryWindow(hub, reef);
            try
            {
                Assert.AreEqual("Reef history", window.Title);
                var records = Find<ListView>(window, "Records");
                var newer = Find<Button>(window, "Newer");
                var older = Find<Button>(window, "Older");
                HabitatHistoryEntry[] Rows() => records.ItemsSource.Cast<HabitatHistoryEntry>().ToArray();

                Assert.AreEqual(100, Rows().Length);
                Assert.AreEqual(120d, double.Parse(Rows()[0].Value, System.Globalization.CultureInfo.InvariantCulture));
                Assert.IsFalse(newer.IsEnabled);
                Assert.IsTrue(older.IsEnabled);
                StringAssert.Contains(Text(window, "Status"), "newest first");

                Click(window, "Older");
                Assert.AreEqual(1, Rows().Length);
                Assert.AreEqual(20d, double.Parse(Rows()[0].Value, System.Globalization.CultureInfo.InvariantCulture));
                Assert.IsTrue(newer.IsEnabled);
                Assert.IsFalse(older.IsEnabled);
                StringAssert.Contains(Text(window, "Status"), "101");

                Click(window, "Newer");
                Assert.AreEqual(100, Rows().Length);
                Assert.IsFalse(newer.IsEnabled);
                Assert.IsTrue(older.IsEnabled);
            }
            finally { window.Close(); }
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
