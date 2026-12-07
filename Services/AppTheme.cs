using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using MsiMagControl.Interop;
using Color = System.Windows.Media.Color;

namespace MsiMagControl.Services;

/// <summary>
/// Reads the current Windows app theme (light/dark) and accent colour and pushes them into the
/// application resource dictionary. The UI then follows the system palette instead of using a
/// fixed, app-specific one.
/// </summary>
public static class AppTheme
{
    private const string PersonalizeKey =
        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private const string DwmKey = @"Software\Microsoft\Windows\DWM";

    private static readonly Color FallbackAccent = Color.FromRgb(0x4C, 0xC2, 0xFF);

    public static bool IsDark { get; private set; } = true;

    public static Color Accent { get; private set; } = FallbackAccent;

    public static void Apply(ResourceDictionary resources)
    {
        IsDark = ReadIsDark();
        Accent = MakeReadable(ReadAccent(), IsDark);

        Color background = IsDark ? Rgb(0x20, 0x20, 0x20) : Rgb(0xF3, 0xF3, 0xF3);
        Color surface = IsDark ? Rgb(0x27, 0x27, 0x27) : Rgb(0xFF, 0xFF, 0xFF);
        Color surfaceAlt = IsDark ? Rgb(0x2D, 0x2D, 0x2D) : Rgb(0xF9, 0xF9, 0xF9);
        Color border = IsDark ? Rgb(0x3D, 0x3D, 0x3D) : Rgb(0xE1, 0xE1, 0xE1);
        Color text = IsDark ? Rgb(0xFF, 0xFF, 0xFF) : Rgb(0x1B, 0x1B, 0x1B);
        Color textSecondary = IsDark ? Rgb(0xC8, 0xC8, 0xC8) : Rgb(0x5C, 0x5C, 0x5C);
        Color textDisabled = IsDark ? Rgb(0x86, 0x86, 0x86) : Rgb(0x75, 0x75, 0x75);
        Color control = IsDark ? Rgb(0x33, 0x33, 0x33) : Rgb(0xFF, 0xFF, 0xFF);
        Color controlHover = IsDark ? Rgb(0x3E, 0x3E, 0x3E) : Rgb(0xEE, 0xEE, 0xEE);
        Color track = IsDark ? Rgb(0x4D, 0x4D, 0x4D) : Rgb(0x9D, 0x9D, 0x9D);

        Set(resources, "ThemeBackground", background);
        Set(resources, "ThemeSurface", surface);
        Set(resources, "ThemeSurfaceAlt", surfaceAlt);
        Set(resources, "ThemeBorder", border);
        Set(resources, "ThemeText", text);
        Set(resources, "ThemeTextSecondary", textSecondary);
        Set(resources, "ThemeTextDisabled", textDisabled);
        Set(resources, "ThemeControl", control);
        Set(resources, "ThemeControlHover", controlHover);
        Set(resources, "ThemeTrack", track);
        Set(resources, "ThemeAccent", Accent);
        Set(resources, "ThemeAccentHover", Blend(Accent, IsDark ? Colors.White : Colors.Black, 0.14));
        Set(resources, "ThemeAccentText", ContrastText(Accent));
        Set(resources, "ThemeHover", WithAlpha(text, IsDark ? (byte)0x14 : (byte)0x0F));
        Set(resources, "ThemePressed", WithAlpha(text, IsDark ? (byte)0x24 : (byte)0x1C));
        Set(resources, "ThemeSelected", WithAlpha(Accent, IsDark ? (byte)0x4A : (byte)0x2E));
        Set(resources, "ThemeSuccess", IsDark ? Rgb(0x6C, 0xCB, 0x5F) : Rgb(0x0F, 0x7B, 0x0F));
        Set(resources, "ThemeWarning", IsDark ? Rgb(0xF5, 0xC2, 0x00) : Rgb(0x9D, 0x5D, 0x00));
        Set(resources, "ThemeDanger", IsDark ? Rgb(0xFF, 0x99, 0xA4) : Rgb(0xC4, 0x2B, 0x1C));
    }

    /// <summary>
    /// Makes the native Windows title bar match the app theme. Without this, WPF windows keep a
    /// white caption bar even when the app uses the dark palette.
    /// </summary>
    public static void TintTitleBar(Window window)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        int dark = IsDark ? 1 : 0;
        int result = NativeMethods.DwmSetWindowAttribute(
            handle, NativeMethods.DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));

        if (result != 0)
        {
            NativeMethods.DwmSetWindowAttribute(
                handle, NativeMethods.DwmwaUseImmersiveDarkModeBefore20H1, ref dark, sizeof(int));
        }

        if (IsDark)
        {
            int caption = ToBgr(Rgb(0x20, 0x20, 0x20));
            NativeMethods.DwmSetWindowAttribute(
                handle, NativeMethods.DwmwaCaptionColor, ref caption, sizeof(int));

            int text = ToBgr(Rgb(0xFF, 0xFF, 0xFF));
            NativeMethods.DwmSetWindowAttribute(
                handle, NativeMethods.DwmwaTextColor, ref text, sizeof(int));

            int border = ToBgr(Rgb(0x3D, 0x3D, 0x3D));
            NativeMethods.DwmSetWindowAttribute(
                handle, NativeMethods.DwmwaBorderColor, ref border, sizeof(int));
        }
    }

    private static int ToBgr(Color color) => color.R | (color.G << 8) | (color.B << 16);

    private static bool ReadIsDark()
    {
        if (Environment.GetEnvironmentVariable("MSI_MAG_THEME") is { Length: > 0 } forced)
        {
            if (forced.Equals("light", StringComparison.OrdinalIgnoreCase)) return false;
            if (forced.Equals("dark", StringComparison.OrdinalIgnoreCase)) return true;
        }

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("AppsUseLightTheme") is not int value || value == 0;
    }

    private static Color ReadAccent()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(DwmKey);
        if (key?.GetValue("ColorizationColor") is int value)
        {
            return Color.FromRgb(
                (byte)(value >> 16),
                (byte)(value >> 8),
                (byte)value);
        }

        return FallbackAccent;
    }

    /// <summary>Lightens very dark accents and darkens very light ones so text stays readable.</summary>
    private static Color MakeReadable(Color color, bool dark)
    {
        double luminance = Luminance(color);

        if (dark && luminance < 0.35) return Blend(color, Colors.White, 0.45);
        if (!dark && luminance > 0.72) return Blend(color, Colors.Black, 0.35);
        return color;
    }

    private static Color ContrastText(Color background) =>
        Luminance(background) > 0.6 ? Colors.Black : Colors.White;

    private static double Luminance(Color color) =>
        (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;

    private static Color Blend(Color from, Color to, double amount)
    {
        static byte Mix(byte a, byte b, double t) =>
            (byte)Math.Round(a + (b - a) * t);

        return Color.FromArgb(
            Mix(from.A, to.A, amount),
            Mix(from.R, to.R, amount),
            Mix(from.G, to.G, amount),
            Mix(from.B, to.B, amount));
    }

    private static Color WithAlpha(Color color, byte alpha) =>
        Color.FromArgb(alpha, color.R, color.G, color.B);

    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    private static void Set(ResourceDictionary resources, string key, Color color) =>
        resources[key] = new SolidColorBrush(color);
}
