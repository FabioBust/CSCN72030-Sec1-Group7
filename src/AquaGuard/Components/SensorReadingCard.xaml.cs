
using System.Windows;
using System.Windows.Controls;
using AquaGuard.Core;

namespace AquaGuard.Components;

public partial class SensorReadingCard : UserControl
{
    public SensorReadingCard()
    {
        InitializeComponent();

        Loaded += (_, _) => UpdateDetails();

        DataContextChanged += (_, _) => UpdateDetails();
    }

    private void UpdateDetails()
    {
        if (DataContext is not SensorDisplay reading)
        {
            SensorNameText.Text = "";
            RangeText.Text = "Range unavailable";
            UpdatedText.Text = "";

            return;
        }

        SensorNameText.Text =
            MainWindow.FormatSensorName(
                reading.SensorName ?? reading.DeviceId);

        RangeText.Text = "Range unavailable";
        UpdatedText.Text = "";

        if (Window.GetWindow(this) is not MainWindow window)
            return;

        var details = window.GetSensorCardDetails(reading);

        RangeText.Text = details.Range;
        UpdatedText.Text = details.Updated;
    }
}
