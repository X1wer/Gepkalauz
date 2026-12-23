// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using Gepkalauz.Core.Data;
using Microsoft.Win32;

namespace Gepkalauz.Core.Native;

/// <summary>This computer. Everything here only reads.</summary>
public sealed class Machine : IMachine
{
    public object? Registry(string key, string name)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var k = root.OpenSubKey(key, writable: false);
        return k?.GetValue(name);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFirmwareType(out int type);

    public FirmwareMode Firmware() => GetFirmwareType(out var type) ? type switch { 1 => FirmwareMode.Bios, 2 => FirmwareMode.Uefi, _ => FirmwareMode.Unknown } : FirmwareMode.Unknown;

    [StructLayout(LayoutKind.Sequential)]
    private struct TpmInfo
    {
        public uint StructVersion;
        public uint TpmVersion;
        public uint InterfaceType;
        public uint Revision;
    }

    [DllImport("tbs.dll")]
    private static extern uint Tbsi_GetDeviceInfo(uint size, out TpmInfo info);

    public string? Tpm()
    {
        const uint notFound = 0x8028400F;
        return Tbsi_GetDeviceInfo((uint)Marshal.SizeOf<TpmInfo>(), out var info) switch
        {
            0 => info.TpmVersion switch { 1 => "1.2", 2 => "2.0", _ => null },
            notFound => "",
            _ => null,
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint Load;
        public ulong TotalPhysical;
        public ulong FreePhysical;
        public ulong TotalPageFile;
        public ulong FreePageFile;
        public ulong TotalVirtual;
        public ulong FreeVirtual;
        public ulong FreeExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    public MemoryStatus? Memory()
    {
        var s = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        return GlobalMemoryStatusEx(ref s) ? new MemoryStatus((long)s.TotalPhysical, (long)s.FreePhysical, (long)s.TotalPageFile, (long)s.FreePageFile) : null;
    }

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);

    [DllImport("powrprof.dll", CharSet = CharSet.Unicode)]
    private static extern uint PowerReadFriendlyName(IntPtr root, IntPtr scheme, IntPtr subgroup, IntPtr setting, [Out] char[]? buffer, ref uint bytes);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    public string? PowerPlan()
    {
        if (PowerGetActiveScheme(IntPtr.Zero, out var scheme) != 0)
        {
            return null;
        }
        try
        {
            uint bytes = 1024;
            var buffer = new char[512];
            return PowerReadFriendlyName(IntPtr.Zero, scheme, IntPtr.Zero, IntPtr.Zero, buffer, ref bytes) == 0
                ? WmiRow.Clean(new string(buffer.TakeWhile(c => c != '\0').ToArray()))
                : null;
        }
        finally
        {
            LocalFree(scheme);
        }
    }

    public FirewallState? Firewall()
    {
        var type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
        if (type is null || Activator.CreateInstance(type) is not { } policy)
        {
            return null;
        }
        try
        {
            dynamic p = policy;
            return new FirewallState((bool)p.FirewallEnabled[1], (bool)p.FirewallEnabled[2], (bool)p.FirewallEnabled[4]);
        }
        finally
        {
            Marshal.FinalReleaseComObject(policy);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLogicalProcessorInformationEx(int relationship, [Out] byte[]? buffer, ref int length);

    public IReadOnlyDictionary<int, int> CoresByClass()
    {
        const int processorCore = 0;
        var length = 0;
        GetLogicalProcessorInformationEx(processorCore, null, ref length);
        if (length <= 0)
        {
            return new Dictionary<int, int>();
        }
        var buffer = new byte[length];
        return GetLogicalProcessorInformationEx(processorCore, buffer, ref length) ? ParseCores(buffer.AsSpan(0, length)) : new Dictionary<int, int>();
    }

    internal static IReadOnlyDictionary<int, int> ParseCores(ReadOnlySpan<byte> buffer)
    {
        var counts = new Dictionary<int, int>();
        while (buffer.Length >= 10)
        {
            var size = BitConverter.ToInt32(buffer[4..]);
            if (size < 10 || size > buffer.Length)
            {
                break;
            }
            int efficiency = buffer[9];
            counts[efficiency] = counts.GetValueOrDefault(efficiency) + 1;
            buffer = buffer[size..];
        }
        return counts;
    }

    public IReadOnlyList<string> InstructionSets()
    {
        var sets = new List<string>();
        void Add(bool supported, string name)
        {
            if (supported)
            {
                sets.Add(name);
            }
        }
        Add(Sse2.IsSupported, "SSE2");
        Add(Sse3.IsSupported, "SSE3");
        Add(Ssse3.IsSupported, "SSSE3");
        Add(Sse41.IsSupported, "SSE4.1");
        Add(Sse42.IsSupported, "SSE4.2");
        Add(Aes.IsSupported, "AES");
        Add(Avx.IsSupported, "AVX");
        Add(Avx2.IsSupported, "AVX2");
        Add(Fma.IsSupported, "FMA3");
        Add(Avx512F.IsSupported, "AVX-512");
        return sets;
    }

    public IReadOnlyList<(string Key, MonitorItem Monitor)> Monitors() => Displays.Read();

    public IReadOnlyList<VolumeItem> Volumes()
    {
        var system = Path.GetPathRoot(System.Environment.SystemDirectory);
        var list = new List<VolumeItem>();
        foreach (var d in DriveInfo.GetDrives())
        {
            VolumeKind? kind = d.DriveType switch
            {
                DriveType.Fixed => VolumeKind.Fixed,
                DriveType.Removable => VolumeKind.Removable,
                DriveType.CDRom => VolumeKind.Optical,
                DriveType.Network => VolumeKind.Network,
                _ => null,
            };
            if (kind is null)
            {
                continue;
            }
            var letter = d.Name.TrimEnd('\\');
            var isSystem = string.Equals(d.Name, system, StringComparison.OrdinalIgnoreCase);
            // A network drive is only named: asking an unreachable one could take a minute, and would use the network.
            if (kind is VolumeKind.Network)
            {
                list.Add(new VolumeItem(letter, kind.Value, null, null, null, null, isSystem));
                continue;
            }
            try
            {
                list.Add(d.IsReady
                    ? new VolumeItem(letter, kind.Value, WmiRow.Clean(d.VolumeLabel), d.DriveFormat, d.TotalSize, d.TotalFreeSpace, isSystem)
                    : new VolumeItem(letter, kind.Value, null, null, null, null, isSystem));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                list.Add(new VolumeItem(letter, kind.Value, null, null, null, null, isSystem));
            }
        }
        return list;
    }

    public DiskWear? NvmeWear(int diskNumber) => NvmeHealth.Read(diskNumber);

    public int? DiskTemperature(int diskNumber) => DiskThermometer.Read(diskNumber);

    public IReadOnlyList<GraphicsHeat> GraphicsTemperatures() => GraphicsThermometer.Read();

    public IReadOnlyDictionary<string, AdapterAddresses> Addresses()
    {
        var found = new Dictionary<string, AdapterAddresses>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            var p = n.GetIPProperties();
            // IPv4 first: that is the one people are asked for.
            var addresses = p.UnicastAddresses.Select(a => a.Address)
                .Where(a => a.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6 && !a.IsIPv6LinkLocal)
                .OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).Select(a => a.ToString()).ToList();
            var gateways = p.GatewayAddresses.Select(g => g.Address).Where(a => !a.Equals(System.Net.IPAddress.Any) && !a.IsIPv6LinkLocal).Select(a => a.ToString()).ToList();
            var dns = p.DnsAddresses.Where(a => !a.IsIPv6SiteLocal).Select(a => a.ToString()).ToList();
            found[n.Id] = new AdapterAddresses(addresses, gateways, dns);
        }
        return found;
    }

    public IReadOnlyList<TaskItem> Tasks()
    {
        var type = Type.GetTypeFromProgID("Schedule.Service");
        if (type is null || Activator.CreateInstance(type) is not { } service)
        {
            return [];
        }
        try
        {
            dynamic s = service;
            s.Connect();
            var list = new List<TaskItem>();
            void Walk(dynamic folder)
            {
                foreach (var task in folder.GetTasks(0))
                {
                    list.Add(new TaskItem((string)task.Name, (bool)task.Enabled));
                }
                foreach (var child in folder.GetFolders(0))
                {
                    Walk(child);
                }
            }
            Walk(s.GetFolder("\\"));
            return list;
        }
        finally
        {
            Marshal.FinalReleaseComObject(service);
        }
    }

    public IReadOnlyList<NameValue> Folders()
    {
        (string, System.Environment.SpecialFolder)[] wanted =
        [
            ("Desktop", System.Environment.SpecialFolder.DesktopDirectory),
            ("Documents", System.Environment.SpecialFolder.MyDocuments),
            ("Pictures", System.Environment.SpecialFolder.MyPictures),
            ("Music", System.Environment.SpecialFolder.MyMusic),
            ("Videos", System.Environment.SpecialFolder.MyVideos),
            ("Programs", System.Environment.SpecialFolder.ProgramFiles),
            ("Windows", System.Environment.SpecialFolder.Windows),
            ("AppData", System.Environment.SpecialFolder.ApplicationData),
        ];
        return wanted.Select(w => new NameValue(w.Item1, System.Environment.GetFolderPath(w.Item2))).Where(f => f.Value.Length > 0).ToList();
    }

    public IReadOnlyList<NameValue> Environment()
    {
        var list = new List<NameValue>();
        foreach (System.Collections.DictionaryEntry e in System.Environment.GetEnvironmentVariables())
        {
            list.Add(new NameValue(e.Key.ToString() ?? "", e.Value?.ToString() ?? ""));
        }
        return list.OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte AcLine;
        public byte BatteryFlag;
        public byte Percent;
        public byte Saver;
        public int SecondsLeft;
        public int SecondsFull;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out PowerStatus status);

    public BatteryData Battery()
    {
        if (!GetSystemPowerStatus(out var s))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        // 128 = no system battery, 255 = unknown.
        var present = s.BatteryFlag is not 128 and not 255;
        return new BatteryData(present, s.Percent <= 100 ? s.Percent : null, s.AcLine switch { 0 => false, 1 => true, _ => null }, null, null,
            s.SecondsLeft > 0 ? s.SecondsLeft / 60 : null);
    }

    public string ComputerName => System.Environment.MachineName;

    public string UserName => System.Environment.UserName;

    public string TimeZone => TimeZoneInfo.Local.DisplayName;

    public string Architecture => RuntimeInformation.OSArchitecture.ToString();
}
