
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AquaGuard.Core;
using Microsoft.Data.Sqlite;

namespace AquaGuard;

public partial class VisitorWindow : Window
{
    private readonly HabitatCamera camera = new(
        Environment.GetEnvironmentVariable(
            "AQUAGUARD_SENSOR_DATA_DIRECTORY"));

    private readonly Hub hub;

    private readonly Action returnToLogin;

    private readonly DispatcherTimer refresh = new()
    {
        Interval = TimeSpan.FromSeconds(1)
    };

    internal VisitorWindow(
        Hub hub,
        Action returnToLogin)
    {
        this.hub = hub;
        this.returnToLogin = returnToLogin;

        InitializeComponent();

        InitializeHabitatExplorer();

        HabitatSelection.ItemsSource = hub.Habitats;

        HabitatSelection.SelectedIndex =
            hub.Habitats.Count == 0 ? -1 : 0;

        UpdateEligibility();

        ShowExplorerPage();

        refresh.Tick += (_, _) =>
        {
            if (CameraPage.Visibility != Visibility.Visible)
                return;

            UpdateEligibility(updateMessage: false);

            UpdateCamera();
        };

        Loaded += (_, _) => refresh.Start();

        Closed += (_, _) => refresh.Stop();
    }

    // HABITAT EXPLORER

    private void InitializeHabitatExplorer()
    {
        var habitats = hub.Habitats
            .OrderBy(habitat => GetHabitatOrder(habitat.HabitatId))
            .ThenBy(habitat => habitat.Name)
            .Select(CreateHabitatCard)
            .ToList();

        HabitatCards.ItemsSource = habitats;

        int count = habitats.Count;

        HabitatCountText.Text = count == 1
            ? "1 habitat available"
            : $"{count} habitats available";

        EmptyHabitatMessage.Visibility = count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;

        CameraNav.IsEnabled = count > 0;
    }

    private static int GetHabitatOrder(string habitatId)
    {
        return habitatId.ToLowerInvariant() switch
        {
            "reef" => 0,
            "freshwater" => 1,
            _ => 2
        };
    }

    private static VisitorHabitatCard CreateHabitatCard(
        Habitat habitat)
    {
        string name = MainWindow.FormatHabitatName(
            habitat.Name);

        string ecosystem;

        string description;

        string? previewPath;

        switch (habitat.HabitatId.ToLowerInvariant())
        {
            case "reef":

                ecosystem = "MARINE ECOSYSTEM";

                description =
                    "Discover a vibrant saltwater world "
                    + "filled with coral and marine life.";

                previewPath =
                    "/AquaGuard;component/Assets/ReefPreview.png";

                break;

            case "freshwater":

                ecosystem = "FRESHWATER ECOSYSTEM";

                description =
                    "Discover a peaceful underwater environment "
                    + "surrounded by aquatic plants.";

                previewPath =
                    "/AquaGuard;component/Assets/FreshWaterPreview.png";

                break;

            default:

                ecosystem = "AQUATIC ECOSYSTEM";

                description =
                    $"Explore the {name} habitat and "
                    + "discover its underwater environment.";

                previewPath = null;

                break;
        }

        BitmapImage? previewImage = LoadPreviewImage(
            previewPath);

        return new VisitorHabitatCard(
            habitat,
            name,
            ecosystem,
            description,
            previewImage);
    }

    // HABITAT PREVIEW IMAGES

