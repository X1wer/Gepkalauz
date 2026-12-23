// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Gepkalauz.Core.Data;

namespace Gepkalauz.App;

/// <summary>True when the value's text equals the parameter (radio buttons ↔ enum or text values).</summary>
public sealed class EqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.Equals(System.Convert.ToString(value, CultureInfo.InvariantCulture), parameter?.ToString(), StringComparison.Ordinal);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true || parameter?.ToString() is not { } p)
        {
            return Binding.DoNothing;
        }
        return targetType.IsEnum ? Enum.Parse(targetType, p) : p;
    }
}

/// <summary>Visible when the value is not null, not empty, not zero and not false (with "Invert": the opposite).</summary>
public sealed class VisibleWhenConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var on = value switch
        {
            null => false,
            bool b => b,
            string s => s.Length > 0,
            int i => i > 0,
            System.Collections.ICollection c => c.Count > 0,
            _ => true,
        };
        return on ^ Invert ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Visible when every value is there (see <see cref="VisibleWhenConverter"/>).</summary>
public sealed class AllTrueConverter : IMultiValueConverter
{
    private static readonly VisibleWhenConverter One = new();

    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.All(v => One.Convert(v, targetType, null, culture) is Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>The symbol of a section, drawn as lines in a 40 × 40 box.</summary>
public sealed class SectionGlyphConverter : IValueConverter
{
    private static readonly Dictionary<SectionKind, Geometry> Glyphs = new()
    {
        // A window with four panes.
        [SectionKind.Windows] = Parse("M5,5 H18.5 V18.5 H5 Z M21.5,5 H35 V18.5 H21.5 Z M5,21.5 H18.5 V35 H5 Z M21.5,21.5 H35 V35 H21.5 Z"),
        // A thermometer with its scale.
        [SectionKind.Health] = Parse("M12,8 A5,5 0 0 1 22,8 V22 A8,8 0 1 1 12,22 Z M17,13 V28 M28,8 H34 M28,14 H32 M28,20 H34"),
        // A chip with its legs.
        [SectionKind.Processor] = Parse("M9,9 H31 V31 H9 Z M15,15 H25 V25 H15 Z M14,3 V9 M20,3 V9 M26,3 V9 M14,31 V37 M20,31 V37 M26,31 V37 M3,14 H9 M3,20 H9 M3,26 H9 M31,14 H37 M31,20 H37 M31,26 H37"),
        // A memory module.
        [SectionKind.Memory] = Parse("M3,11 H37 V27 H3 Z M8,15 H13 V22 H8 Z M17.5,15 H22.5 V22 H17.5 Z M27,15 H32 V22 H27 Z M7,27 V32 M12,27 V32 M17,27 V32 M23,27 V32 M28,27 V32 M33,27 V32"),
        // A monitor on its stand.
        [SectionKind.Graphics] = Parse("M4,6 H36 V28 H4 Z M20,28 V35 M12,35 H28"),
        // A disk drive.
        [SectionKind.Storage] = Parse("M7,3 H33 V37 H7 Z M20,8 A9,9 0 1 1 19.99,8 Z M20,15 A2,2 0 1 1 19.99,15 Z M12,31 H20 M27,31 H28"),
        // A computer case.
        [SectionKind.Board] = Parse("M10,3 H30 V37 H10 Z M14,9 H26 M14,14 H26 M20,27 A3,3 0 1 1 19.99,27 Z"),
        // A battery.
        [SectionKind.Battery] = Parse("M3,12 H33 V28 H3 Z M33,17 H37 V23 H33 M8,16 V24 M13,16 V24 M18,16 V24"),
        // A loudspeaker.
        [SectionKind.Sound] = Parse("M4,15 H11 L21,6 V34 L11,25 H4 Z M26,14 Q30,20 26,26 M30,9 Q37,20 30,31"),
        // Three connected points.
        [SectionKind.Network] = Parse("M15,4 H25 V13 H15 Z M4,27 H14 V36 H4 Z M26,27 H36 V36 H26 Z M20,13 V20 M9,27 V20 H31 V27"),
        // A printer.
        [SectionKind.Devices] = Parse("M11,14 V4 H29 V14 M4,14 H36 V29 H29 M11,29 H4 V14 M11,23 H29 V36 H11 Z M29,18.5 H31"),
    };

    private static Geometry Parse(string data)
    {
        var g = Geometry.Parse(data);
        g.Freeze();
        return g;
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is SectionKind k && Glyphs.TryGetValue(k, out var g) ? g : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
