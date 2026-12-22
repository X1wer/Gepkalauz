// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
using Gepkalauz.Core.Data;

namespace Gepkalauz.Core.Native;

/// <summary>The monitors in use: name, picture size, refresh rate and connector, from the display configuration API.</summary>
internal static class Displays
{
    private const uint OnlyActivePaths = 2;
    private const uint SourceMode = 1;
    private const int GetTargetName = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint Low;
        public int High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathInfo
    {
        public Luid SourceAdapter;
        public uint SourceId;
        public uint SourceModeIndex;
        public uint SourceStatus;
        public Luid TargetAdapter;
        public uint TargetId;
        public uint TargetModeIndex;
        public uint OutputTechnology;
        public uint Rotation;
        public uint Scaling;
        public uint RefreshNumerator;
        public uint RefreshDenominator;
        public uint ScanLineOrdering;
        public int TargetAvailable;
        public uint TargetStatus;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct ModeInfo
    {
        [FieldOffset(0)] public uint InfoType;
        [FieldOffset(4)] public uint Id;
        [FieldOffset(8)] public Luid Adapter;
        [FieldOffset(16)] public uint Width;
        [FieldOffset(20)] public uint Height;
        [FieldOffset(24)] public uint PixelFormat;
        [FieldOffset(28)] public int X;
        [FieldOffset(32)] public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TargetName
    {
        public int Type;
        public int Size;
        public Luid Adapter;
        public uint Id;
        public uint Flags;
        public uint OutputTechnology;
        public ushort EdidMaker;
        public ushort EdidProduct;
        public uint ConnectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string FriendlyName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PathInfo[] paths, ref uint modeCount, [Out] ModeInfo[] modes, IntPtr topology);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DisplayConfigGetDeviceInfo(ref TargetName request);

    public static IReadOnlyList<(string Key, MonitorItem Monitor)> Read()
    {
        if (GetDisplayConfigBufferSizes(OnlyActivePaths, out var pathCount, out var modeCount) != 0)
        {
            return [];
        }
        var paths = new PathInfo[pathCount];
        var modes = new ModeInfo[modeCount];
        if (QueryDisplayConfig(OnlyActivePaths, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
        {
            return [];
        }
        var found = new List<(string, MonitorItem)>();
        foreach (var path in paths.Take((int)pathCount))
        {
            var name = new TargetName { Type = GetTargetName, Size = Marshal.SizeOf<TargetName>(), Adapter = path.TargetAdapter, Id = path.TargetId, FriendlyName = "", DevicePath = "" };
            var known = DisplayConfigGetDeviceInfo(ref name) == 0;
            ModeInfo? source = path.SourceModeIndex < modeCount && modes[path.SourceModeIndex].InfoType == SourceMode ? modes[path.SourceModeIndex] : null;
            found.Add((known ? KeyFromPath(name.DevicePath) : "", new MonitorItem
            {
                Name = known ? WmiRow.Clean(name.FriendlyName) : null,
                Width = (int)(source?.Width ?? 0),
                Height = (int)(source?.Height ?? 0),
                Hertz = path.RefreshDenominator == 0 ? 0 : (double)path.RefreshNumerator / path.RefreshDenominator,
                Connector = ConnectorName(path.OutputTechnology),
                IsMain = source is { X: 0, Y: 0 },
            }));
        }
        return found;
    }

    /// <summary><c>\\?\DISPLAY#SAM0659#7&amp;1&amp;0&amp;UID260#{…}</c> → <c>DISPLAY\SAM0659\7&amp;1&amp;0&amp;UID260</c>.</summary>
    internal static string KeyFromPath(string path)
    {
        var parts = path.Split('#');
        return parts.Length < 3 ? "" : $"DISPLAY\\{parts[1]}\\{parts[2]}".ToUpperInvariant();
    }

    internal static string? ConnectorName(uint technology) => technology switch
    {
        0 => "VGA",
        4 => "DVI",
        5 => "HDMI",
        10 => "DisplayPort",
        11 or 13 or 6 or 0x80000000 => "internal",
        15 => "Miracast",
        18 => "USB-C",
        _ => null,
    };
}