    private static BitmapImage? LoadPreviewImage(
        string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            var image = new BitmapImage();

            image.BeginInit();

            image.UriSource = new Uri(
                $"pack://application:,,,{path}",
                UriKind.Absolute);

            image.CacheOption = BitmapCacheOption.OnLoad;

            image.EndInit();

            image.Freeze();

            return image;
        }
        catch (Exception error) when (
            error is IOException
                or UnauthorizedAccessException
                or NotSupportedException
                or FileFormatException
                or ArgumentException
                or InvalidOperationException)
        {
            return null;
        }
    }

    // VISITOR NAVIGATION

    private void OpenExplorer(
        object sender,
        RoutedEventArgs e)
    {
        ShowExplorerPage();
    }

    private void OpenCamera(
        object sender,
        RoutedEventArgs e)
    {
        ShowCameraPage();
    }

    private void ExploreHabitat(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is not Button button ||
            button.CommandParameter is not Habitat habitat)
        {
            return;
        }

        HabitatSelection.SelectedItem = habitat;

        ShowCameraPage();
    }

    private void ShowExplorerPage()
    {
        ExplorerPage.Visibility = Visibility.Visible;

        CameraPage.Visibility = Visibility.Collapsed;

        VisitorTagline.Visibility = Visibility.Visible;

        HabitatSelectorPanel.Visibility =
            Visibility.Collapsed;

        ExplorerNav.Tag = "Selected";

        CameraNav.Tag = null;
    }

    private void ShowCameraPage()
    {
        if (hub.Habitats.Count == 0)
            return;

        ExplorerPage.Visibility = Visibility.Collapsed;

        CameraPage.Visibility = Visibility.Visible;

        VisitorTagline.Visibility = Visibility.Collapsed;

        HabitatSelectorPanel.Visibility =
            Visibility.Visible;

        ExplorerNav.Tag = null;

        CameraNav.Tag = "Selected";

        if (HabitatSelection.SelectedItem is null)
            HabitatSelection.SelectedIndex = 0;

        UpdateCamera();

        UpdateEligibility();
    }

    // HABITAT SELECTION

    private void SelectHabitat(
        object sender,
        RoutedEventArgs e)
    {
        if (CameraImage is null ||
            CameraStatus is null ||
            FeedButton is null ||
            FeedingStatus is null)
        {
            return;
        }

        UpdateCamera();

        UpdateEligibility();
    }

    // SIMULATED CAMERA

    private void UpdateCamera()
    {
        CameraImage.Source = null;

        CameraStatus.Text =
            "Camera unavailable for the selected habitat.";

        if (HabitatSelection.SelectedItem
            is not Habitat habitat)
        {
            CameraStatus.Text =
                "Select a habitat to view its camera.";

            return;
        }

        string? path = camera.FindSnapshot(
            habitat.HabitatId);

        if (path is null)
            return;

        try
        {
            using var stream = File.Open(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            var image = new BitmapImage();

            image.BeginInit();

            image.CacheOption =
                BitmapCacheOption.OnLoad;

            image.StreamSource = stream;

            image.EndInit();

            image.Freeze();

            CameraImage.Source = image;

            CameraStatus.Text = "";
        }
        catch (Exception error) when (
            error is IOException
                or UnauthorizedAccessException
                or NotSupportedException
                or FileFormatException
                or ArgumentException)
        {
            CameraStatus.Text =
                "Camera unavailable for the selected habitat.";
        }
    }

    // FEEDING ELIGIBILITY

    private void UpdateEligibility(
        bool updateMessage = true)
    {
        bool eligible;

        try
        {
            eligible =
                HabitatSelection.SelectedItem is Habitat habitat
                && hub.CanFeed(habitat.HabitatId);
        }
        catch (SqliteException)
        {
            FeedButton.IsEnabled = false;

            FeedingStatus.Text =
                "Feeding history is unavailable.";

            return;
        }

        if (updateMessage ||
            FeedButton.IsEnabled != eligible)
        {
            FeedingStatus.Text = eligible
                ? "Feeding is available."
                : "Feeding is unavailable.";
        }

        FeedButton.IsEnabled = eligible;
    }

    // SIMULATED DONATION AND FEEDING

    private void Feed(
        object sender,
        RoutedEventArgs e)
    {
        if (HabitatSelection.SelectedItem
            is not Habitat habitat)
        {
            return;
        }

        try
        {
            bool success = hub.RequestVisitorFeeding(
                habitat.HabitatId,
                2m);

            UpdateEligibility();

            FeedingStatus.Text = success
                ? "One simulated portion dispensed."
                : "Feeding is unavailable.";
        }
        catch (SqliteException)
        {
            FeedButton.IsEnabled = false;

            FeedingStatus.Text =
                "Could not record the feeding. "
                + "No portion was dispensed.";
        }
    }

    // RETURN TO MODE SELECTION

    private void BackToLogin(
        object sender,
        RoutedEventArgs e)
    {
        returnToLogin();

        Close();
    }
}

// HABITAT CARD PRESENTATION MODEL

internal sealed record VisitorHabitatCard(
    Habitat Habitat,
    string Name,
    string Ecosystem,
    string Description,
    BitmapImage? PreviewImage);
