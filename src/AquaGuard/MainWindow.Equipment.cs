
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using AquaGuard.Devices.Equipment;
using ShapePath = System.Windows.Shapes.Path;

namespace AquaGuard;

public partial class MainWindow
{
    // EQUIPMENT ICONS
    // Same vector symbols used by the staff dashboard.

    private const string PumpIcon =
        "M 12,12 C 4,10 3,2 9,2 " +
        "C 14,2 14,8 12,12 " +
        "M 12,12 C 17,5 25,7 23,13 " +
        "C 21,18 15,15 12,12 " +
        "M 12,12 C 16,20 10,25 6,21 " +
        "C 2,17 7,12 12,12";

    private const string AeratorIcon =
        "M 10,7 A 4,4 0 1 1 2,7 " +
        "A 4,4 0 1 1 10,7 " +
        "M 23,5 A 4,4 0 1 1 15,5 " +
        "A 4,4 0 1 1 23,5 " +
        "M 19,17 A 4,4 0 1 1 11,17 " +
        "A 4,4 0 1 1 19,17 " +
        "M 7,20 A 3,3 0 1 1 1,20 " +
        "A 3,3 0 1 1 7,20";

    private const string FilterIcon =
        "M 4,2 H 20 Q 22,2 22,4 V 6 " +
        "Q 22,8 20,8 H 4 Q 2,8 2,6 " +
        "V 4 Q 2,2 4,2 Z " +
        "M 4,10 H 20 Q 22,10 22,12 " +
        "V 14 Q 22,16 20,16 H 4 " +
        "Q 2,16 2,14 V 12 Q 2,10 4,10 Z " +
        "M 4,18 H 20 Q 22,18 22,20 " +
        "V 22 Q 22,24 20,24 H 4 " +
        "Q 2,24 2,22 V 20 Q 2,18 4,18 Z";

    private const string HeaterIcon =
        "M 9,15 V 5 A 3,3 0 0 1 15,5 " +
        "V 15 A 6,6 0 1 1 9,15 Z " +
        "M 12,7 V 19 " +
        "M 14,19 A 2,2 0 1 1 10,19 " +
        "A 2,2 0 1 1 14,19";

    private const string FeederIcon =
        "M 2,12 H 22 V 22 H 2 Z " +
        "M 5,5 L 5,6 M 10,2 L 10,3 " +
        "M 15,5 L 15,6 M 20,3 L 20,4 " +
        "M 8,8 L 8,9 M 17,8 L 17,9";

    // EQUIPMENT PRESENTATION STATE

    private bool equipmentPanelInitialized;

    private Slider? pumpTargetSlider;
    private Slider? aeratorTargetSlider;

    private TextBlock? pumpLiveValue;
    private TextBlock? aeratorLiveValue;
    private TextBlock? heaterLiveValue;
    private TextBlock? heaterAppliedTarget;

    private Border? pumpStateBadge;
    private Border? aeratorStateBadge;
    private Border? filterStateBadge;
    private Border? feederStateBadge;

    private TextBlock? feedbackHeading;
    private Border? feedbackMessageBorder;
    private ShapePath? feedbackIcon;

    private ControlTemplate? equipmentSwitchTemplate;
    private ControlTemplate? equipmentSliderTemplate;

    // INITIALIZATION

