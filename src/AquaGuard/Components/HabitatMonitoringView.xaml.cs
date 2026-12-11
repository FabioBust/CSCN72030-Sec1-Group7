
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AquaGuard.Components;

public partial class HabitatMonitoringView : UserControl
{
    // MONITORING DATA MODELS

    public sealed record TrendPoint(
        DateTimeOffset Timestamp,
        double Value);

    public sealed record ThresholdRange(
        double WarningLow,
        double NormalLow,
        double NormalHigh,
        double WarningHigh);

    public sealed record SensorEvent(
        string Time,
        string Description,
        string Status,
        Brush Color);

    // CURRENT SELECTION

    public string SelectedDeviceId { get; private set; }
        = "temperature";

    public int SelectedMinutes =>
        TimeRangeSelection?.SelectedIndex switch
        {
            0 => 1,
            1 => 5,
            2 => 15,
            3 => 30,
            _ => 5
        };

    public event EventHandler? SelectionUpdated;

    // CURRENT MONITORING STATE

    private IReadOnlyList<TrendPoint> points = [];

    private ThresholdRange? thresholds;

    private double? currentValue;

    private string unit = "";

    private DateTimeOffset chartThrough =
        DateTimeOffset.UtcNow;

    private bool initialized;

    public HabitatMonitoringView()
    {
        InitializeComponent();

        initialized = true;

        UpdateSensorTabs();

        Loaded += (_, _) =>
        {
            DrawVisualizations();
        };
    }

    // THEME RESOURCES

