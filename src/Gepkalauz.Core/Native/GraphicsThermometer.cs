// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
using Gepkalauz.Core.Data;

namespace Gepkalauz.Core.Native;

/// <summary>
/// The temperature of the graphics cards, from the same place as in the Task Manager: Windows' graphics kernel answers
/// it for every maker's driver (WDDM 2.4 or later) and without administrator rights.
/// </summary>
internal static class GraphicsThermometer
{
    private const int RegistryInfo = 8; // KMTQAITYPE_ADAPTERREGISTRYINFO: four texts of 260 characters, the first is the name
    private const int PerformanceData = 62; // KMTQAITYPE_ADAPTERPERFDATA
    private const int PerformanceLimits = 63; // KMTQAITYPE_ADAPTERPERFDATA_CAPS
    private const int NameLength = 260;

    [StructLayout(LayoutKind.Sequential)]
    private struct Adapter
    {
        public uint Handle;
        public uint LuidLow;
        public int LuidHigh;
        public uint Sources;
        public int PrecisePresentRegions;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterList
    {
        public uint Count;
        public IntPtr Adapters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Question
    {
        public uint Handle;
        public int Type;
        public IntPtr Answer;
        public uint Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Performance
    {
        public uint PhysicalAdapter;
        public ulong MemoryFrequency;
        public ulong MaxMemoryFrequency;
        public ulong MaxMemoryFrequencyOverclocked;
        public ulong MemoryBandwidth;
        public ulong PciBandwidth;
        public uint FanRpm;
        public uint Power;
        public uint Temperature; // tenths of a degree
        public byte PowerStateOverride;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Limits
    {
        public uint PhysicalAdapter;
        public ulong MaxMemoryBandwidth;
        public ulong MaxPciBandwidth;
        public uint MaxFanRpm;
        public uint TemperatureMax;
        public uint TemperatureWarning;
    }

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTEnumAdapters2(ref AdapterList list);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTQueryAdapterInfo(ref Question question);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTCloseAdapter(ref uint handle);

    public static IReadOnlyList<GraphicsHeat> Read()
    {
        var list = new AdapterList();
        if (D3DKMTEnumAdapters2(ref list) != 0 || list.Count is 0 or > 256)
        {
            return [];
        }
        var size = Marshal.SizeOf<Adapter>();
        // A card may appear between the two calls.
        list.Count += 4;
        var memory = Marshal.AllocHGlobal((int)list.Count * size);
        try
        {
            list.Adapters = memory;
            if (D3DKMTEnumAdapters2(ref list) != 0)
            {
                return [];
            }
            var found = new List<GraphicsHeat>();
            for (var i = 0; i < list.Count; i++)
            {
                var adapter = Marshal.PtrToStructure<Adapter>(memory + i * size);
                try
                {
                    if (Ask<Performance>(adapter.Handle, PerformanceData) is { } now && Celsius(now.Temperature) is { } celsius)
                    {
                        found.Add(new GraphicsHeat($"{adapter.LuidHigh:X}:{adapter.LuidLow:X}", Name(adapter.Handle), celsius, Limit(Ask<Limits>(adapter.Handle, PerformanceLimits)?.TemperatureMax ?? 0)));
                    }
                }
                finally
                {
                    D3DKMTCloseAdapter(ref adapter.Handle);
                }
            }
            return found;
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    private static T? Ask<T>(uint adapter, int type) where T : struct
    {
        var size = Marshal.SizeOf<T>();
        var memory = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.Copy(new byte[size], 0, memory, size);
            var question = new Question { Handle = adapter, Type = type, Answer = memory, Size = (uint)size };
            return D3DKMTQueryAdapterInfo(ref question) == 0 ? Marshal.PtrToStructure<T>(memory) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    private static string? Name(uint adapter)
    {
        const int size = 4 * NameLength * sizeof(char);
        var memory = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.Copy(new byte[size], 0, memory, size);
            var question = new Question { Handle = adapter, Type = RegistryInfo, Answer = memory, Size = size };
            return D3DKMTQueryAdapterInfo(ref question) == 0 ? WmiRow.Clean(Marshal.PtrToStringUni(memory, NameLength).Split('\0')[0]) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    /// <summary>Tenths of a degree → degrees. Zero means that the driver does not tell it (or the card is asleep).</summary>
    internal static int? Celsius(uint tenths) => tenths is >= 10 and <= 1500 ? (int)Math.Round(tenths / 10.0) : null;

    /// <summary>The card's own limit. By the documentation it is in tenths of a degree, but some drivers give whole degrees.</summary>
    internal static int? Limit(uint value) => value switch
    {
        >= 60 and <= 130 => (int)value,
        >= 600 and <= 1300 => (int)(value / 10),
        _ => null,
    };
}