    private void InitializeEquipmentPanel()
    {
        if (equipmentPanelInitialized)
            return;

        // Retain the original named controls.
        // Their existing command handlers and test references
        // continue to work.

        FrameworkElement[] controls =
        [
            PumpCurrent,
            AeratorCurrent,
            HeaterCurrent,
            FilterCurrent,
            FeederCurrent,

            PumpSpeed,
            PumpApply,
            PumpToggle,

            AeratorOutput,
            AeratorApply,
            AeratorToggle,

            HeaterTarget,
            HeaterApply,

            FilterToggle,
            FeederToggle,

            CommandFeedback
        ];

        foreach (FrameworkElement control in controls)
        {
            DetachEquipmentControl(control);
        }

        equipmentSwitchTemplate =
            CreateEquipmentSwitchTemplate();

        equipmentSliderTemplate =
            CreateEquipmentSliderTemplate();

        var root = new StackPanel
        {
            Margin = new Thickness(20, 16, 20, 16)
        };

        var title = new TextBlock
        {
            Text = "Equipment controls",
            Style = (Style)FindResource("PageTitle")
        };

        var subtitle = new TextBlock
        {
            Text =
                "Manage life-support equipment for the selected habitat.",

            Style = (Style)FindResource("PageSubtitle")
        };

        root.Children.Add(title);
        root.Children.Add(subtitle);

        // TOP ROW: PUMP, AERATOR, HEATER

        var topRow = new UniformGrid
        {
            Margin = new Thickness(0, 0, 0, 12)
        };

        topRow.SetBinding(
            UniformGrid.ColumnsProperty,
            new Binding(nameof(EquipmentColumns))
            {
                Source = this
            });

        pumpLiveValue = CreateEquipmentValue();

        pumpStateBadge = CreateEquipmentBadge();

        pumpTargetSlider =
            CreatePercentageSlider(
                PumpSpeed,
                "Requested pump speed");

        Border pumpCard = CreatePercentageCard(
            "Circulation pump",
            "Water circulation and mixing.",
            PumpIcon,
            "Current speed",
            "Target speed (%)",
            pumpLiveValue,
            pumpStateBadge,
            PumpSpeed,
            pumpTargetSlider,
            PumpApply,
            PumpToggle);

        pumpCard.Margin =
            new Thickness(0, 0, 12, 0);

        topRow.Children.Add(pumpCard);

        aeratorLiveValue = CreateEquipmentValue();

        aeratorStateBadge = CreateEquipmentBadge();

        aeratorTargetSlider =
            CreatePercentageSlider(
                AeratorOutput,
                "Requested aerator output");

        Border aeratorCard = CreatePercentageCard(
            "Aerator",
            "Adds oxygen to the water.",
            AeratorIcon,
            "Current output",
            "Target output (%)",
            aeratorLiveValue,
            aeratorStateBadge,
            AeratorOutput,
            aeratorTargetSlider,
            AeratorApply,
            AeratorToggle);

        aeratorCard.Margin =
            new Thickness(0, 0, 12, 0);

        topRow.Children.Add(aeratorCard);

        topRow.Children.Add(CreateHeaterCard());

        root.Children.Add(topRow);

        // SECOND ROW: FILTER AND FEEDER

        var bottomRow = new UniformGrid
        {
            Columns = 2,
            Margin = new Thickness(0, 0, 0, 12)
        };

        filterStateBadge = CreateEquipmentBadge();

        Border filterCard = CreateSwitchCard(
            "Filter",
            "Controls the selected habitat's filtration system.",
            FilterIcon,
            filterStateBadge,
            FilterToggle);

        filterCard.Margin =
            new Thickness(0, 0, 12, 0);

        bottomRow.Children.Add(filterCard);

        feederStateBadge = CreateEquipmentBadge();

        bottomRow.Children.Add(
            CreateSwitchCard(
                "Food dispenser",
                "Visitor feeding requires an enabled dispenser " +
                "and an eligible request.",
                FeederIcon,
                feederStateBadge,
                FeederToggle));

        root.Children.Add(bottomRow);

        // COMMAND FEEDBACK

        root.Children.Add(CreateEquipmentFeedbackPanel());

        var footer = CreateEquipmentText(
            "SIMULATED EQUIPMENT · Commands target the local Hub.",
            12,
            "muted");

        footer.Margin =
            new Thickness(0, 12, 0, 0);

        root.Children.Add(footer);

        // These original presentation fields are retained
        // for compatibility with MainWindow.Pages.cs.

        var compatibilityFields = new StackPanel
        {
            Visibility = Visibility.Collapsed
        };

        compatibilityFields.Children.Add(PumpCurrent);
        compatibilityFields.Children.Add(AeratorCurrent);
        compatibilityFields.Children.Add(HeaterCurrent);
        compatibilityFields.Children.Add(FilterCurrent);
        compatibilityFields.Children.Add(FeederCurrent);

        root.Children.Add(compatibilityFields);

        EquipmentPage.Content = root;

        equipmentPanelInitialized = true;

        SetEquipmentFeedback("", null);
    }

    private static void DetachEquipmentControl(
        FrameworkElement control)
    {
        if (control.Parent is Panel parent)
        {
            parent.Children.Remove(control);
        }
        else if (control.Parent is Decorator decorator)
        {
            decorator.Child = null;
        }
        else if (control.Parent is ContentControl content)
        {
            content.Content = null;
        }
    }

    // SHARED PRESENTATION HELPERS

    private Brush EquipmentBrush(string name)
    {
        return (Brush)FindResource(
            $"AquaGuard.Brush.{name}");
    }

    private TextBlock CreateEquipmentText(
        string text,
        double size = 14,
        string color = "ink",
        bool bold = false)
    {
        return new TextBlock
        {
            Text = text,

            FontSize = size,

            FontWeight = bold
                ? FontWeights.SemiBold
                : FontWeights.Normal,

            Foreground = EquipmentBrush(color),

            TextWrapping = TextWrapping.Wrap
        };
    }

    private TextBlock CreateEquipmentValue()
    {
        return CreateEquipmentText(
            "—",
            28,
            "ink",
            true);
    }

