// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;

namespace Gepkalauz.Core.Report;

/// <summary>Sizes and speeds the way people meet them in Windows and in shops.</summary>
public static class Units
{
    private const double Kilo = 1024;

    /// <summary>
    /// Free and used space, counted like File Explorer does (1 GB = 1024 MB) and with three digits like there, so the
    /// numbers agree with what the user sees in Windows.
    /// </summary>
    public static string Space(long bytes, CultureInfo culture)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        double v = Math.Max(0, bytes);
        var i = 0;
        while (v >= 1000 && i < units.Length - 1)
        {
            v /= Kilo;
            i++;
        }
        // Explorer cuts the rest off, it does not round.
        var decimals = i == 0 || v >= 100 ? 0 : v >= 10 ? 1 : 2;
        var step = Math.Pow(10, decimals);
        v = Math.Floor(v * step + 1e-9) / step;
        return v.ToString(decimals switch { 0 => "0", 1 => "0.0", _ => "0.00" }, culture) + " " + units[i];
    }

    /// <summary>A disk's size as printed on its box (1 TB = 1000 GB): "2 TB", "500 GB".</summary>
    public static string DiskSize(long bytes, CultureInfo culture)
    {
        var gb = bytes / 1e9;
        return gb >= 950 ? Near(gb / 1000, culture) + " TB" : gb >= 1 ? Math.Round(gb).ToString("0", culture) + " GB" : Math.Round(gb * 1000).ToString("0", culture) + " MB";
    }

    /// <summary>Memory: "32 GB", "512 MB".</summary>
    public static string Memory(long bytes, CultureInfo culture)
    {
        var gb = bytes / (Kilo * Kilo * Kilo);
        return gb >= 0.95 ? Near(gb, culture) + " GB" : Math.Round(gb * Kilo).ToString("0", culture) + " MB";
    }

    /// <summary>Memory in use: one decimal ("23.1 GB").</summary>
    public static string MemoryExact(long bytes, CultureInfo culture) => (bytes / (Kilo * Kilo * Kilo)).ToString("0.0", culture) + " GB";

    /// <summary>A number within 3% of a whole one is that whole one (2.048 → 2).</summary>
    private static string Near(double v, CultureInfo culture)
    {
        var whole = Math.Round(v);
        return whole > 0 && Math.Abs(v - whole) / whole <= 0.03 ? whole.ToString("0", culture) : v.ToString("0.##", culture);
    }

    /// <summary>Processor cache.</summary>
    public static string Cache(long kb, CultureInfo culture) => kb >= 1024 ? (kb / Kilo).ToString("0.##", culture) + " MB" : kb.ToString("0", culture) + " KB";

    public static string Speed(long bitsPerSecond, CultureInfo culture) =>
        bitsPerSecond >= 1_000_000_000 ? (bitsPerSecond / 1e9).ToString("0.#", culture) + " Gb/s" : (bitsPerSecond / 1e6).ToString("0.#", culture) + " Mb/s";

    public static string Ghz(int mhz, CultureInfo culture) => (mhz / 1000.0).ToString("0.0#", culture) + " GHz";

    public static string Hertz(double hz) => Math.Round(hz).ToString("0", CultureInfo.InvariantCulture) + " Hz";
}
