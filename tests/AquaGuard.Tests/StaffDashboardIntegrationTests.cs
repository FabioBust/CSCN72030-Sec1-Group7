using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AquaGuard.Core;
using AquaGuard.Data;

namespace AquaGuard.Tests;

[TestClass]
public sealed class StaffDashboardIntegrationTests
{
    [STATestMethod]
    public void DashboardRefreshesSelectedHabitatAndRoutesPumpCommands()
    {
        string root = Directory.CreateTempSubdirectory("aquaguard-dashboard-").FullName;
        try
        {
            string reef = Directory.CreateDirectory(Path.Combine(root, "reef")).FullName;
            string kelp = Directory.CreateDirectory(Path.Combine(root, "kelp")).FullName;
            string reefTemperature = Path.Combine(reef, "temperature.txt");
            File.WriteAllText(reefTemperature, "21.5");
            File.WriteAllText(Path.Combine(kelp, "temperature.txt"), "17.5");

            const string code = "dashboard-test";
            var auth = new AuthenticationService(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code))));
            Assert.IsTrue(auth.TrySignIn(code));
            var logger = new DataLogger(Path.Combine(root, "history.db"));
            var hub = new Hub(auth, new DataTransitBus(), [], null, logger);
            HabitatFileSources.Load(hub, root);
            var dashboard = new MainWindow(auth, hub, logger, null, () => { });
            try
            {
                var habitat = (ComboBox)dashboard.FindName("HabitatSelection");
                var readings = (ListView)dashboard.FindName("SensorReadings");
                var speed = (TextBox)dashboard.FindName("PumpSpeed");
                var apply = (Button)dashboard.FindName("PumpApply");
                var feedback = (TextBlock)dashboard.FindName("CommandFeedback");

                dashboard.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Assert.AreEqual(17.5, readings.Items.Cast<SensorDisplay>().Single().Value);
                habitat.SelectedItem = hub.Habitats.Single(item => item.HabitatId == "reef");
                Assert.AreEqual(21.5, readings.Items.Cast<SensorDisplay>().Single().Value);
                Assert.AreEqual("°C", readings.Items.Cast<SensorDisplay>().Single().Unit);

                var elapsed = Stopwatch.StartNew();
                File.WriteAllText(reefTemperature, "22.5");
                var frame = new DispatcherFrame();
                var observe = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
                observe.Tick += (_, _) =>
                {
                    if (readings.Items.Cast<SensorDisplay>().Single().Value == 22.5 || elapsed.Elapsed >= TimeSpan.FromSeconds(3))
                        frame.Continue = false;
                };
                observe.Start();
                try { Dispatcher.PushFrame(frame); }
                finally { observe.Stop(); }
                Assert.AreEqual(22.5, readings.Items.Cast<SensorDisplay>().Single().Value);
                Assert.IsTrue(elapsed.Elapsed <= TimeSpan.FromSeconds(3), $"Dashboard refresh took {elapsed.Elapsed}.");

                speed.Text = "40";
                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                StringAssert.Contains(feedback.Text, "speed: 40%");
                speed.Text = "101";
                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                StringAssert.Contains(feedback.Text, "101");
                StringAssert.Contains(feedback.Text, "0 to 100");
                habitat.SelectedItem = hub.Habitats.Single(item => item.HabitatId == "kelp");
                Assert.AreNotEqual("40", speed.Text);
                habitat.SelectedItem = hub.Habitats.Single(item => item.HabitatId == "reef");
                Assert.AreEqual("40", speed.Text);
            }
            finally
            {
                dashboard.Close();
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