    private Brush GetBrush(
        string name,
        string fallback)
    {
        return TryFindResource(
            $"AquaGuard.Brush.{name}") as Brush
            ?? new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(
                    fallback));
    }

    private Brush StatusColor(string status)
    {
        return status switch
        {
            "Critical" =>
                GetBrush("critical", "#B82C42"),

            "Warning" =>
                GetBrush("warning", "#916500"),

            "Normal" =>
                GetBrush("normal", "#18734D"),

            _ =>
                GetBrush("muted", "#647680")
        };
    }

    private Brush StatusBackground(string status)
    {
        return status switch
        {
            "Critical" =>
                GetBrush("criticalBg", "#FCE6E9"),

            "Warning" =>
                GetBrush("warningBg", "#FFF1CD"),

            "Normal" =>
                GetBrush("normalBg", "#E1F2E8"),

            _ =>
                GetBrush("disabled", "#E4EAED")
        };
    }

    // SENSOR SELECTION

    private void SelectSensor(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is not Button button ||
            button.CommandParameter is not string id)
        {
            return;
        }

        if (SelectedDeviceId == id)
            return;

        SelectedDeviceId = id;

        points = [];

        UpdateSensorTabs();

        SelectionUpdated?.Invoke(
            this,
            EventArgs.Empty);
    }

    private void UpdateSensorTabs()
    {
        foreach (Button button in
                 SensorTabs.Children.OfType<Button>())
        {
            button.Tag =
                Equals(
                    button.CommandParameter,
                    SelectedDeviceId)
                    ? "Selected"
                    : null;
        }
    }

    private void TimeRangeChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (!initialized)
            return;

        points = [];

        SelectionUpdated?.Invoke(
            this,
            EventArgs.Empty);
    }

    private void ChartSizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        if (initialized)
            DrawVisualizations();
    }

    // CURRENT SENSOR READING

    public void UpdateCurrentReading(
        string sensorName,
        double? value,
        string measurementUnit,
        string status,
        string timestamp,
        ThresholdRange? configuredThresholds)
    {
        currentValue =
            value.HasValue &&
            double.IsFinite(value.Value)
                ? value
                : null;

        unit = measurementUnit;

        thresholds =
            IsValidRange(configuredThresholds)
                ? configuredThresholds
                : null;

        CurrentSensorName.Text = sensorName;

        CurrentValue.Text =
            currentValue?.ToString(
                "0.0#",
                CultureInfo.CurrentCulture)
            ?? "—";

        CurrentUnit.Text = unit;

        ChartUnit.Text = unit;

        CurrentStatus.Text = status;

        CurrentStatus.Foreground =
            StatusColor(status);

        CurrentStatusBadge.Background =
            StatusBackground(status);

        CurrentTimestamp.Text = timestamp;

        WarningLowLabel.Text =
            FormatLimit(thresholds?.WarningLow);

        NormalLowLabel.Text =
            FormatLimit(thresholds?.NormalLow);

        NormalHighLabel.Text =
            FormatLimit(thresholds?.NormalHigh);

        WarningHighLabel.Text =
            FormatLimit(thresholds?.WarningHigh);

        ThresholdDescription.Text =
            GetThresholdDescription(status);

        UpdateTrendDirection();

        DrawVisualizations();
    }

    private static bool IsValidRange(
        ThresholdRange? range)
    {
        return range is not null &&
               double.IsFinite(range.WarningLow) &&
               double.IsFinite(range.NormalLow) &&
               double.IsFinite(range.NormalHigh) &&
               double.IsFinite(range.WarningHigh) &&
               range.WarningLow <= range.NormalLow &&
               range.NormalLow <= range.NormalHigh &&
               range.NormalHigh <= range.WarningHigh;
    }

    private static string FormatLimit(double? value)
    {
        return value?.ToString(
            "0.0##",
            CultureInfo.CurrentCulture)
            ?? "—";
    }

    private string GetThresholdDescription(
        string status)
    {
        if (thresholds is null)
            return "Thresholds have not been configured.";

        if (!currentValue.HasValue)
            return "Current sensor reading is unavailable.";

        double value = currentValue.Value;

        if (status == "Normal")
        {
            return "Current reading is within the normal range.";
        }

        if (status == "Critical")
        {
            if (value < thresholds.WarningLow)
            {
                return $"Below the lower warning limit by "
                    + $"{thresholds.WarningLow - value:0.##} {unit}.";
            }

            if (value > thresholds.WarningHigh)
            {
                return $"Above the upper warning limit by "
                    + $"{value - thresholds.WarningHigh:0.##} {unit}.";
            }
        }

        if (status == "Warning")
        {
            if (value < thresholds.NormalLow)
            {
                return $"Below the normal range by "
                    + $"{thresholds.NormalLow - value:0.##} {unit}.";
            }

            if (value > thresholds.NormalHigh)
            {
                return $"Above the normal range by "
                    + $"{value - thresholds.NormalHigh:0.##} {unit}.";
            }
        }

        return $"Current classification: {status}.";
    }

    // HISTORICAL READINGS AND EVENTS

    public void UpdateHistory(
        IReadOnlyList<TrendPoint> history,
        IReadOnlyList<SensorEvent> events,
        DateTimeOffset through,
        string? error = null)
    {
        chartThrough = through;

        DateTimeOffset from =
            through.AddMinutes(-SelectedMinutes);

        points = history
            .Where(point =>
                double.IsFinite(point.Value) &&
                point.Timestamp >= from &&
                point.Timestamp <= through)
            .OrderBy(point => point.Timestamp)
            .ToList();

        RecentEvents.ItemsSource = events
            .Take(4)
            .Select(FormatSensorEvent)
            .ToList();

        ChartStatus.Text = error ??
            (points.Count == 0
                ? "No recorded readings in this time range."
                : $"{points.Count:N0} recorded readings · UTC");

        if (thresholds is null &&
            points.Count > 0 &&
            error is null)
        {
            ChartStatus.Text +=
                " · No configured threshold bands";
        }

        EventsStatus.Text = error ??
            (events.Count == 0
                ? "No recorded alarm events in this time range."
                : "");

        UpdateTrendDirection();

        DrawVisualizations();
    }

    private SensorEvent FormatSensorEvent(
        SensorEvent sensorEvent)
    {
        string description =
            sensorEvent.Description;

        string status =
            sensorEvent.Status;

        const string separator = " — ";

        int separatorIndex =
            description.IndexOf(
                separator,
                StringComparison.Ordinal);

        if (separatorIndex < 0)
            return sensorEvent;

        string sensorName =
            description[..separatorIndex];

        string change = description[
            (separatorIndex + separator.Length)..]
            .Trim();

        switch (change.ToLowerInvariant())
        {
            case "raised":
            case "created":
            case "activated":
            case "entered":

                description =
                    $"{sensorName}: {status} alarm raised";

                break;

            case "updated":
            case "changed":

                description =
                    $"{sensorName}: alarm updated to {status}";

                break;

            case "cleared":
            case "resolved":

                description =
                    $"{sensorName}: {status} alarm cleared";

                status = "Cleared";

                break;

            default:

                description =
                    $"{sensorName}: {change}";

                break;
        }

        Brush color =
            status == "Cleared"
                ? GetBrush("muted", "#647680")
                : StatusColor(status);

        return new SensorEvent(
            sensorEvent.Time,
            description,
            status,
            color);
    }

    // MONITORING INSIGHTS

    public void UpdateInsights(
        int critical,
        int warning,
        int unavailable,
        int unconfigured)
    {
        CriticalInsight.Text =
            critical == 0
                ? "• No sensors currently classified as Critical."
                : critical == 1
                    ? "• 1 sensor is currently Critical."
                    : $"• {critical} sensors are currently Critical.";

        WarningInsight.Text =
            warning == 0
                ? "• No sensors currently classified as Warning."
                : warning == 1
                    ? "• 1 sensor is currently in Warning."
                    : $"• {warning} sensors are currently in Warning.";

        DataInsight.Text =
            $"• {unavailable} unavailable · "
            + $"{unconfigured} unconfigured.";

        CriticalInsight.Foreground =
            critical > 0
                ? StatusColor("Critical")
                : GetBrush("ink", "#132E3C");

        WarningInsight.Foreground =
            warning > 0
                ? StatusColor("Warning")
                : GetBrush("ink", "#132E3C");

        DataInsight.Foreground =
            unavailable > 0 || unconfigured > 0
                ? StatusColor("Warning")
                : GetBrush("ink", "#132E3C");
    }

    // TREND DIRECTION

    private void UpdateTrendDirection()
    {
        if (!currentValue.HasValue)
        {
            TrendDirection.Text =
                "Current reading unavailable.";

            TrendDirection.Foreground =
                GetBrush("muted", "#647680");

            return;
        }

        DateTimeOffset cutoff =
            chartThrough.AddMinutes(
                -Math.Min(SelectedMinutes, 5));

        var recent = points
            .Where(point =>
                point.Timestamp >= cutoff &&
                point.Timestamp <= chartThrough)
            .ToList();

        if (recent.Count < 2)
        {
            TrendDirection.Text =
                "Collecting trend data…";

            TrendDirection.Foreground =
                GetBrush("muted", "#647680");

            return;
        }

        if (DateTimeOffset.UtcNow -
            recent[^1].Timestamp >
            TimeSpan.FromSeconds(15))
        {
            TrendDirection.Text =
                "Recent recorded data unavailable.";

            TrendDirection.Foreground =
                GetBrush("muted", "#647680");

            return;
        }

        TimeSpan observedDuration =
            recent[^1].Timestamp -
            recent[0].Timestamp;

        if (observedDuration.TotalSeconds < 1)
        {
            TrendDirection.Text =
                "Collecting trend data…";

            TrendDirection.Foreground =
                GetBrush("muted", "#647680");

            return;
        }

        double change =
            recent[^1].Value -
            recent[0].Value;

        string direction =
            change > 0.000001
                ? "↑ Rising"
                : change < -0.000001
                    ? "↓ Falling"
                    : "→ No net change";

        string duration =
            FormatObservationDuration(
                observedDuration);

        string formattedChange =
            change.ToString(
                "+0.##;-0.##;0",
                CultureInfo.CurrentCulture);

        TrendDirection.Text =
            $"{direction} over {duration}"
            + $"\n({formattedChange} {unit})";

        // A rising value is not necessarily safe.
        // Keep direction text neutral.

        TrendDirection.Foreground =
            GetBrush("ink", "#132E3C");
    }

    private static string FormatObservationDuration(
        TimeSpan duration)
    {
        if (duration.TotalMinutes >= 1)
        {
            int minutes =
                (int)duration.TotalMinutes;

            int seconds =
                duration.Seconds;

            return seconds > 0
                ? $"{minutes}m {seconds}s"
                : $"{minutes} min";
        }

        return
            $"{Math.Max(1, (int)duration.TotalSeconds)} sec";
    }

    // CHART AND RANGE RENDERING

    private void DrawVisualizations()
    {
        DrawTrendChart();

        DrawThresholdRange();
    }

    // CLEAN NUMERIC AXIS INTERVALS

    private static double GetNiceStep(
        double rawStep)
    {
        if (!double.IsFinite(rawStep) ||
            rawStep <= 0)
        {
            return 1;
        }

        double magnitude =
            Math.Pow(
                10,
                Math.Floor(
                    Math.Log10(rawStep)));

        if (magnitude <= 0 ||
            !double.IsFinite(magnitude))
        {
            return rawStep;
        }

        double normalized =
            rawStep / magnitude;

        double step =
            normalized <= 1
                ? 1
                : normalized <= 2
                    ? 2
                    : normalized <= 2.5
                        ? 2.5
                        : normalized <= 5
                            ? 5
                            : 10;

        return step * magnitude;
    }

    private (
        double Min,
        double Max,
        double Step)
        GetScale()
    {
        var values = points
            .Where(point =>
                double.IsFinite(point.Value))
            .Select(point => point.Value)
            .ToList();

        if (currentValue.HasValue)
            values.Add(currentValue.Value);

        if (thresholds is not null)
        {
            values.Add(thresholds.WarningLow);
            values.Add(thresholds.NormalLow);
            values.Add(thresholds.NormalHigh);
            values.Add(thresholds.WarningHigh);
        }

        if (values.Count == 0)
            return (0, 1, 0.25);

        double min =
            values.Min();

        double max =
            values.Max();

        double span =
            max - min;

        double padding =
            span > 0
                ? span * 0.08
                : Math.Max(
                    Math.Abs(min) * 0.05,
                    0.1);

        min -= padding;

        max += padding;

        double step =
            GetNiceStep((max - min) / 5);

        if (!double.IsFinite(step) ||
            step <= 0)
        {
            return (0, 1, 0.25);
        }

        double axisMin =
            Math.Floor(min / step) * step;

        double axisMax =
            Math.Ceiling(max / step) * step;

        if (!double.IsFinite(axisMin) ||
            !double.IsFinite(axisMax) ||
            axisMax <= axisMin)
        {
            return (0, 1, 0.25);
        }

        return (axisMin, axisMax, step);
    }

    // SENSOR TREND CHART

    private void DrawTrendChart()
    {
        if (TrendCanvas is null)
            return;

        TrendCanvas.Children.Clear();

        double width =
            TrendCanvas.ActualWidth;

        double height =
            TrendCanvas.ActualHeight;

        if (width < 100 || height < 80)
            return;

        const double left = 43;
        const double right = 13;
        const double top = 10;
        const double bottom = 25;

        double plotWidth =
            width - left - right;

        double plotHeight =
            height - top - bottom;

        var scale = GetScale();

        double min = scale.Min;
        double max = scale.Max;

        if (max <= min)
            return;

        double Y(double value)
        {
            double fraction =
                (max - value) /
                (max - min);

            return top +
                Math.Clamp(fraction, 0, 1) *
                plotHeight;
        }

        DateTimeOffset from =
            chartThrough.AddMinutes(
                -SelectedMinutes);

        double X(DateTimeOffset time)
        {
            double fraction =
                (time - from).TotalSeconds /
                (chartThrough - from).TotalSeconds;

            return left +
                Math.Clamp(fraction, 0, 1) *
                plotWidth;
        }

        Brush gridColor =
            GetBrush("border", "#D3DEE4");

        Brush labelColor =
            GetBrush("muted", "#647680");

        // Threshold bands use actual configured values.

        if (thresholds is not null)
        {
            DrawChartBand(
                min,
                thresholds.WarningLow,
                StatusBackground("Critical"),
                Y,
                left,
                plotWidth);

            DrawChartBand(
                thresholds.WarningLow,
                thresholds.NormalLow,
                StatusBackground("Warning"),
                Y,
                left,
                plotWidth);

            DrawChartBand(
                thresholds.NormalLow,
                thresholds.NormalHigh,
                StatusBackground("Normal"),
                Y,
                left,
                plotWidth);

            DrawChartBand(
                thresholds.NormalHigh,
                thresholds.WarningHigh,
                StatusBackground("Warning"),
                Y,
                left,
                plotWidth);

            DrawChartBand(
                thresholds.WarningHigh,
                max,
                StatusBackground("Critical"),
                Y,
                left,
                plotWidth);
        }
        else
        {
            DrawChartBand(
                min,
                max,
                GetBrush("canvas", "#F1F6F8"),
                Y,
                left,
                plotWidth);
        }

        // Horizontal grid lines and rounded numeric labels.

        for (int i = 0; i <= 12; i++)
        {
            double value =
                min + i * scale.Step;

            if (value >
                max + scale.Step * 0.001)
            {
                break;
            }

            double y =
                Y(value);

            AddLine(
                TrendCanvas,
                left,
                y,
                left + plotWidth,
                y,
                gridColor,
                0.8);

            string label =
                Math.Abs(value) <
                scale.Step * 0.000001
                    ? "0"
                    : FormatAxisValue(value);

            AddText(
                TrendCanvas,
                label,
                2,
                y - 7,
                labelColor,
                10);
        }

        // Time axis.

        for (int i = 0; i <= 4; i++)
        {
            DateTimeOffset time =
                from.AddSeconds(
                    SelectedMinutes *
                    60.0 *
                    i / 4);

            double x =
                left +
                plotWidth * i / 4;

            AddLine(
                TrendCanvas,
                x,
                top,
                x,
                top + plotHeight,
                gridColor,
                0.7);

            string timeLabel =
                time.ToUniversalTime()
                    .ToString(
                        SelectedMinutes == 1
                            ? "HH:mm:ss"
                            : "HH:mm");

            AddCenteredText(
                TrendCanvas,
                timeLabel,
                x,
                top + plotHeight + 5,
                width,
                labelColor,
                10);
        }

        AddLine(
            TrendCanvas,
            left,
            top,
            left,
            top + plotHeight,
            gridColor,
            1);

        AddLine(
            TrendCanvas,
            left,
            top + plotHeight,
            left + plotWidth,
            top + plotHeight,
            gridColor,
            1);

        var visiblePoints = points
            .Where(point =>
                point.Timestamp >= from &&
                point.Timestamp <= chartThrough)
            .ToList();

        if (visiblePoints.Count == 0)
        {
            AddCenteredText(
                TrendCanvas,
                "Waiting for recorded sensor data",
                left + plotWidth / 2,
                top + plotHeight / 2 - 8,
                width,
                labelColor,
                12);

            return;
        }

        Brush trendBrush =
            GetBrush("primary", "#006E9A");

        // Preserve gaps where readings were not recorded.
        // Never interpolate missing sensor data.

        var segments =
            new List<List<TrendPoint>>();

        List<TrendPoint>? activeSegment = null;

        TrendPoint? previous = null;

        foreach (TrendPoint point in visiblePoints)
        {
            bool startNewSegment =
                previous is null ||
                (point.Timestamp -
                 previous.Timestamp).TotalSeconds > 3;

            if (startNewSegment)
            {
                activeSegment = [];

                segments.Add(activeSegment);
            }

            activeSegment!.Add(point);

            previous = point;
        }

        foreach (var segment in segments)
        {
            if (segment.Count == 1)
            {
                AddPointMarker(
                    TrendCanvas,
                    X(segment[0].Timestamp),
                    Y(segment[0].Value),
                    trendBrush,
                    4);

                continue;
            }

            var line = new Polyline
            {
                Stroke = trendBrush,
                StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };

            foreach (TrendPoint point in segment)
            {
                line.Points.Add(
                    new Point(
                        X(point.Timestamp),
                        Y(point.Value)));
            }

            TrendCanvas.Children.Add(line);
        }

        // Latest recorded reading.

        TrendPoint latest =
            visiblePoints[^1];

        double latestX =
            X(latest.Timestamp);

        double latestY =
            Y(latest.Value);

        AddPointMarker(
            TrendCanvas,
            latestX,
            latestY,
            trendBrush,
            8,
            $"{latest.Timestamp.UtcDateTime:HH:mm:ss} UTC: "
                + $"{latest.Value:0.##} {unit}");

        AddLatestValueLabel(
            latest,
            latestX,
            latestY,
            width,
            plotHeight,
            top,
            trendBrush);
    }

    private static string FormatAxisValue(
        double value)
    {
        double absolute =
            Math.Abs(value);

        if (absolute >= 100000 ||
            (absolute > 0 && absolute < 0.001))
        {
            return value.ToString("0.##E+0");
        }

        return value.ToString("0.###");
    }

    private void AddLatestValueLabel(
        TrendPoint point,
        double x,
        double y,
        double width,
        double plotHeight,
        double top,
        Brush background)
    {
        string text =
            $"{point.Value:0.##} {unit}".Trim();

        var label = new Border
        {
            Background = background,
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),

            Child = new TextBlock
            {
                Text = text,
                Foreground = Brushes.White,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            }
        };

        label.Measure(
            new Size(
                double.PositiveInfinity,
                double.PositiveInfinity));

        double labelWidth =
            label.DesiredSize.Width;

        double labelHeight =
            label.DesiredSize.Height;

        double labelX =
            Math.Clamp(
                x - labelWidth / 2,
                43,
                Math.Max(43, width - labelWidth - 2));

        double labelY =
            y - labelHeight - 8;

        if (labelY < top)
        {
            labelY = y + 8;
        }

        labelY = Math.Clamp(
            labelY,
            top,
            Math.Max(
                top,
                top + plotHeight - labelHeight));

        Canvas.SetLeft(label, labelX);

        Canvas.SetTop(label, labelY);

        TrendCanvas.Children.Add(label);
    }

    private void DrawChartBand(
        double low,
        double high,
        Brush color,
        Func<double, double> y,
        double left,
        double width)
    {
        if (high <= low)
            return;

        double height =
            y(low) - y(high);

        if (!double.IsFinite(height) ||
            height <= 0)
        {
            return;
        }

        var rectangle = new Rectangle
        {
            Width = width,
            Height = height,
            Fill = color,
            Opacity = 0.85
        };

        Canvas.SetLeft(rectangle, left);

        Canvas.SetTop(rectangle, y(high));

        TrendCanvas.Children.Add(rectangle);
    }

    // THRESHOLD RANGE VISUALIZATION

    private void DrawThresholdRange()
    {
        if (ThresholdCanvas is null)
            return;

        ThresholdCanvas.Children.Clear();

        double width =
            ThresholdCanvas.ActualWidth;

        if (width < 80)
            return;

        if (thresholds is null)
        {
            AddCenteredText(
                ThresholdCanvas,
                "No configured threshold range",
                width / 2,
                12,
                width,
                GetBrush("muted", "#647680"),
                12);

            return;
        }

        double min =
            thresholds.WarningLow;

        double max =
            thresholds.WarningHigh;

        if (currentValue.HasValue)
        {
            min = Math.Min(
                min,
                currentValue.Value);

            max = Math.Max(
                max,
                currentValue.Value);
        }

        double padding =
            Math.Max(
                (max - min) * 0.15,
                0.1);

        min -= padding;

        max += padding;

        if (!double.IsFinite(min) ||
            !double.IsFinite(max) ||
            max <= min)
        {
            return;
        }

        double X(double value)
        {
            return 4 +
                Math.Clamp(
                    (value - min) /
                    (max - min),
                    0,
                    1) *
                (width - 8);
        }

        // Numerical positions are proportional.
        // Thresholds are not equally sized decorative zones.

        DrawRangeSegment(
            min,
            thresholds.WarningLow,
            GetBrush("criticalBg", "#FCE6E9"),
            X,
            "Critical low");

        DrawRangeSegment(
            thresholds.WarningLow,
            thresholds.NormalLow,
            GetBrush("warningBg", "#FFF1CD"),
            X,
            "Warning low");

        DrawRangeSegment(
            thresholds.NormalLow,
            thresholds.NormalHigh,
            GetBrush("normalBg", "#E1F2E8"),
            X,
            "Normal");

        DrawRangeSegment(
            thresholds.NormalHigh,
            thresholds.WarningHigh,
            GetBrush("warningBg", "#FFF1CD"),
            X,
            "Warning high");

        DrawRangeSegment(
            thresholds.WarningHigh,
            max,
            GetBrush("criticalBg", "#FCE6E9"),
            X,
            "Critical high");

        // Mark the four configured boundaries.

        Brush boundaryBrush =
            GetBrush("muted", "#647680");

        double[] boundaries =
        [
            thresholds.WarningLow,
            thresholds.NormalLow,
            thresholds.NormalHigh,
            thresholds.WarningHigh
        ];

        foreach (double boundary in
                 boundaries.Distinct())
        {
            double x = X(boundary);

            AddLine(
                ThresholdCanvas,
                x,
                3,
                x,
                18,
                boundaryBrush,
                0.8);
        }

        // Actual current reading.

        if (!currentValue.HasValue)
            return;

        double currentX =
            X(currentValue.Value);

        Brush markerBrush =
            GetBrush("ink", "#132E3C");

        var marker = new Polygon
        {
            Fill = markerBrush,

            Points = new PointCollection
            {
                new Point(currentX, 20),
                new Point(currentX - 5, 29),
                new Point(currentX + 5, 29)
            }
        };

        ThresholdCanvas.Children.Add(marker);

        AddCenteredText(
            ThresholdCanvas,
            $"{currentValue.Value:0.##} {unit}".Trim(),
            currentX,
            31,
            width,
            markerBrush,
            11,
            true);
    }

    private void DrawRangeSegment(
        double low,
        double high,
        Brush color,
        Func<double, double> x,
        string tooltip)
    {
        double segmentWidth =
            x(high) - x(low);

        if (!double.IsFinite(segmentWidth) ||
            segmentWidth <= 0)
        {
            return;
        }

        var rectangle = new Rectangle
        {
            Width = segmentWidth,
            Height = 15,
            Fill = color,
            ToolTip = tooltip
        };

        Canvas.SetLeft(
            rectangle,
            x(low));

        Canvas.SetTop(
            rectangle,
            3);

        ThresholdCanvas.Children.Add(rectangle);
    }

    // WPF DRAWING HELPERS

    private static void AddPointMarker(
        Canvas canvas,
        double x,
        double y,
        Brush brush,
        double size,
        string? tooltip = null)
    {
        var marker = new Ellipse
        {
            Width = size,
            Height = size,
            Fill = Brushes.White,
            Stroke = brush,
            StrokeThickness = size >= 8 ? 2 : 1,
            ToolTip = tooltip
        };

        Canvas.SetLeft(
            marker,
            x - size / 2);

        Canvas.SetTop(
            marker,
            y - size / 2);

        canvas.Children.Add(marker);
    }

    private static void AddLine(
        Canvas canvas,
        double x1,
        double y1,
        double x2,
        double y2,
        Brush brush,
        double thickness)
    {
        canvas.Children.Add(
            new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = brush,
                StrokeThickness = thickness
            });
    }

    private static void AddText(
        Canvas canvas,
        string text,
        double x,
        double y,
        Brush brush,
        double fontSize)
    {
        var label = new TextBlock
        {
            Text = text,
            Foreground = brush,
            FontSize = fontSize
        };

        Canvas.SetLeft(label, x);

        Canvas.SetTop(label, y);

        canvas.Children.Add(label);
    }

    private static void AddCenteredText(
        Canvas canvas,
        string text,
        double centerX,
        double y,
        double canvasWidth,
        Brush brush,
        double fontSize,
        bool bold = false)
    {
        var label = new TextBlock
        {
            Text = text,
            Foreground = brush,
            FontSize = fontSize,

            FontWeight =
                bold
                    ? FontWeights.SemiBold
                    : FontWeights.Normal
        };

        label.Measure(
            new Size(
                double.PositiveInfinity,
                double.PositiveInfinity));

        double labelWidth =
            label.DesiredSize.Width;

        double x =
            Math.Clamp(
                centerX - labelWidth / 2,
                0,
                Math.Max(
                    0,
                    canvasWidth - labelWidth));

        Canvas.SetLeft(label, x);

        Canvas.SetTop(label, y);

        canvas.Children.Add(label);
    }
}
