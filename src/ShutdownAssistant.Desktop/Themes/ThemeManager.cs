using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;

namespace ShutdownAssistant.Desktop.Themes;

public static class ThemeManager
{
    public static ThemeSettings Current { get; private set; } = new();

    public static event Action? ThemeChanged;

    public static void Initialize()
    {
        Current = ThemeStore.Load();
        Apply(Current);
    }

    public static void Apply(ThemeSettings settings)
    {
        Current = settings;
        ThemeStore.Save(settings);
        var app = System.Windows.Application.Current;
        if (app is null) return;

        switch (settings.Kind)
        {
            case ThemeKind.Sky:
                ApplySky(app.Resources);
                break;
            case ThemeKind.Custom:
                ApplyCustom(app.Resources, settings);
                break;
            default:
                ApplyMint(app.Resources);
                break;
        }

        ThemeChanged?.Invoke();
    }

    public static void SetKind(ThemeKind kind)
    {
        Current.Kind = kind;
        Apply(Current);
    }

    public static void SetCustomImage(string path, int? overlayPercent = null)
    {
        Current.Kind = ThemeKind.Custom;
        Current.CustomImagePath = path;
        if (overlayPercent is { } p)
            Current.CustomOverlayPercent = Math.Clamp(p, 30, 90);
        Apply(Current);
    }

    public static void SetCustomOverlay(int percent)
    {
        Current.CustomOverlayPercent = Math.Clamp(percent, 30, 90);
        if (Current.Kind == ThemeKind.Custom)
            Apply(Current);
        else
            ThemeStore.Save(Current);
    }

    private static void ApplyMint(ResourceDictionary r)
    {
        SetBrush(r, "AppBg", Gradient("#E8F6EE", "#F6FBF8"));
        SetBrush(r, "AppScrim", Colors.Transparent);
        SetBrush(r, "SurfaceBrush", MediaColor.FromArgb(242, 255, 255, 255));
        SetBrush(r, "SurfaceSoftBrush", MediaColor.FromArgb(210, 255, 255, 255));
        SetBrush(r, "AccentBrush", MediaColor.FromRgb(0x3F, 0xAE, 0x78));
        SetBrush(r, "AccentDarkBrush", MediaColor.FromRgb(0x2F, 0x8F, 0x61));
        SetBrush(r, "AccentSoftBrush", MediaColor.FromRgb(0xE4, 0xF5, 0xEC));
        SetBrush(r, "DangerBrush", MediaColor.FromRgb(0xC9, 0x78, 0x78));
        SetBrush(r, "DangerSoftBrush", MediaColor.FromRgb(0xF7, 0xEA, 0xEA));
        SetBrush(r, "TextPrimaryBrush", MediaColor.FromRgb(0x24, 0x35, 0x2C));
        SetBrush(r, "TextSecondaryBrush", MediaColor.FromRgb(0x66, 0x7A, 0x6E));
        SetBrush(r, "BorderBrushKey", MediaColor.FromArgb(40, 0, 0, 0));
        SetBrush(r, "NavIdleBrush", Colors.Transparent);
        SetBrush(r, "NavHoverBrush", MediaColor.FromArgb(18, 0, 0, 0));
        SetBrush(r, "NavActiveBrush", MediaColor.FromRgb(0xE4, 0xF5, 0xEC));
        SetBrush(r, "StatusBarBrush", MediaColor.FromArgb(200, 0xE8, 0xF6, 0xEE));
    }

