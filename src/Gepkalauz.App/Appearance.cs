// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Microsoft.Win32;
using Gepkalauz.Core.Settings;

namespace Gepkalauz.App;

/// <summary>
/// Applies the visual settings: text size (the whole content is zoomed, so buttons grow with their text), text
/// thickness, symbol size, and light or dark colours (dark green title bar, warm white background, white cards with strong
/// borders), chosen for strong contrast.
/// </summary>
public static class Appearance
{
    private static readonly Dictionary<string, (Color Light, Color Dark)> Palette = new()
    {
        ["GkWindowBrush"] = (Color.FromRgb(0xF3, 0xF0, 0xEA), Color.FromRgb(0x1C, 0x1C, 0x1E)),
        ["GkHeaderBrush"] = (Color.FromRgb(0x17, 0x52, 0x37), Color.FromRgb(0x12, 0x3A, 0x28)),
        ["GkOnHeaderBrush"] = (Colors.White, Color.FromRgb(0xF5, 0xF5, 0xF7)),
        ["GkCardBrush"] = (Colors.White, Color.FromRgb(0x2B, 0x2B, 0x2E)),
        ["GkBorderBrush"] = (Color.FromRgb(0x5E, 0x66, 0x6B), Color.FromRgb(0x8A, 0x8A, 0x90)),
        ["GkSoftBorderBrush"] = (Color.FromRgb(0xC9, 0xC4, 0xBA), Color.FromRgb(0x4A, 0x4A, 0x50)),
        ["GkTextBrush"] = (Color.FromRgb(0x11, 0x11, 0x14), Color.FromRgb(0xF5, 0xF5, 0xF7)),
        ["GkSubtleTextBrush"] = (Color.FromRgb(0x3C, 0x44, 0x4A), Color.FromRgb(0xC6, 0xCA, 0xD0)),
        ["GkAccentBrush"] = (Color.FromRgb(0x17, 0x52, 0x37), Color.FromRgb(0x7B, 0xD3, 0xA2)),
        ["GkAccentHoverBrush"] = (Color.FromRgb(0x0F, 0x3D, 0x28), Color.FromRgb(0x9A, 0xE2, 0xBA)),
        ["GkOnAccentBrush"] = (Colors.White, Color.FromRgb(0x08, 0x1A, 0x10)),
        ["GkSelectedBrush"] = (Color.FromRgb(0xDD, 0xEE, 0xE4), Color.FromRgb(0x1D, 0x41, 0x2F)),
        ["GkGoodBrush"] = (Color.FromRgb(0x17, 0x62, 0x3A), Color.FromRgb(0x7B, 0xD3, 0xA2)),
        ["GkCautionBrush"] = (Color.FromRgb(0x7A, 0x4B, 0x00), Color.FromRgb(0xFF, 0xC8, 0x57)),
        ["GkCriticalBrush"] = (Color.FromRgb(0xB0, 0x1C, 0x1C), Color.FromRgb(0xFF, 0x8A, 0x80)),
        ["GkCriticalBackBrush"] = (Color.FromRgb(0xFD, 0xE7, 0xE7), Color.FromRgb(0x44, 0x1E, 0x1E)),
        ["GkCautionBackBrush"] = (Color.FromRgb(0xFF, 0xF4, 0xD6), Color.FromRgb(0x42, 0x36, 0x16)),
        ["GkDisabledBrush"] = (Color.FromRgb(0xB8, 0xBE, 0xC8), Color.FromRgb(0x55, 0x55, 0x5B)),
        ["GkOverlayBrush"] = (Color.FromArgb(0x99, 0, 0, 0), Color.FromArgb(0xB3, 0, 0, 0)),
    };

    public static bool IsDark { get; private set; }

    public static void ApplyTheme(ThemeChoice choice)
    {
        IsDark = choice switch
        {
            ThemeChoice.Dark => true,
            ThemeChoice.Light => false,
            _ => SystemUsesDarkTheme(),
        };
        var app = Application.Current;
        app.ThemeMode = IsDark ? ThemeMode.Dark : ThemeMode.Light;
        foreach (var (key, (light, dark)) in Palette)
        {
            var brush = new SolidColorBrush(IsDark ? dark : light);
            brush.Freeze();
            app.Resources[key] = brush;
        }
    }

    public static void ApplyText(FrameworkElement root, Window window, AppSettings settings)
    {
        var scale = settings.ClampedTextScale;
        root.LayoutTransform = new ScaleTransform(scale, scale);
        var weight = settings.TextWeight switch
        {
            TextWeight.Bold => FontWeights.Bold,
            TextWeight.SemiBold => FontWeights.SemiBold,
            _ => FontWeights.Normal,
        };
        TextElement.SetFontWeight(window, weight);
        var resources = Application.Current.Resources;
        resources["GkHeadingWeight"] = settings.TextWeight == TextWeight.Normal ? FontWeights.SemiBold : FontWeights.Bold;
        resources["GkBodyWeight"] = weight;
        ApplyIconSize(settings.IconSize);
    }

    /// <summary>The symbols beside the sections.</summary>
    public static void ApplyIconSize(IconSize size) => Application.Current.Resources["GkSymbolSize"] = size switch
    {
        IconSize.Small => 50.0,
        IconSize.Large => 92.0,
        IconSize.ExtraLarge => 120.0,
        _ => 68.0,
    };

    private static bool SystemUsesDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch (System.Security.SecurityException)
        {
            return false;
        }
    }
}
