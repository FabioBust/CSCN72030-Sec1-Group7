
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
            return;

        if (Window.GetWindow(this) is not MainWindow window)
            return;

        var details = window.GetSensorCardDetails(reading);

        RangeText.Text = details.Range;
        UpdatedText.Text = details.Updated;
    }
}