    private static void ApplySky(ResourceDictionary r)
    {
        SetBrush(r, "AppBg", Gradient("#E8F1FB", "#F5F8FC"));
        SetBrush(r, "AppScrim", Colors.Transparent);
        SetBrush(r, "SurfaceBrush", MediaColor.FromArgb(242, 255, 255, 255));
        SetBrush(r, "SurfaceSoftBrush", MediaColor.FromArgb(210, 255, 255, 255));
        SetBrush(r, "AccentBrush", MediaColor.FromRgb(0x4A, 0x8F, 0xE0));
        SetBrush(r, "AccentDarkBrush", MediaColor.FromRgb(0x35, 0x74, 0xC4));
        SetBrush(r, "AccentSoftBrush", MediaColor.FromRgb(0xE5, 0xEF, 0xFB));
        SetBrush(r, "DangerBrush", MediaColor.FromRgb(0xC9, 0x78, 0x78));
        SetBrush(r, "DangerSoftBrush", MediaColor.FromRgb(0xF7, 0xEA, 0xEA));
        SetBrush(r, "TextPrimaryBrush", MediaColor.FromRgb(0x22, 0x35, 0x4F));
        SetBrush(r, "TextSecondaryBrush", MediaColor.FromRgb(0x5F, 0x70, 0x86));
        SetBrush(r, "BorderBrushKey", MediaColor.FromArgb(40, 0, 0, 0));
        SetBrush(r, "NavIdleBrush", Colors.Transparent);
        SetBrush(r, "NavHoverBrush", MediaColor.FromArgb(18, 0, 0, 0));
        SetBrush(r, "NavActiveBrush", MediaColor.FromRgb(0xE5, 0xEF, 0xFB));
        SetBrush(r, "StatusBarBrush", MediaColor.FromArgb(200, 0xE8, 0xF1, 0xFB));
    }

    private static void ApplyCustom(ResourceDictionary r, ThemeSettings settings)
    {
        MediaBrush bg = Gradient("#F5F7FA", "#EEF2F6");
        if (!string.IsNullOrWhiteSpace(settings.CustomImagePath) && File.Exists(settings.CustomImagePath))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(Path.GetFullPath(settings.CustomImagePath));
                bmp.EndInit();
                bmp.Freeze();
                bg = new ImageBrush(bmp)
                {
                    Stretch = Stretch.UniformToFill,
                    AlignmentX = AlignmentX.Center,
                    AlignmentY = AlignmentY.Center
                };
            }
            catch
            {
                // keep gradient fallback
            }
        }

        var veil = (byte)Math.Clamp((int)(settings.CustomOverlayPercent / 100.0 * 255), 80, 230);
        r["AppBg"] = bg;
        SetBrush(r, "AppScrim", MediaColor.FromArgb(veil, 255, 255, 255));
        SetBrush(r, "SurfaceBrush", MediaColor.FromArgb(240, 255, 255, 255));
        SetBrush(r, "SurfaceSoftBrush", MediaColor.FromArgb(210, 255, 255, 255));
        SetBrush(r, "AccentBrush", MediaColor.FromRgb(0x2A, 0x9B, 0x8F));
        SetBrush(r, "AccentDarkBrush", MediaColor.FromRgb(0x1F, 0x7A, 0x70));
        SetBrush(r, "AccentSoftBrush", MediaColor.FromRgb(0xDD, 0xF2, 0xEE));
        SetBrush(r, "DangerBrush", MediaColor.FromRgb(0xC9, 0x78, 0x78));
        SetBrush(r, "DangerSoftBrush", MediaColor.FromRgb(0xF7, 0xEA, 0xEA));
        SetBrush(r, "TextPrimaryBrush", MediaColor.FromRgb(0x1F, 0x2A, 0x2E));
        SetBrush(r, "TextSecondaryBrush", MediaColor.FromRgb(0x5A, 0x6A, 0x70));
        SetBrush(r, "BorderBrushKey", MediaColor.FromArgb(45, 0, 0, 0));
        SetBrush(r, "NavIdleBrush", Colors.Transparent);
        SetBrush(r, "NavHoverBrush", MediaColor.FromArgb(18, 0, 0, 0));
        SetBrush(r, "NavActiveBrush", MediaColor.FromRgb(0xDD, 0xF2, 0xEE));
        SetBrush(r, "StatusBarBrush", MediaColor.FromArgb(210, 255, 255, 255));
    }

    private static LinearGradientBrush Gradient(string top, string bottom)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 1)
        };
        brush.GradientStops.Add(new GradientStop((MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(top)!, 0));
        brush.GradientStops.Add(new GradientStop((MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(bottom)!, 1));
        brush.Freeze();
        return brush;
    }

    private static void SetBrush(ResourceDictionary r, string key, MediaColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        r[key] = brush;
    }

    private static void SetBrush(ResourceDictionary r, string key, MediaBrush brush)
    {
        if (brush.CanFreeze) brush.Freeze();
        r[key] = brush;
    }
}
