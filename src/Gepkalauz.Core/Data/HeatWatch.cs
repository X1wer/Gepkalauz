// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
namespace Gepkalauz.Core.Data;

public enum HeatLevel { Good, Warm, Hot }

/// <summary>What the driver of a graphics card tells; <see cref="Limit"/> is the card's own highest temperature.</summary>
public sealed record GraphicsHeat(string Id, string? Name, int Celsius, int? Limit);

/// <summary>One temperature with its history since the program started, all in °C.</summary>
public sealed record Thermometer
{
    /// <summary>The number of the disk; null for a graphics card.</summary>
    public int? Disk { get; init; }
    public DiskKind DiskKind { get; init; }
    public string? Name { get; init; }
    public int Celsius { get; init; }
    public int Lowest { get; init; }
    public int Highest { get; init; }
    public int WarmFrom { get; init; }
    public int HotFrom { get; init; }

    /// <summary>The device itself says that it is too hot.</summary>
    public bool SaysHot { get; init; }

    public HeatLevel Level => SaysHot || Celsius >= HotFrom ? HeatLevel.Hot : Celsius >= WarmFrom ? HeatLevel.Warm : HeatLevel.Good;
}

/// <summary>
/// Reads the temperatures again and again, and remembers the lowest and highest of each. Not for several threads at once.
/// </summary>
public sealed class HeatWatch(IMachine machine)
{
    /// <summary>Hard disks are asked rarely, so that the questions do not keep a resting disk busy.</summary>
    internal static readonly TimeSpan SlowPause = TimeSpan.FromMinutes(1);

    private readonly Dictionary<string, (int Lowest, int Highest)> _range = [];
    private readonly Dictionary<int, (DateTime At, int? Celsius)> _slow = [];

    /// <summary>What went wrong at the last reading, for the log.</summary>
    public string? Problem { get; private set; }

    public IReadOnlyList<Thermometer> Read(IReadOnlyList<DiskItem> disks, DateTime now)
    {
        Problem = null;
        var list = new List<Thermometer>();
        foreach (var g in Try("graphics temperature", machine.GraphicsTemperatures, []))
        {
            // Without a limit of its own: where the common cards begin to slow down.
            var hot = Math.Max(90, g.Limit ?? 95);
            list.Add(Remember("graphics " + g.Id, new Thermometer { Name = g.Name, Celsius = g.Celsius, WarmFrom = Math.Max(85, hot - 10), HotFrom = hot }));
        }
        foreach (var d in disks)
        {
            if (d.Number is not { } number)
            {
                continue;
            }
            int? celsius = null;
            var saysHot = false;
            if (d.Bus == "NVMe" && Try("NVMe temperature", () => machine.NvmeWear(number), null) is { } log)
            {
                celsius = log.Celsius;
                saysHot = (log.CriticalWarning & DiskWear.TooHot) != 0;
            }
            celsius ??= Slow(number, now);
            if (celsius is null)
            {
                continue;
            }
            // Makers allow about 70 °C for solid-state disks and 60 °C for hard disks.
            var (warm, hot) = d.Kind == DiskKind.Ssd ? (70, 80) : (50, 60);
            list.Add(Remember($"disk {number} {d.Name}", new Thermometer { Disk = number, DiskKind = d.Kind, Name = d.Name, Celsius = celsius.Value, WarmFrom = warm, HotFrom = hot, SaysHot = saysHot }));
        }
        return list;
    }

    private int? Slow(int disk, DateTime now)
    {
        if (!_slow.TryGetValue(disk, out var last) || now - last.At >= SlowPause || now < last.At)
        {
            last = (now, Try("disk temperature", () => machine.DiskTemperature(disk), null));
            _slow[disk] = last;
        }
        return last.Celsius;
    }

    private Thermometer Remember(string key, Thermometer t)
    {
        var (lowest, highest) = _range.TryGetValue(key, out var r) ? (Math.Min(r.Lowest, t.Celsius), Math.Max(r.Highest, t.Celsius)) : (t.Celsius, t.Celsius);
        _range[key] = (lowest, highest);
        return t with { Lowest = lowest, Highest = highest };
    }

    private T Try<T>(string what, Func<T> read, T fallback)
    {
        try
        {
            return read();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Problem = $"{what}: {e.GetType().Name} {e.Message.Trim()}";
            return fallback;
        }
    }
}