    private Border CreateEquipmentCard()
    {
        return new Border
        {
            Style = (Style)FindResource("PageCard"),

            Padding = new Thickness(16)
        };
    }

    private ShapePath CreateEquipmentIcon(
        string geometry,
        double size = 34)
    {
        return new ShapePath
        {
            Data = Geometry.Parse(geometry),

            Stroke = EquipmentBrush("nav"),

            StrokeThickness = 1.8,

            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,

            Stretch = Stretch.Uniform,

            Width = size,
            Height = size,

            VerticalAlignment =
                VerticalAlignment.Center,

            Margin = new Thickness(0, 0, 12, 0)
        };
    }

    private Border CreateEquipmentDivider()
    {
        return new Border
        {
            Height = 1,

            Background = EquipmentBrush("border"),

            Margin = new Thickness(0, 10, 0, 12)
        };
    }

    // EQUIPMENT STATE BADGES

    private Border CreateEquipmentBadge()
    {
        var dot = new System.Windows.Shapes.Ellipse
        {
            Width = 8,
            Height = 8,

            Fill = EquipmentBrush("muted"),

            VerticalAlignment =
                VerticalAlignment.Center,

            Margin = new Thickness(0, 0, 6, 0)
        };

        var label = CreateEquipmentText(
            "Unavailable",
            12,
            "muted",
            true);

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };

        content.Children.Add(dot);
        content.Children.Add(label);

