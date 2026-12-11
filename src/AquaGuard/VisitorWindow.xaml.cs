
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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

    private readonly DispatcherTimer animationTimer = new();

    private readonly Dictionary<string, DateTimeOffset> recentFeedings =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly TimeSpan FeedingCooldown =
        TimeSpan.FromSeconds(8);

    private GifBitmapDecoder? gifDecoder;

    private int currentFrameIndex;

    private int canvasWidth;

    private int canvasHeight;

    private byte[]? canvasPixels;

    private byte[]? previousCanvasPixels;

    private WriteableBitmap? animationBitmap;

    private GifFrameInfo? previousFrame;

    private string? activeCameraHabitat;

    private string? cameraLoadError;

    private bool initialized;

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

        animationTimer.Tick += AnimateCamera;

        refresh.Tick += (_, _) =>
        {
            if (CameraPage.Visibility != Visibility.Visible)
                return;

            UpdateEligibility();

            if (gifDecoder is null)
                UpdateFallbackCamera();
        };

        Loaded += (_, _) => refresh.Start();

        Closed += (_, _) =>
        {
            refresh.Stop();

            StopCameraAnimation();
        };

        initialized = true;

        ShowExplorerPage();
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

        return new VisitorHabitatCard(
            habitat,
            name,
            ecosystem,
            description,
            LoadPreviewImage(previewPath));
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

    private static string? GetPreviewPath(string habitatId)
    {
        return habitatId.ToLowerInvariant() switch
        {
            "reef" =>
                "/AquaGuard;component/Assets/ReefPreview.png",

            "freshwater" =>
                "/AquaGuard;component/Assets/FreshWaterPreview.png",

            _ => null
        };
    }

    private static string? GetCameraPath(string habitatId)
    {
        return habitatId.ToLowerInvariant() switch
        {
            "reef" =>
                "Assets/ReefCameraView.gif",

            "freshwater" =>
                "Assets/FreshwaterCameraView.gif",

            _ => null
        };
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
        StopCameraAnimation();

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
        if (!initialized)
            return;

        if (CameraPage.Visibility != Visibility.Visible)
            return;

        UpdateCamera();

        UpdateEligibility();
    }

    // CAMERA SELECTION

    private void UpdateCamera()
    {
        if (HabitatSelection.SelectedItem is not Habitat habitat)
        {
            StopCameraAnimation();

            CameraHabitatTitle.Text = "Habitat";

            CameraOverlayName.Text = "Habitat camera";

            CameraStatus.Text =
                "Select a habitat to view its camera.";

            CameraStatus.Visibility = Visibility.Visible;

            return;
        }

        string name = MainWindow.FormatHabitatName(
            habitat.Name);

        CameraHabitatTitle.Text = $"{name} habitat";

        CameraOverlayName.Text = $"{name} camera";

        if (activeCameraHabitat == habitat.HabitatId &&
            gifDecoder is not null)
        {
            return;
        }

        StopCameraAnimation();

        activeCameraHabitat = habitat.HabitatId;

        string? cameraPath = GetCameraPath(
            habitat.HabitatId);

        if (cameraPath is not null &&
            StartCameraAnimation(cameraPath))
        {
            return;
        }

        UpdateFallbackCamera();
    }

    // GIF ANIMATION

    private bool StartCameraAnimation(string assetPath)
    {
        try
        {
            var uri = new Uri(
                $"pack://application:,,,/AquaGuard;component/{assetPath}",
                UriKind.Absolute);

            var resource = Application.GetResourceStream(uri);

            if (resource is null)
                return false;

            using (var stream = resource.Stream)
            {
                gifDecoder = new GifBitmapDecoder(
                    stream,
                    BitmapCreateOptions.PreservePixelFormat,
                    BitmapCacheOption.OnLoad);
            }

            if (gifDecoder.Frames.Count == 0)
            {
                gifDecoder = null;

                return false;
            }

            BitmapFrame firstFrame = gifDecoder.Frames[0];

            BitmapMetadata? metadata =
                gifDecoder.Metadata as BitmapMetadata;

            canvasWidth = ReadGifMetadata(
                metadata,
                "/logscrdesc/Width",
                firstFrame.PixelWidth);

            canvasHeight = ReadGifMetadata(
                metadata,
                "/logscrdesc/Height",
                firstFrame.PixelHeight);

            if (canvasWidth <= 0 ||
                canvasHeight <= 0 ||
                canvasWidth > 4096 ||
                canvasHeight > 4096)
            {
                StopCameraAnimation();

                return false;
            }

            canvasPixels = new byte[
                checked(canvasWidth * canvasHeight * 4)];

            animationBitmap = new WriteableBitmap(
                canvasWidth,
                canvasHeight,
                96,
                96,
                PixelFormats.Pbgra32,
                null);

            currentFrameIndex = 0;

            previousFrame = null;

            previousCanvasPixels = null;

            CameraImage.Source = animationBitmap;

            CameraStatus.Visibility = Visibility.Collapsed;

            RenderGifFrame(0);

            if (gifDecoder.Frames.Count > 1)
                animationTimer.Start();

            return true;
        }
        catch (Exception error) when (IsCameraError(error))
        {
            string? habitatId = activeCameraHabitat;

            StopCameraAnimation();

            activeCameraHabitat = habitatId;

            cameraLoadError =
                "Animated preview unavailable.";

            return false;
        }
    }

    private void AnimateCamera(
        object? sender,
        EventArgs e)
    {
        if (gifDecoder is null ||
            CameraPage.Visibility != Visibility.Visible)
        {
            animationTimer.Stop();

            return;
        }

        try
        {
            currentFrameIndex++;

            if (currentFrameIndex >= gifDecoder.Frames.Count)
            {
                currentFrameIndex = 0;

                if (canvasPixels is not null)
                    Array.Clear(canvasPixels);

                previousFrame = null;

                previousCanvasPixels = null;
            }

            RenderGifFrame(currentFrameIndex);
        }
        catch (Exception error) when (IsCameraError(error))
        {
            string? habitatId = activeCameraHabitat;

            StopCameraAnimation();

            activeCameraHabitat = habitatId;

            cameraLoadError =
                "Animated preview unavailable.";

            UpdateFallbackCamera();
        }
    }

    private void RenderGifFrame(int frameIndex)
    {
        if (gifDecoder is null ||
            canvasPixels is null ||
            animationBitmap is null)
        {
            return;
        }

        BitmapFrame frame = gifDecoder.Frames[frameIndex];

        BitmapMetadata? metadata =
            frame.Metadata as BitmapMetadata;

        int left = ReadGifMetadata(
            metadata,
            "/imgdesc/Left",
            0);

        int top = ReadGifMetadata(
            metadata,
            "/imgdesc/Top",
            0);

        int delay = ReadGifMetadata(
            metadata,
            "/grctlext/Delay",
            10);

        int disposal = ReadGifMetadata(
            metadata,
            "/grctlext/Disposal",
            0);

        // Apply the previous frame's disposal method.

        if (previousFrame is not null)
        {
            if (previousFrame.Disposal == 2)
            {
                ClearGifRegion(previousFrame);
            }
            else if (previousFrame.Disposal == 3 &&
                     previousCanvasPixels is not null)
            {
                Buffer.BlockCopy(
                    previousCanvasPixels,
                    0,
                    canvasPixels,
                    0,
                    canvasPixels.Length);
            }
        }

        previousCanvasPixels = disposal == 3
            ? (byte[])canvasPixels.Clone()
            : null;

        // Convert the current frame to premultiplied BGRA.

        BitmapSource source = frame.Format == PixelFormats.Pbgra32
            ? frame
            : new FormatConvertedBitmap(
                frame,
                PixelFormats.Pbgra32,
                null,
                0);

        int frameWidth = source.PixelWidth;

        int frameHeight = source.PixelHeight;

        // Some GIF decoders return full-canvas frames.

        if (frameWidth == canvasWidth &&
            frameHeight == canvasHeight)
        {
            left = 0;

            top = 0;
        }

        int stride = checked(frameWidth * 4);

        byte[] pixels = new byte[
            checked(stride * frameHeight)];

        source.CopyPixels(
            pixels,
            stride,
            0);

        int drawWidth = Math.Min(
            frameWidth,
            canvasWidth - left);

        int drawHeight = Math.Min(
            frameHeight,
            canvasHeight - top);

        // Composite the GIF frame over the current canvas.

        if (left >= 0 &&
            top >= 0 &&
            drawWidth > 0 &&
            drawHeight > 0)
        {
            for (int y = 0; y < drawHeight; y++)
            {
                for (int x = 0; x < drawWidth; x++)
                {
                    int sourceIndex =
                        y * stride + x * 4;

                    int targetIndex =
                        ((top + y) * canvasWidth + left + x) * 4;

                    int alpha = pixels[sourceIndex + 3];

                    if (alpha == 0)
                        continue;

                    if (alpha == 255)
                    {
                        canvasPixels[targetIndex] =
                            pixels[sourceIndex];

                        canvasPixels[targetIndex + 1] =
                            pixels[sourceIndex + 1];

                        canvasPixels[targetIndex + 2] =
                            pixels[sourceIndex + 2];

                        canvasPixels[targetIndex + 3] = 255;

                        continue;
                    }

                    int inverseAlpha = 255 - alpha;

                    for (int channel = 0; channel < 4; channel++)
                    {
                        int value =
                            pixels[sourceIndex + channel]
                            + canvasPixels[targetIndex + channel]
                            * inverseAlpha / 255;

                        canvasPixels[targetIndex + channel] =
                            (byte)Math.Min(255, value);
                    }
                }
            }
        }

        animationBitmap.WritePixels(
            new Int32Rect(
                0,
                0,
                canvasWidth,
                canvasHeight),
            canvasPixels,
            canvasWidth * 4,
            0);

        previousFrame = new GifFrameInfo(
            left,
            top,
            Math.Max(0, drawWidth),
            Math.Max(0, drawHeight),
            disposal);

        // GIF frame delays are measured in hundredths of a second.

        int delayMilliseconds = delay > 0
            ? (int)Math.Clamp((long)delay * 10, 20, 60000)
            : 100;

        animationTimer.Interval =
            TimeSpan.FromMilliseconds(delayMilliseconds);
    }

    private void ClearGifRegion(GifFrameInfo frame)
    {
        if (canvasPixels is null)
            return;

        int left = Math.Clamp(
            frame.Left,
            0,
            canvasWidth);

        int top = Math.Clamp(
            frame.Top,
            0,
            canvasHeight);

        int width = Math.Min(
            frame.Width,
            canvasWidth - left);

        int height = Math.Min(
            frame.Height,
            canvasHeight - top);

        if (width <= 0 || height <= 0)
            return;

        for (int y = 0; y < height; y++)
        {
            int offset =
                ((top + y) * canvasWidth + left) * 4;

            Array.Clear(
                canvasPixels,
                offset,
                width * 4);
        }
    }

    private static int ReadGifMetadata(
        BitmapMetadata? metadata,
        string query,
        int fallback)
    {
        if (metadata is null)
            return fallback;

        try
        {
            object? value = metadata.GetQuery(query);

            return value is null
                ? fallback
                : Convert.ToInt32(value);
        }
        catch (Exception error) when (
            error is NotSupportedException
                or ArgumentException
                or InvalidOperationException
                or InvalidCastException
                or FormatException
                or OverflowException
                or System.Runtime.InteropServices.COMException)
        {
            return fallback;
        }
    }

    private void StopCameraAnimation()
    {
        animationTimer.Stop();

        gifDecoder = null;

        animationBitmap = null;

        canvasPixels = null;

        previousCanvasPixels = null;

        previousFrame = null;

        activeCameraHabitat = null;

        cameraLoadError = null;

        currentFrameIndex = 0;

        if (CameraImage is not null)
            CameraImage.Source = null;
    }

    private static bool IsCameraError(Exception error)
    {
        return error is IOException
            or UnauthorizedAccessException
            or NotSupportedException
            or FileFormatException
            or ArgumentException
            or InvalidOperationException
            or OverflowException
            or System.Runtime.InteropServices.COMException;
    }

    // FALLBACK CAMERA

    private void UpdateFallbackCamera()
    {
        if (HabitatSelection.SelectedItem is not Habitat habitat)
        {
            CameraImage.Source = null;

            CameraStatus.Text = "No habitat selected.";

            CameraStatus.Visibility = Visibility.Visible;

            return;
        }

        string? path = camera.FindSnapshot(
            habitat.HabitatId);

        // Preserve support for existing external camera snapshots.

        if (path is not null)
        {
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

                CameraStatus.Visibility =
                    Visibility.Collapsed;

                return;
            }
            catch (Exception error) when (IsCameraError(error))
            {
                // Use the existing habitat photograph instead.
            }
        }

        BitmapImage? preview = LoadPreviewImage(
            GetPreviewPath(habitat.HabitatId));

        CameraImage.Source = preview;

        if (preview is not null)
        {
            CameraStatus.Text =
                "Static habitat preview";

            CameraStatus.Visibility =
                Visibility.Visible;

            return;
        }

        CameraStatus.Text = cameraLoadError
            ?? "Camera unavailable for the selected habitat.";

        CameraStatus.Visibility = Visibility.Visible;
    }

    // FEEDING ELIGIBILITY

    private void UpdateEligibility()
    {
        if (HabitatSelection.SelectedItem is not Habitat habitat)
        {
            SetFeedingState(
                "Unavailable",
                "Select a habitat to continue.",
                "muted",
                "canvas",
                false);

            return;
        }

        bool eligible;

        try
        {
            eligible = hub.CanFeed(
                habitat.HabitatId);
        }
        catch (SqliteException)
        {
            SetFeedingState(
                "Feeding unavailable",
                "Feeding history could not be accessed.",
                "critical",
                "criticalBg",
                false);

            return;
        }

        // The backend is the authoritative source of eligibility.

        if (eligible)
        {
            recentFeedings.Remove(
                habitat.HabitatId);

            SetFeedingState(
                "Available",
                "The habitat is ready for a simulated feeding.",
                "normal",
                "normalBg",
                true);

            return;
        }

        // Display a countdown for successful feedings made
        // during the current visitor session.

        if (recentFeedings.TryGetValue(
            habitat.HabitatId,
            out DateTimeOffset lastFeeding))
        {
            TimeSpan remaining = FeedingCooldown
                - (DateTimeOffset.UtcNow - lastFeeding);

            if (remaining > TimeSpan.Zero)
            {
                int seconds = (int)Math.Ceiling(
                    remaining.TotalSeconds);

                SetFeedingState(
                    "Feeding successful",
                    "One simulated portion dispensed.",
                    "normal",
                    "normalBg",
                    false);

                FeedButton.Content =
                    $"Cooldown: {seconds}s";

                CooldownProgress.Value = Math.Clamp(
                    FeedingCooldown.TotalSeconds
                    - remaining.TotalSeconds,
                    0,
                    FeedingCooldown.TotalSeconds);

                CooldownProgress.Visibility =
                    Visibility.Visible;

                return;
            }

            recentFeedings.Remove(
                habitat.HabitatId);
        }

        SetFeedingState(
            "Temporarily unavailable",
            "The dispenser is disabled or a feeding limit has been reached.",
            "warning",
            "warningBg",
            false);
    }

    private void SetFeedingState(
        string title,
        string message,
        string foreground,
        string background,
        bool available)
    {
        FeedingAvailabilityText.Text = title;

        FeedingStatus.Text = message;

        Brush foregroundBrush = GetThemeBrush(
            foreground);

        FeedingAvailabilityText.Foreground =
            foregroundBrush;

        FeedingStatusDot.Fill =
            foregroundBrush;

        FeedingAvailabilityCard.Background =
            GetThemeBrush(background);

        FeedButton.IsEnabled = available;

        FeedButton.Content = available
            ? "Simulate donation & feed"
            : "Feeding unavailable";

        CooldownProgress.Visibility =
            Visibility.Collapsed;
    }

    private Brush GetThemeBrush(string name)
    {
        return TryFindResource(
            $"AquaGuard.Brush.{name}") as Brush
            ?? Brushes.Gray;
    }

    // SIMULATED DONATION AND FEEDING

    private void Feed(
        object sender,
        RoutedEventArgs e)
    {
        if (HabitatSelection.SelectedItem is not Habitat habitat)
            return;

        try
        {
            bool success = hub.RequestVisitorFeeding(
                habitat.HabitatId,
                2m);

            if (success)
            {
                recentFeedings[habitat.HabitatId] =
                    DateTimeOffset.UtcNow;
            }

            UpdateEligibility();
        }
        catch (SqliteException)
        {
            SetFeedingState(
                "Feeding unsuccessful",
                "Could not record the feeding. No portion was dispensed.",
                "critical",
                "criticalBg",
                false);
        }
    }

    // RETURN TO MODE SELECTION

    private void BackToLogin(
        object sender,
        RoutedEventArgs e)
    {
        refresh.Stop();

        StopCameraAnimation();

        returnToLogin();

        Close();
    }

    // GIF FRAME PRESENTATION MODEL

    private sealed record GifFrameInfo(
        int Left,
        int Top,
        int Width,
        int Height,
        int Disposal);
}

// HABITAT CARD PRESENTATION MODEL

internal sealed record VisitorHabitatCard(
    Habitat Habitat,
    string Name,
    string Ecosystem,
    string Description,
    BitmapImage? PreviewImage);
