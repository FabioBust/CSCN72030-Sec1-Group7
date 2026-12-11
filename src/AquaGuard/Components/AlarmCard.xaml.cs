
using System.Windows;
using System.Windows.Controls;
using AquaGuard.Core;

namespace AquaGuard.Components;

public partial class AlarmCard : UserControl
{
    public AlarmCard()
    {
        InitializeComponent();

        Loaded += (_, _) => UpdateDetails();

        DataContextChanged += (_, _) => UpdateDetails();
    }

    private void UpdateDetails()
    {
        if (DataContext is not Alert alarm)
        {
            AlarmTime.Text = "";
            AlarmSensorName.Text = "";

            return;
        }

        AlarmSensorName.Text =
            MainWindow.FormatSensorName(alarm.DeviceId);

        AlarmTime.Text =
            alarm.Timestamp
                .ToUniversalTime()
                .ToString("HH:mm:ss");
    }

    private void InspectAlarm(
        object sender,
        RoutedEventArgs e)
    {
        if (DataContext is Alert alarm &&
            Window.GetWindow(this) is MainWindow window)
        {
            window.InspectEnvironmentalAlarm(alarm);
        }
    }
}
