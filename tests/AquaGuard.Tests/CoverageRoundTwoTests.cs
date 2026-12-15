using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using AquaGuard.Components;
using AquaGuard.Core;
using AquaGuard.Data;
using AquaGuard.Devices;
using AquaGuard.Devices.Equipment;
using AquaGuard.Models;

namespace AquaGuard.Tests;

[TestClass]
[DoNotParallelize]
public sealed class CoverageRoundTwoTests
{
    private const string StaffCode = "coverage-round-two";

    private static AuthenticationService Staff()
    {
        var auth = new AuthenticationService(Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(StaffCode))));
        Assert.IsTrue(auth.TrySignIn(StaffCode));
        return auth;
    }

    private static T Find<T>(FrameworkElement view, string name) where T : FrameworkElement
        => view.FindName(name) as T ?? throw new InvalidOperationException($"Missing control: {name}");

    private static string Text(FrameworkElement view, string name) => Find<TextBlock>(view, name).Text;

    private static void Click(FrameworkElement view, string name)
        => Find<Button>(view, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static void WithTemp(Action<string> action)
    {
        string root = Directory.CreateTempSubdirectory("aquaguard-round2-").FullName;
        try { action(root); }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static void WithStaffWindow(AuthenticationService auth, Hub hub, DataLogger logger, Action<MainWindow> action)
    {
        var window = new MainWindow(auth, hub, logger, null, () => { });
        try { action(window); }
        finally { window.Close(); }
    }

    private static SensorThresholds Limits(double warningLow = 15, double normalLow = 20,
        double normalHigh = 25, double warningHigh = 30) => new()
        { WarningLow = warningLow, NormalLow = normalLow, NormalHigh = normalHigh, WarningHigh = warningHigh };

    private sealed record TestSensor(string DeviceId, string HabitatId, string Name) : IDevice;

    [STATestMethod]
    public void StaffControlsApplyAndRejectSettingsAndPersistOnlyAcceptedChanges()
    {
        WithTemp(root =>
        {
            var auth = Staff();
            var logger = new DataLogger(Path.Combine(root, "history.db"));
            var habitat = new Habitat("reef", "Reef");
            var pump = new CirculationPump("circulation-pump", "reef", "Pump");
            var aerator = new Aerator("aerator", "reef", "Aerator");
            var filter = new FilterSystem("filter-system", "reef", "Filter");
            var heater = new HeaterChiller("heater-chiller", "reef", "Heater");
            var feeder = new FoodDispenser("food-dispenser", "reef", "Feeder");
            feeder.SetEnabled(false);
            habitat.AddEquipment(pump);
            habitat.AddEquipment(aerator);
            habitat.AddEquipment(filter);
            habitat.AddEquipment(heater);
            habitat.AddEquipment(feeder);
            var empty = new Habitat("empty", "Empty");
            var hub = new Hub(auth, new DataTransitBus(), [habitat, empty], null, logger);
            WithStaffWindow(auth, hub, logger, window =>
            {
                Find<ComboBox>(window, "HabitatSelection").SelectedItem = habitat;
                Click(window, "EquipmentNav");
                Click(window, "PumpToggle"); Assert.IsTrue(pump.IsOn);
                Click(window, "PumpToggle"); Assert.IsFalse(pump.IsOn);
                Click(window, "AeratorToggle"); Assert.IsTrue(aerator.IsOn);
                Click(window, "AeratorToggle"); Assert.IsFalse(aerator.IsOn);
                Click(window, "FilterToggle"); Assert.IsTrue(filter.IsOn);
                Click(window, "FilterToggle"); Assert.IsFalse(filter.IsOn);
                Click(window, "FeederToggle"); Assert.IsTrue(feeder.IsEnabled);
                Click(window, "FeederToggle"); Assert.IsFalse(feeder.IsEnabled);

                var output = Find<TextBox>(window, "AeratorOutput");
                output.Text = "55";
                Click(window, "AeratorApply");
                Assert.AreEqual(55, aerator.OutputPercentage);
                StringAssert.Contains(Text(window, "CommandFeedback"), "55%");
                foreach (string invalid in new[] { "invalid", "-1", "101" })
                {
                    output.Text = invalid;
                    Click(window, "AeratorApply");
                    Assert.AreEqual(55, aerator.OutputPercentage);
                    StringAssert.Contains(Text(window, "CommandFeedback"), "Invalid");
                }

                var target = Find<TextBox>(window, "HeaterTarget");
                target.Text = 24.5m.ToString(CultureInfo.CurrentCulture);
                Click(window, "HeaterApply");
                Assert.AreEqual(24.5m, heater.TargetTemperature);
                foreach (string invalid in new[] { "invalid", "33", 24.25m.ToString(CultureInfo.CurrentCulture) })
                {
                    target.Text = invalid;
                    Click(window, "HeaterApply");
                    Assert.AreEqual(24.5m, heater.TargetTemperature);
                    StringAssert.Contains(Text(window, "CommandFeedback"), "Invalid heater/chiller target");
                }

                var history = hub.ReadHabitatHistory("reef", DateTimeOffset.UtcNow, 0, 100);
                Assert.HasCount(10, history);
                Assert.AreEqual("55", history.Single(x => x.Setting == "output_percentage").Value);
                Assert.AreEqual("24.5", history.Single(x => x.Setting == "target_temperature_c").Value);

                Find<ComboBox>(window, "HabitatSelection").SelectedItem = empty;
                Assert.IsFalse(Find<Button>(window, "HeaterApply").IsEnabled);
                Assert.IsFalse(Find<Button>(window, "PumpToggle").IsEnabled);
                Assert.IsFalse(Find<Button>(window, "FeederToggle").IsEnabled);
                Assert.HasCount(0, hub.ReadHabitatHistory("empty", DateTimeOffset.UtcNow, 0, 100));
            });
        });
    }

    [STATestMethod]
    public void StaffControlsPreserveEquipmentStateWhenDatabaseCannotRecordChanges()
    {
        WithTemp(root =>
        {
            string path = Path.Combine(root, "invalid.db");
            File.WriteAllText(path, "This is not a SQLite database.");
            var logger = new DataLogger(path);
            var auth = Staff();
            var habitat = new Habitat("reef", "Reef");
            var pump = new CirculationPump("pump", "reef", "Pump");
            var heater = new HeaterChiller("heater", "reef", "Heater");
            heater.SetTargetTemperature(22m);
            habitat.AddEquipment(pump);
            habitat.AddEquipment(heater);
            var hub = new Hub(auth, new DataTransitBus(), [habitat], null, logger);
            WithStaffWindow(auth, hub, logger, window =>
            {
                Click(window, "EquipmentNav");
                Click(window, "PumpToggle");
                Assert.IsFalse(pump.IsOn);
                StringAssert.Contains(Text(window, "CommandFeedback"), "previous setting was kept");
                Find<TextBox>(window, "HeaterTarget").Text = "24";
                Click(window, "HeaterApply");
                Assert.AreEqual(22m, heater.TargetTemperature);
                StringAssert.Contains(Text(window, "CommandFeedback"), "previous setting was kept");
                Click(window, "HistoryNav");
                StringAssert.Contains(Text(window, "HistoryStatus"), "History unavailable");
                Assert.IsFalse(Find<Button>(window, "HistoryNextButton").IsEnabled);
                Click(window, "HabitatNav");
                var monitoring = Find<HabitatMonitoringView>(window, "MonitoringView");
                StringAssert.Contains(Text(monitoring, "ChartStatus"), "currently unavailable");
            });
        });
    }

    [STATestMethod]
    public void DashboardMonitoringCombinesLiveReadingsWithPersistedHistoryAndAlarms()
    {
        WithTemp(root =>
        {
            var logger = new DataLogger(Path.Combine(root, "history.db"));
            var auth = Staff();
            var habitat = new Habitat("reef", "Reef");
            foreach (string id in new[] { "temperature", "ph", "oxygen", "salinity", "flow" })
                habitat.AddSensor(new TestSensor(id, "reef", id));
            var hub = new Hub(auth, new DataTransitBus(), [habitat], null, logger);
            hub.RegisterSensorInput("reef", "temperature", () => 10, "C", Limits());
            hub.RegisterSensorInput("reef", "ph", () => 5.5, "pH", Limits(5, 6, 8, 9));
            hub.RegisterSensorInput("reef", "oxygen", () => 7, "mg/L");
            hub.RegisterSensorInput("reef", "salinity", () => 22, "ppt", Limits());
            // Flow intentionally has no registered endpoint.
            var now = DateTimeOffset.UtcNow;
            logger.LogSensorReadings([
                new("reef", "temperature", 21, "C", now.AddSeconds(-8)),
                new("reef", "temperature", 20, "C", now.AddSeconds(-6)),
                new("reef", "temperature", 99, "C", now.AddMinutes(-40)),
                new("other", "temperature", 99, "C", now.AddSeconds(-4))]);
            WithStaffWindow(auth, hub, logger, window =>
            {
                window.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Assert.AreEqual("1", Text(window, "CriticalCount"));
                Assert.AreEqual("1", Text(window, "WarningCount"));
                Assert.AreEqual("1", Text(window, "NoDataCount"));
                StringAssert.Contains(Text(window, "MissingDataText"), "no configured classification");

                Click(window, "HabitatNav");
                var monitoring = Find<HabitatMonitoringView>(window, "MonitoringView");
                Assert.AreEqual("Critical", Text(monitoring, "CurrentStatus"));
                StringAssert.Contains(Text(monitoring, "ChartStatus"), "3 recorded readings");
                Assert.AreEqual(2, Find<ItemsControl>(monitoring, "RecentEvents").Items.Count);
                StringAssert.Contains(Text(monitoring, "CriticalInsight"), "1 sensor");
                StringAssert.Contains(Text(monitoring, "WarningInsight"), "1 sensor");

                var tabs = Find<WrapPanel>(monitoring, "SensorTabs");
                foreach (var (id, expected) in new[]
                { ("ph", "Warning"), ("oxygen", "Unconfigured"), ("salinity", "Normal"), ("flow", "No Data") })
                {
                    tabs.Children.OfType<Button>().Single(b => Equals(b.CommandParameter, id))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.AreEqual(expected, Text(monitoring, "CurrentStatus"));
                }
                StringAssert.Contains(Text(monitoring, "CurrentTimestamp"), "unavailable");
                var reading = Find<ListView>(window, "SensorReadings").Items.Cast<SensorDisplay>()
                    .Single(r => r.DeviceId == "temperature");
                var details = window.GetSensorCardDetails(reading);
                StringAssert.Contains(details.Range, "Normal:");
                StringAssert.Contains(details.Updated, "Updated");
                var unavailable = window.GetSensorCardDetails(reading with { Value = null });
                StringAssert.Contains(unavailable.Updated, "Last valid:");
                window.InspectEnvironmentalAlarm(hub.ActiveAlerts.Single(a => a.DeviceId == "temperature"));
                Assert.AreEqual(Visibility.Visible, Find<FrameworkElement>(window, "HabitatPage").Visibility);
            });
        });
    }

    [STATestMethod]
    public void HistoryPagePaginatesAndFormatsDifferentEventTypes()
    {
        WithTemp(root =>
        {
            var auth = Staff();
            var logger = new DataLogger(Path.Combine(root, "history.db"));
            var habitat = new Habitat("reef", "Reef");
            var hub = new Hub(auth, new DataTransitBus(), [habitat], null, logger);
            var now = DateTimeOffset.UtcNow;
            for (int i = 0; i < 101; i++)
                logger.LogFeeding("reef", "food-dispenser", now.AddMinutes(-i - 1));
            logger.LogFeeding("other", "food-dispenser", now.AddMinutes(-1));
            logger.LogEquipmentSetting("reef", "circulation-pump", "power", "On");
            logger.LogEquipmentSetting("reef", "filter-system", "power", "Off");
            logger.LogEquipmentSetting("reef", "aerator", "output_percentage", "55");
            logger.LogEquipmentSetting("reef", "heater-chiller", "target_temperature_c", "24.5");
            logger.LogEquipmentSetting("reef", "food-dispenser", "enabled", "On");
            logger.LogEquipmentSetting("reef", "food-dispenser", "enabled", "Off");
            logger.LogAlarmTransitions([
                new("reef", "temperature", "Raised", EnvironmentalSeverity.Critical, now),
                new("reef", "ph", "Raised", EnvironmentalSeverity.Warning, now),
                new("reef", "temperature", "Resolved", EnvironmentalSeverity.Normal, now)]);
            WithStaffWindow(auth, hub, logger, window =>
            {
                Click(window, "HistoryNav");
                Click(window, "HistoryFeedingFilter");
                var grid = Find<DataGrid>(window, "HistoryRecords");
                Assert.AreEqual(100, grid.Items.Count);
                Assert.IsTrue(Find<Button>(window, "HistoryNextButton").IsEnabled);
                Click(window, "HistoryNextButton");
                Assert.AreEqual(1, grid.Items.Count);
                StringAssert.Contains(Text(window, "HistoryStatus"), "Page 2");
                Assert.IsFalse(Find<Button>(window, "HistoryNextButton").IsEnabled);
                Click(window, "HistoryPreviousButton");
                Assert.AreEqual(100, grid.Items.Count);
                Click(window, "HistoryEquipmentFilter");
                var equipment = grid.Items.Cast<HistoryEventDisplay>().Select(x => x.Details).ToArray();
                CollectionAssert.AreEquivalent(new[] { "Turned on", "Turned off", "Output set to 55%",
                    "Target set to 24.5 \u00b0C", "Feeding enabled", "Feeding disabled" }, equipment);
                Click(window, "HistoryAlarmFilter");
                var alarms = grid.Items.Cast<HistoryEventDisplay>().ToArray();
                Assert.HasCount(3, alarms);
                CollectionAssert.AreEquivalent(new[] { "Raised \u00b7 Critical", "Raised \u00b7 Warning", "Resolved \u00b7 Normal" },
                    alarms.Select(a => a.Details).ToArray());
            });
        });
    }

    // This is a handler-level integration test: invoke the actual save/discard
    // handlers with their expected Button/DataContext, without showing a window.
    private static void RowAction(ThresholdEditorView editor, string method, ThresholdEditorView.ThresholdRow row)
    {
        var handler = typeof(ThresholdEditorView).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Missing threshold handler: {method}");
        handler.Invoke(editor, [new Button { DataContext = row }, new RoutedEventArgs(Button.ClickEvent)]);
    }

    [STATestMethod]
    public void ThresholdEditorPersistsValidChangesAndRejectsUnauthorizedSave()
    {
        WithTemp(root =>
        {
            var auth = Staff();
            var habitat = new Habitat("reef", "Reef");
            foreach (string id in new[] { "temperature", "ph", "oxygen", "salinity", "flow", "custom" })
                habitat.AddSensor(new TestSensor(id, "reef", id));
            var empty = new Habitat("empty", "Empty");
            var hub = new Hub(auth, new DataTransitBus(), [habitat, empty]);
            hub.RegisterThresholdDirectory("reef", root);
            foreach (var sensor in habitat.Sensors)
                hub.RegisterSensorInput("reef", sensor.DeviceId, () => 22, null, Limits());
            var editor = new ThresholdEditorView();
            editor.LoadHabitat(hub, null);
            StringAssert.Contains(Text(editor, "EmptyMessage"), "Select a habitat");
            editor.LoadHabitat(hub, empty);
            StringAssert.Contains(Text(editor, "EmptyMessage"), "No sensors configured");
            editor.LoadHabitat(hub, habitat);
            var rows = Find<ItemsControl>(editor, "ThresholdRows").Items.Cast<ThresholdEditorView.ThresholdRow>().ToArray();
            CollectionAssert.AreEqual(new[] { "temperature", "ph", "oxygen", "salinity", "flow", "custom" },
                rows.Select(row => row.DeviceId).ToArray());
            var temperature = rows[0];
            temperature.NormalLow = "21";
            Assert.IsTrue(temperature.CanSave);
            RowAction(editor, "SaveRow", temperature);
            Assert.IsTrue(temperature.SaveSucceeded);
            Assert.AreEqual(21d, hub.GetSensorThresholds("reef", "temperature")!.NormalLow);
            var saved = ThresholdFileStore.Load(root, out bool failed);
            Assert.IsFalse(failed);
            Assert.AreEqual(21d, saved["temperature"].NormalLow);
            Assert.AreEqual(20d, saved["ph"].NormalLow);
            StringAssert.Contains(Text(editor, "LastSaved"), "Last saved:");
            Assert.IsFalse(Text(editor, "LastSaved").Contains("Not recorded"));

            temperature.NormalLow = "22";
            auth.TrySignIn(null);
            RowAction(editor, "SaveRow", temperature);
            Assert.IsTrue(temperature.HasError);
            StringAssert.Contains(temperature.Feedback, "Could not save thresholds");
            RowAction(editor, "DiscardRow", temperature);
            Assert.AreEqual("21", temperature.NormalLow);
            Assert.IsFalse(temperature.HasError);
            Assert.IsTrue(auth.TrySignIn(StaffCode));
            Assert.AreEqual(21d, hub.GetSensorThresholds("reef", "temperature")!.NormalLow);
        });
    }

    [STATestMethod]
    public void VisitorWithoutHabitatsCannotEnterCameraOrDispenseFood()
    {
        var hub = new Hub(new AuthenticationService(null), new DataTransitBus(), []);
        var window = new VisitorWindow(hub, () => { });
        try
        {
            Assert.AreEqual("0 habitats available", Text(window, "HabitatCountText"));
            Assert.AreEqual(Visibility.Visible, Find<TextBlock>(window, "EmptyHabitatMessage").Visibility);
            Assert.IsFalse(Find<Button>(window, "CameraNav").IsEnabled);
            Click(window, "CameraNav");
            Assert.AreEqual(Visibility.Collapsed, Find<FrameworkElement>(window, "CameraPage").Visibility);
            Assert.AreEqual(Visibility.Visible, Find<FrameworkElement>(window, "ExplorerPage").Visibility);
        }
        finally { window.Close(); }
    }

    [STATestMethod]
    public void VisitorClearsCameraAndDisablesFeedingWhenSelectionIsRemoved()
    {
        WithTemp(root =>
        {
            const string key = "AQUAGUARD_SENSOR_DATA_DIRECTORY";
            string? original = Environment.GetEnvironmentVariable(key);
            try
            {
                Environment.SetEnvironmentVariable(key, root);
                var habitat = new Habitat("test-habitat", "Test Habitat");
                var hub = new Hub(new AuthenticationService(null), new DataTransitBus(), [habitat]);
                var window = new VisitorWindow(hub, () => { });
                try
                {
                    Assert.AreEqual("1 habitat available", Text(window, "HabitatCountText"));
                    Click(window, "CameraNav");
                    Assert.AreEqual("Temporarily unavailable", Text(window, "FeedingAvailabilityText"));
                    Find<ComboBox>(window, "HabitatSelection").SelectedIndex = -1;
                    Assert.IsNull(Find<Image>(window, "CameraImage").Source);
                    StringAssert.Contains(Text(window, "CameraStatus"), "Select a habitat");
                    Assert.AreEqual("Unavailable", Text(window, "FeedingAvailabilityText"));
                    Assert.IsFalse(Find<Button>(window, "FeedButton").IsEnabled);
                    Click(window, "ExplorerNav");
                    Assert.AreEqual(Visibility.Visible, Find<FrameworkElement>(window, "ExplorerPage").Visibility);
                }
                finally { window.Close(); }
            }
            finally { Environment.SetEnvironmentVariable(key, original); }
        });
    }

    [TestMethod]
    public void HubRoutesLateAddedEquipmentAndRejectsUnregisteredSensors()
    {
        var auth = Staff();
        var habitat = new Habitat("reef", "Reef");
        var bus = new DataTransitBus();
        var hub = new Hub(auth, bus, [habitat]);
        var pump = new CirculationPump("pump", "reef", "Pump");
        habitat.AddEquipment(pump);
        Assert.IsFalse(bus.HasEndpoint(new DeviceAddress("reef", "pump")));
        hub.SetEquipmentPower("reef", "pump", true);
        Assert.IsTrue(bus.HasEndpoint(new DeviceAddress("reef", "pump")));
        Assert.IsTrue(pump.IsOn);
        Assert.ThrowsExactly<InvalidOperationException>(() => hub.SetEquipmentPower("reef", "unknown", true));
        Assert.ThrowsExactly<KeyNotFoundException>(() => hub.RegisterSensorInput("reef", "unknown", () => 10));
        habitat.AddSensor(new TestSensor("temperature", "reef", "Temperature"));
        Assert.IsNull(hub.PollHabitatSensors().Single().Value);
        hub.RegisterSensorInput("reef", "temperature", () => 22);
        Assert.AreEqual(22d, hub.PollHabitatSensors().Single().Value);
        Assert.ThrowsExactly<InvalidOperationException>(() => hub.RegisterSensorInput("reef", "temperature", () => 23));
        Assert.AreEqual(22d, hub.PollHabitatSensors().Single().Value);
    }

    [TestMethod]
    public void EndpointsRejectMismatchedAddressesAndUnsupportedOperations()
    {
        var auth = Staff();
        var habitat = new Habitat("reef", "Reef");
        var pump = new CirculationPump("pump", "reef", "Pump");
        habitat.AddEquipment(pump);
        var endpoint = new EquipmentEndpoint(habitat, pump, new EquipmentControlService(auth));
        var address = endpoint.Address;
        var wrong = new DeviceAddress("reef", "other");
        Assert.ThrowsExactly<InvalidOperationException>(() => endpoint.HandleCommand(new EquipmentPowerCommand(wrong, true)));
        Assert.ThrowsExactly<InvalidOperationException>(() => endpoint.HandleQuery(new EquipmentStatusRequest(wrong)));
        Assert.ThrowsExactly<InvalidOperationException>(() => endpoint.HandleCommand(new FeedingCommand(address, 2m)));
        Assert.ThrowsExactly<InvalidOperationException>(() => endpoint.HandleQuery(new FeedingEligibilityRequest(address)));
        Assert.ThrowsExactly<InvalidOperationException>(() => endpoint.HandleQuery(new SensorReadingRequest(address)));
        Assert.IsFalse(pump.IsOn);
        var sensor = new SensorEndpoint(new DeviceAddress("reef", "temperature"),
            () => throw new IOException("Simulated source failure"), "C");
        Assert.ThrowsExactly<InvalidOperationException>(() => sensor.HandleQuery(new EquipmentStatusRequest(sensor.Address)));
        Assert.ThrowsExactly<InvalidOperationException>(() => sensor.HandleQuery(new SensorReadingRequest(wrong)));
        var response = (SensorReadingResponse)sensor.HandleQuery(new SensorReadingRequest(sensor.Address));
        Assert.IsNull(response.Value);
        Assert.AreEqual("C", response.Unit);
    }

    [TestMethod]
    public void LegacySensorPollingPublishesAvailableAndUnavailableTelemetry()
    {
        WithTemp(root =>
        {
            var valid = Path.Combine(root, "valid.txt");
            var invalid = Path.Combine(root, "invalid.txt");
            File.WriteAllText(valid, "22\n");
            File.WriteAllText(invalid, "not-a-number\n");
            var monitor = new SensorMonitor();
            monitor.AddSource("reef", "temperature", new FileDataProvider(valid));
            monitor.AddSource("reef", "oxygen", new FileDataProvider(invalid));
            var bus = new DataTransitBus();
            var messages = new List<SystemMessage>();
            bus.TelemetryReceived += messages.Add;
            var hub = new Hub(Staff(), bus, [new Habitat("reef", "Reef")]);
            var readings = hub.PollSensors(monitor);
            Assert.HasCount(2, readings);
            Assert.AreEqual(22d, readings[0].Value);
            Assert.IsNull(readings[1].Value);
            Assert.HasCount(2, messages);
            Assert.AreEqual("22", messages[0].Value);
            Assert.IsNull(messages[1].Value);
        });
    }
}