        return new Border
        {
            Background = EquipmentBrush("disabled"),

            CornerRadius = new CornerRadius(8),

            Padding = new Thickness(9, 5, 9, 5),

            VerticalAlignment =
                VerticalAlignment.Center,

            Child = content
        };
    }

    private void UpdateEquipmentBadge(
        Border? badge,
        string status)
    {
        if (badge?.Child is not StackPanel content)
            return;

        bool active =
            status == "On" ||
            status == "Enabled";

        string color =
            active ? "normal" : "muted";

        badge.Background =
            EquipmentBrush(
                active ? "normalBg" : "disabled");

        if (content.Children[0] is
            System.Windows.Shapes.Ellipse dot)
        {
            dot.Fill = EquipmentBrush(color);
        }

        if (content.Children[1] is TextBlock text)
        {
            text.Text = status;
            text.Foreground = EquipmentBrush(color);
        }
    }

    // CARD HEADERS

    private DockPanel CreateEquipmentHeader(
        string title,
        string description,
        string geometry,
        Border? badge = null)
    {
        var header = new DockPanel
        {
            LastChildFill = true,
            MinHeight = 48
        };

        if (badge is not null)
        {
            DockPanel.SetDock(badge, Dock.Right);

            badge.Margin =
                new Thickness(8, 0, 0, 0);

            header.Children.Add(badge);
        }

        ShapePath icon =
            CreateEquipmentIcon(geometry);

        DockPanel.SetDock(icon, Dock.Left);

        header.Children.Add(icon);

        var text = new StackPanel
        {
            VerticalAlignment =
                VerticalAlignment.Center
        };

        text.Children.Add(
            CreateEquipmentText(
                title,
                18,
                "ink",
                true));

        var subtitle = CreateEquipmentText(
            description,
            12,
            "muted");

        subtitle.Margin =
            new Thickness(0, 3, 0, 0);

        text.Children.Add(subtitle);

        header.Children.Add(text);

        return header;
    }

    // PUMP AND AERATOR CARDS

    private Border CreatePercentageCard(
        string title,
        string description,
        string icon,
        string currentLabel,
        string targetLabel,
        TextBlock currentValue,
        Border badge,
        TextBox targetInput,
        Slider slider,
        Button applyButton,
        Button switchButton)
    {
        Border card = CreateEquipmentCard();

        var content = new Grid();

        content.RowDefinitions.Add(
            new RowDefinition
            {
                Height = new GridLength(
                    1,
                    GridUnitType.Star)
            });

        content.RowDefinitions.Add(
            new RowDefinition
            {
                Height = GridLength.Auto
            });

        var body = new StackPanel();

        body.Children.Add(
            CreateEquipmentHeader(
                title,
                description,
                icon,
                badge));

        body.Children.Add(
            CreateEquipmentDivider());

        var values = new Grid
        {
            Margin = new Thickness(0, 0, 0, 10)
        };

        values.ColumnDefinitions.Add(
            new ColumnDefinition());

        values.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = new GridLength(12)
            });

        values.ColumnDefinitions.Add(
            new ColumnDefinition());

        var current = new StackPanel();

        current.Children.Add(
            CreateEquipmentText(
                currentLabel,
                13,
                "muted"));

        current.Children.Add(currentValue);

        values.Children.Add(current);

        var separator = new Border
        {
            Width = 1,

            Background = EquipmentBrush("border"),

            HorizontalAlignment =
                HorizontalAlignment.Center,

            Margin = new Thickness(0, 3, 0, 3)
        };

        Grid.SetColumn(separator, 1);

        values.Children.Add(separator);

        var target = new StackPanel();

        target.Children.Add(
            CreateEquipmentText(
                targetLabel,
                13,
                "muted"));

        target.Children.Add(
            CreateNumericStepper(
                targetInput,
                () => StepPercentage(targetInput, -1),
                () => StepPercentage(targetInput, 1)));

        Grid.SetColumn(target, 2);

        values.Children.Add(target);

        body.Children.Add(values);

        body.Children.Add(slider);

        var endpoints = new DockPanel
        {
            LastChildFill = true,

            Margin = new Thickness(2, 2, 2, 8)
        };

        var maximum = CreateEquipmentText(
            "100%",
            12,
            "muted");

        DockPanel.SetDock(maximum, Dock.Right);

        endpoints.Children.Add(maximum);

        endpoints.Children.Add(
            CreateEquipmentText(
                "0%",
                12,
                "muted"));

        body.Children.Add(endpoints);

        content.Children.Add(body);

        ConfigureEquipmentApplyButton(applyButton);

        ConfigureEquipmentSwitch(switchButton);

        var actions = new WrapPanel
        {
            Margin = new Thickness(0, 10, 0, 0)
        };

        applyButton.Margin =
            new Thickness(0, 0, 10, 4);

        switchButton.Margin =
            new Thickness(0, 0, 0, 4);

        actions.Children.Add(applyButton);
        actions.Children.Add(switchButton);

        Grid.SetRow(actions, 1);

        content.Children.Add(actions);

        card.Child = content;

        card.MinHeight = 270;

        return card;
    }

    // HEATER CARD

    private Border CreateHeaterCard()
    {
        Border card = CreateEquipmentCard();

        card.MinHeight = 270;

        var content = new Grid();

        content.RowDefinitions.Add(
            new RowDefinition
            {
                Height = new GridLength(
                    1,
                    GridUnitType.Star)
            });

        content.RowDefinitions.Add(
            new RowDefinition
            {
                Height = GridLength.Auto
            });

        var body = new StackPanel();

        body.Children.Add(
            CreateEquipmentHeader(
                "Heater / chiller",
                "Controls water temperature.",
                HeaterIcon));

        body.Children.Add(
            CreateEquipmentDivider());

        var values = new Grid();

        values.ColumnDefinitions.Add(
            new ColumnDefinition());

        values.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = new GridLength(12)
            });

        values.ColumnDefinitions.Add(
            new ColumnDefinition());

        var current = new StackPanel();

        current.Children.Add(
            CreateEquipmentText(
                "Current temperature",
                13,
                "muted"));

        heaterLiveValue =
            CreateEquipmentValue();

        current.Children.Add(heaterLiveValue);

        values.Children.Add(current);

        var separator = new Border
        {
            Width = 1,

            Background = EquipmentBrush("border"),

            HorizontalAlignment =
                HorizontalAlignment.Center,

            Margin = new Thickness(0, 3, 0, 3)
        };

        Grid.SetColumn(separator, 1);

        values.Children.Add(separator);

        var target = new StackPanel();

        target.Children.Add(
            CreateEquipmentText(
                "Target temperature (°C)",
                13,
                "muted"));

        target.Children.Add(
            CreateNumericStepper(
                HeaterTarget,
                () => StepHeaterTarget(-0.5m),
                () => StepHeaterTarget(0.5m)));

        Grid.SetColumn(target, 2);

        values.Children.Add(target);

        body.Children.Add(values);

        var range = CreateEquipmentText(
            "15–32 °C · increments of 0.5 °C",
            12,
            "muted");

        range.Margin =
            new Thickness(0, 12, 0, 6);

        body.Children.Add(range);

        heaterAppliedTarget = CreateEquipmentText(
            "No target configured",
            13,
            "muted");

        body.Children.Add(heaterAppliedTarget);

        content.Children.Add(body);

        ConfigureEquipmentApplyButton(HeaterApply);

        HeaterApply.HorizontalAlignment =
            HorizontalAlignment.Left;

        HeaterApply.Margin =
            new Thickness(0, 10, 0, 4);

        Grid.SetRow(HeaterApply, 1);

        content.Children.Add(HeaterApply);

        card.Child = content;

        return card;
    }

    // FILTER AND FEEDER CARDS

    private Border CreateSwitchCard(
        string title,
        string description,
        string icon,
        Border badge,
        Button switchButton)
    {
        Border card = CreateEquipmentCard();

        card.MinHeight = 140;

        var body = new StackPanel();

        body.Children.Add(
            CreateEquipmentHeader(
                title,
                description,
                icon,
                badge));

        body.Children.Add(
            CreateEquipmentDivider());

        ConfigureEquipmentSwitch(switchButton);

        switchButton.HorizontalAlignment =
            HorizontalAlignment.Left;

        switchButton.Margin =
            new Thickness(0);

        body.Children.Add(switchButton);

        card.Child = body;

        return card;
    }

    // NUMERIC INPUTS

    private Grid CreateNumericStepper(
        TextBox input,
        Action decrease,
        Action increase)
    {
        var grid = new Grid
        {
            Margin = new Thickness(0, 5, 0, 0)
        };

        grid.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = new GridLength(30)
            });

        grid.ColumnDefinitions.Add(
            new ColumnDefinition());

        grid.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = new GridLength(30)
            });

        var minus = CreateStepperButton(
            "−",
            input,
            decrease);

        var plus = CreateStepperButton(
            "+",
            input,
            increase);

        input.Margin = new Thickness(4, 0, 4, 0);

        input.Padding = new Thickness(4, 6, 4, 6);

        input.MinHeight = 38;

        input.FontSize = 15;

        input.TextAlignment = TextAlignment.Center;

        input.HorizontalAlignment =
            HorizontalAlignment.Stretch;

        Grid.SetColumn(input, 1);

        Grid.SetColumn(plus, 2);

        grid.Children.Add(minus);
        grid.Children.Add(input);
        grid.Children.Add(plus);

        return grid;
    }

    private Button CreateStepperButton(
        string symbol,
        TextBox input,
        Action action)
    {
        var button = new Button
        {
            Content = symbol,

            Style = (Style)FindResource(
                "AquaGuard.Button.Secondary"),

            FontSize = 18,

            MinHeight = 38,

            Padding = new Thickness(0),

            HorizontalAlignment =
                HorizontalAlignment.Stretch
        };

        AutomationProperties.SetName(
            button,
            symbol == "+"
                ? $"Increase {input.Name}"
                : $"Decrease {input.Name}");

        button.SetBinding(
            UIElement.IsEnabledProperty,
            new Binding(nameof(IsEnabled))
            {
                Source = input
            });

        button.Click += (_, _) => action();

        return button;
    }

    private static void StepPercentage(
        TextBox input,
        int amount)
    {
        if (!int.TryParse(
                input.Text,
                NumberStyles.Integer,
                CultureInfo.CurrentCulture,
                out int current))
        {
            current = 0;
        }

        current = Math.Clamp(current, 0, 100);

        int next = Math.Clamp(
            current + amount,
            0,
            100);

        input.Text = next.ToString(
            CultureInfo.CurrentCulture);
    }

    private double? GetMeasuredWaterTemperature()
    {
        var temperature =
            GetOrderedReadingsForSelectedHabitat()
                .FirstOrDefault(
                    reading => string.Equals(
                        reading.DeviceId,
                        "temperature",
                        StringComparison.OrdinalIgnoreCase));

        if (temperature?.Value is double value &&
            double.IsFinite(value))
        {
            return value;
        }

        return null;
    }

    private void StepHeaterTarget(decimal amount)
    {
        if (!HeaterTarget.IsEnabled)
            return;

        bool hasTarget = decimal.TryParse(
            HeaterTarget.Text,
            NumberStyles.AllowLeadingSign |
            NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowLeadingWhite |
            NumberStyles.AllowTrailingWhite,
            CultureInfo.CurrentCulture,
            out decimal current);

        if (!hasTarget)
        {
            double? measured =
                GetMeasuredWaterTemperature();

            if (measured.HasValue &&
                measured.Value >= 15 &&
                measured.Value <= 32)
            {
                current =
                    Math.Round(
                        (decimal)measured.Value * 2,
                        MidpointRounding.AwayFromZero) / 2;
            }
            else
            {
                current = 15m;
            }

            // Initialize the requested target without
            // sending a command to the Hub.

            HeaterTarget.Text =
                current.ToString(
                    "0.0",
                    CultureInfo.CurrentCulture);

            return;
        }

        current = Math.Clamp(current, 15m, 32m);

        current =
            Math.Round(
                current * 2,
                MidpointRounding.AwayFromZero) / 2;

        decimal next = Math.Clamp(
            current + amount,
            15m,
            32m);

        HeaterTarget.Text =
            next.ToString(
                "0.0",
                CultureInfo.CurrentCulture);
    }

    // SLIDERS

    private Slider CreatePercentageSlider(
        TextBox input,
        string accessibleName)
    {
        var slider = new Slider
        {
            Minimum = 0,

            Maximum = 100,

            Value = 0,

            TickFrequency = 1,

            IsSnapToTickEnabled = true,

            IsMoveToPointEnabled = true,

            SmallChange = 1,

            LargeChange = 10,

            Height = 28,

            Template = equipmentSliderTemplate,

            Margin = new Thickness(0, 2, 0, 0)
        };

        AutomationProperties.SetName(
            slider,
            accessibleName);

        slider.SetBinding(
            UIElement.IsEnabledProperty,
            new Binding(nameof(IsEnabled))
            {
                Source = input
            });

        bool synchronizing = false;

        // Slider changes only modify the requested input.
        // No equipment command is sent here.

        slider.ValueChanged += (_, _) =>
        {
            if (synchronizing)
                return;

            synchronizing = true;

            try
            {
                input.Text =
                    ((int)Math.Round(slider.Value))
                    .ToString(
                        CultureInfo.CurrentCulture);
            }
            finally
            {
                synchronizing = false;
            }
        };

        // Numeric typing updates the slider when valid.
        // Invalid input is preserved for normal validation.

        input.TextChanged += (_, _) =>
        {
            if (synchronizing)
                return;

            synchronizing = true;

            try
            {
                if (int.TryParse(
                        input.Text,
                        NumberStyles.Integer,
                        CultureInfo.CurrentCulture,
                        out int value)
                    && value >= 0
                    && value <= 100)
                {
                    slider.Value = value;
                }
                else if (
                    string.IsNullOrWhiteSpace(input.Text))
                {
                    slider.Value = 0;
                }
            }
            finally
            {
                synchronizing = false;
            }
        };

        return slider;
    }

    private static ControlTemplate
        CreateEquipmentSliderTemplate()
    {
        const string xaml = """
            <ControlTemplate
                xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                TargetType="Slider">

                <Grid Background="Transparent">

                    <Track x:Name="PART_Track"
                           Minimum="{TemplateBinding Minimum}"
                           Maximum="{TemplateBinding Maximum}"
                           Value="{Binding Value,
                               RelativeSource={RelativeSource TemplatedParent},
                               Mode=TwoWay}">

                        <Track.DecreaseRepeatButton>

                            <RepeatButton
                                Command="{x:Static Slider.DecreaseLarge}"
                                Focusable="False"
                                IsTabStop="False">

                                <RepeatButton.Template>

                                    <ControlTemplate
                                        TargetType="RepeatButton">

                                        <Border
                                            Background="{DynamicResource AquaGuard.Brush.primary}"
                                            Height="6"
                                            CornerRadius="3"
                                            VerticalAlignment="Center"/>

                                    </ControlTemplate>

                                </RepeatButton.Template>

                            </RepeatButton>

                        </Track.DecreaseRepeatButton>

                        <Track.Thumb>

                            <Thumb Width="18"
                                   Height="18">

                                <Thumb.Template>

                                    <ControlTemplate TargetType="Thumb">

                                        <Border
                                            Background="White"
                                            BorderBrush="{DynamicResource AquaGuard.Brush.primary}"
                                            BorderThickness="1.5"
                                            CornerRadius="9"/>

                                    </ControlTemplate>

                                </Thumb.Template>

                            </Thumb>

                        </Track.Thumb>

                        <Track.IncreaseRepeatButton>

                            <RepeatButton
                                Command="{x:Static Slider.IncreaseLarge}"
                                Focusable="False"
                                IsTabStop="False">

                                <RepeatButton.Template>

                                    <ControlTemplate
                                        TargetType="RepeatButton">

                                        <Border
                                            Background="{DynamicResource AquaGuard.Brush.border}"
                                            Height="6"
                                            CornerRadius="3"
                                            VerticalAlignment="Center"/>

                                    </ControlTemplate>

                                </RepeatButton.Template>

                            </RepeatButton>

                        </Track.IncreaseRepeatButton>

                    </Track>

                </Grid>

                <ControlTemplate.Triggers>

                    <Trigger Property="IsEnabled"
                             Value="False">

                        <Setter Property="Opacity"
                                Value="0.45"/>

                    </Trigger>

                </ControlTemplate.Triggers>

            </ControlTemplate>
            """;

        return (ControlTemplate)XamlReader.Parse(xaml);
    }

    // EQUIPMENT POWER CONTROLS

    private void ConfigureEquipmentApplyButton(
        Button button)
    {
        button.Style = (Style)FindResource(
            "AquaGuard.Button.Primary");

        button.FontSize = 14;

        button.MinHeight = 42;

        button.Padding =
            new Thickness(14, 8, 14, 8);
    }

    private void ConfigureEquipmentSwitch(
        Button button)
    {
        // Keep the original Button type and Click handler.
        // The switch appearance is determined by actual
        // device state, not by optimistic UI changes.

        button.Template = equipmentSwitchTemplate;

        button.Background = Brushes.Transparent;

        button.BorderThickness = new Thickness(0);

        button.FontSize = 13;

        button.FontWeight = FontWeights.SemiBold;

        button.MinHeight = 42;

        button.Padding = new Thickness(0, 4, 0, 4);

        button.Cursor = System.Windows.Input.Cursors.Hand;

        button.HorizontalContentAlignment =
            HorizontalAlignment.Left;

        button.Tag = "Off";
    }

    private static ControlTemplate
        CreateEquipmentSwitchTemplate()
    {
        const string xaml = """
            <ControlTemplate
                xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                TargetType="Button">

                <Border Background="Transparent"
                        Padding="{TemplateBinding Padding}">

                    <StackPanel Orientation="Horizontal"
                                VerticalAlignment="Center">

                        <Border x:Name="SwitchTrack"
                                Width="42"
                                Height="23"
                                CornerRadius="12"
                                Background="#AEBBC4"
                                VerticalAlignment="Center"
                                Margin="0,0,8,0">

                            <Ellipse x:Name="SwitchThumb"
                                     Width="17"
                                     Height="17"
                                     Fill="White"
                                     Margin="3"
                                     HorizontalAlignment="Left"
                                     VerticalAlignment="Center"/>

                        </Border>

                        <ContentPresenter
                            VerticalAlignment="Center"
                            RecognizesAccessKey="True"/>

                    </StackPanel>

                </Border>

                <ControlTemplate.Triggers>

                    <Trigger Property="Tag"
                             Value="On">

                        <Setter TargetName="SwitchTrack"
                                Property="Background"
                                Value="{DynamicResource AquaGuard.Brush.normal}"/>

                        <Setter TargetName="SwitchThumb"
                                Property="HorizontalAlignment"
                                Value="Right"/>

                    </Trigger>

                    <Trigger Property="IsMouseOver"
                             Value="True">

                        <Setter TargetName="SwitchTrack"
                                Property="Opacity"
                                Value="0.85"/>

                    </Trigger>

                    <Trigger Property="IsEnabled"
                             Value="False">

                        <Setter Property="Opacity"
                                Value="0.45"/>

                        <Setter Property="Cursor"
                                Value="Arrow"/>

                    </Trigger>

                </ControlTemplate.Triggers>

            </ControlTemplate>
            """;

        return (ControlTemplate)XamlReader.Parse(xaml);
    }

    // COMMAND FEEDBACK PANEL

    private Border CreateEquipmentFeedbackPanel()
    {
        Border card = CreateEquipmentCard();

        card.Padding = new Thickness(14);

        var content = new StackPanel();

        var title = CreateEquipmentText(
            "Command feedback",
            16,
            "ink",
            true);

        title.Margin =
            new Thickness(0, 0, 0, 8);

        content.Children.Add(title);

        feedbackMessageBorder = new Border
        {
            CornerRadius = new CornerRadius(8),

            BorderThickness = new Thickness(1),

            Padding = new Thickness(12, 10, 12, 10)
        };

        var message = new DockPanel
        {
            LastChildFill = true
        };

        feedbackIcon = CreateEquipmentIcon(
            "M 22,12 A 10,10 0 1 1 2,12 " +
            "A 10,10 0 1 1 22,12 " +
            "M 12,10 V 17 M 12,6 V 7",
            23);

        DockPanel.SetDock(
            feedbackIcon,
            Dock.Left);

        message.Children.Add(feedbackIcon);

        var text = new StackPanel();

        feedbackHeading = CreateEquipmentText(
            "Ready",
            14,
            "ink",
            true);

        text.Children.Add(feedbackHeading);

        CommandFeedback.Margin =
            new Thickness(0, 3, 0, 0);

        CommandFeedback.FontSize = 13;

        CommandFeedback.TextWrapping =
            TextWrapping.Wrap;

        text.Children.Add(CommandFeedback);

        message.Children.Add(text);

        feedbackMessageBorder.Child = message;

        content.Children.Add(
            feedbackMessageBorder);

        card.Child = content;

        return card;
    }

    private void SetEquipmentFeedback(
        string message,
        bool? success)
    {
        CommandFeedback.Text = message;

        if (feedbackHeading is null ||
            feedbackMessageBorder is null ||
            feedbackIcon is null)
        {
            return;
        }

        string color;
        string background;
        string geometry;

        if (success == true)
        {
            feedbackHeading.Text =
                "Command successful";

            color = "normal";

            background = "normalBg";

            geometry =
                "M 22,12 A 10,10 0 1 1 2,12 " +
                "A 10,10 0 1 1 22,12 " +
                "M 7,12 L 10.5,15.5 L 17,9";
        }
        else if (success == false)
        {
            feedbackHeading.Text =
                "Command rejected";

            color = "critical";

            background = "criticalBg";

            geometry =
                "M 22,12 A 10,10 0 1 1 2,12 " +
                "A 10,10 0 1 1 22,12 " +
                "M 12,6 V 13 M 12,17 V 18";
        }
        else
        {
            feedbackHeading.Text =
                "Ready";

            color = "info";

            background = "infoBg";

            geometry =
                "M 22,12 A 10,10 0 1 1 2,12 " +
                "A 10,10 0 1 1 22,12 " +
                "M 12,10 V 17 M 12,6 V 7";
        }

        feedbackHeading.Foreground =
            EquipmentBrush(color);

        feedbackMessageBorder.Background =
            EquipmentBrush(background);

        feedbackMessageBorder.BorderBrush =
            EquipmentBrush(color);

        feedbackIcon.Stroke =
            EquipmentBrush(color);

        feedbackIcon.Data =
            Geometry.Parse(geometry);

        if (string.IsNullOrWhiteSpace(message))
        {
            CommandFeedback.Text =
                "Command results appear here after an equipment action.";
        }
    }

    // LIVE EQUIPMENT REFRESH

    private void RefreshEquipmentPanel()
    {
        if (!equipmentPanelInitialized)
            return;

        var equipment = SelectedHabitat?.Equipment;

        var pump = equipment?
            .OfType<CirculationPump>()
            .SingleOrDefault();

        var aerator = equipment?
            .OfType<Aerator>()
            .SingleOrDefault();

        var heater = equipment?
            .OfType<HeaterChiller>()
            .SingleOrDefault();

        var filter = equipment?
            .OfType<FilterSystem>()
            .SingleOrDefault();

        var feeder = equipment?
            .OfType<FoodDispenser>()
            .SingleOrDefault();

        // Requested values in the text boxes and sliders
        // are deliberately not overwritten during polling.

        if (pumpLiveValue is not null)
        {
            pumpLiveValue.Text = pump is null
                ? "—"
                : $"{(pump.IsOn ? pump.SpeedPercentage : 0)}%";
        }

        if (aeratorLiveValue is not null)
        {
            aeratorLiveValue.Text = aerator is null
                ? "—"
                : $"{(aerator.IsOn ? aerator.OutputPercentage : 0)}%";
        }

        double? temperature =
            GetMeasuredWaterTemperature();

        if (heaterLiveValue is not null)
        {
            heaterLiveValue.Text =
                temperature.HasValue
                    ? $"{temperature.Value:F1} °C"
                    : "No data";
        }

        if (heaterAppliedTarget is not null)
        {
            heaterAppliedTarget.Text =
                heater is null
                    ? "Heater unavailable"
                    : heater.TargetTemperature
                        is decimal target
                            ? $"Applied target: {target:F1} °C"
                            : "No target configured";
        }

        UpdateEquipmentBadge(
            pumpStateBadge,
            pump is null
                ? "Unavailable"
                : pump.IsOn ? "On" : "Off");

        UpdateEquipmentBadge(
            aeratorStateBadge,
            aerator is null
                ? "Unavailable"
                : aerator.IsOn ? "On" : "Off");

        UpdateEquipmentBadge(
            filterStateBadge,
            filter is null
                ? "Unavailable"
                : filter.IsOn ? "On" : "Off");

        UpdateEquipmentBadge(
            feederStateBadge,
            feeder is null
                ? "Unavailable"
                : feeder.IsEnabled
                    ? "Enabled"
                    : "Disabled");

        PumpToggle.Tag =
            pump?.IsOn == true ? "On" : "Off";

        AeratorToggle.Tag =
            aerator?.IsOn == true ? "On" : "Off";

        FilterToggle.Tag =
            filter?.IsOn == true ? "On" : "Off";

        FeederToggle.Tag =
            feeder?.IsEnabled == true ? "On" : "Off";

        PumpToggle.Content = pump is null
            ? "Unavailable"
            : pump.IsOn
                ? "Turn pump off"
                : "Turn pump on";

        AeratorToggle.Content = aerator is null
            ? "Unavailable"
            : aerator.IsOn
                ? "Turn aerator off"
                : "Turn aerator on";

        FilterToggle.Content = filter is null
            ? "Unavailable"
            : filter.IsOn
                ? "Turn filter off"
                : "Turn filter on";

        FeederToggle.Content = feeder is null
            ? "Unavailable"
            : feeder.IsEnabled
                ? "Disable dispenser"
                : "Enable dispenser";
    }
}
