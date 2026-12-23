// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using Gepkalauz.Core.Data;
using Gepkalauz.Core.Localization;
using Gepkalauz.Core.Report;

namespace Gepkalauz.Tests;

/// <summary>A made-up computer: WMI answers and system calls as they look on a real one.</summary>
internal sealed class FakeComputer : IWmi, IMachine
{
    public Dictionary<string, List<Dictionary<string, object?>>> Wmi { get; } = new()
    {
        ["Win32_OperatingSystem"] =
        [
            new() { ["Caption"] = "Microsoft Windows 11 Pro ", ["BuildNumber"] = "26200", ["InstallDate"] = "20240401090208.000000+120", ["LastBootUpTime"] = "20261222103648.500000+060", ["MUILanguages"] = new object[] { "hu-HU", "en-US" } },
        ],
        ["Win32_ComputerSystem"] = [new() { ["Manufacturer"] = "Micro-Star International Co., Ltd.", ["Model"] = "MS-7B48", ["HypervisorPresent"] = false }],
        ["AntiVirusProduct"] = [new() { ["displayName"] = "Windows Defender", ["productState"] = 397568 }],
        ["Win32_QuickFixEngineering"] =
        [
            new() { ["HotFixID"] = "KB5054156", ["Description"] = "Update", ["InstalledOn"] = "10/29/2025" },
            new() { ["HotFixID"] = "KB5135566", ["Description"] = "Security Update", ["InstalledOn"] = "12/9/2026" },
        ],
        ["Win32_Service"] =
        [
            new() { ["DisplayName"] = "Fax", ["State"] = "Stopped", ["StartMode"] = "Manual" },
            new() { ["DisplayName"] = "Vágólap_5a3c1", ["State"] = "Running", ["StartMode"] = "Auto" },
        ],
        ["Win32_Processor"] =
        [
            new()
            {
                ["Name"] = "Intel(R) Core(TM) i7-8700K CPU @ 3.70GHz", ["Manufacturer"] = "GenuineIntel", ["Caption"] = "Intel64 Family 6 Model 158 Stepping 10", ["SocketDesignation"] = "U3E1",
                ["NumberOfCores"] = 6, ["NumberOfLogicalProcessors"] = 12, ["MaxClockSpeed"] = 3696, ["L2CacheSize"] = 1536, ["L3CacheSize"] = 12288, ["VirtualizationFirmwareEnabled"] = true,
            },
        ],
        ["Win32_CacheMemory"] = [new() { ["Level"] = (short)3, ["InstalledSize"] = 384 }, new() { ["Level"] = (short)4, ["InstalledSize"] = 1536 }],
        ["Win32_PhysicalMemory"] = [Module("ChannelA-DIMM1"), Module("ChannelB-DIMM1")],
        ["Win32_PhysicalMemoryArray"] = [new() { ["MemoryDevices"] = 4, ["MaxCapacityEx"] = "67108864" }],
        ["Win32_VideoController"] =
        [
            new() { ["Name"] = "AMD Radeon RX 6900 XT", ["AdapterRAM"] = -1048576, ["DriverVersion"] = "32.0.21030.2001", ["DriverDate"] = "20250925000000.000000-000", ["PNPDeviceID"] = @"PCI\VEN_1002\1" },
        ],
        ["WmiMonitorID"] = [new() { ["InstanceName"] = @"DISPLAY\GVE2281\7&1&0&UID268_0", ["UserFriendlyName"] = new object[] { 71, 86, 50, 52, 0, 0 }, ["YearOfManufacture"] = 2022 }],
        ["WmiMonitorBasicDisplayParams"] = [new() { ["InstanceName"] = @"DISPLAY\GVE2281\7&1&0&UID268_0", ["MaxHorizontalImageSize"] = (byte)53, ["MaxVerticalImageSize"] = (byte)29 }],
        ["Win32_BaseBoard"] = [new() { ["Manufacturer"] = "Micro-Star International Co., Ltd.", ["Product"] = "Z370-A PRO (MS-7B48)", ["Version"] = "1.0" }],
        ["Win32_BIOS"] = [new() { ["Manufacturer"] = "American Megatrends Inc.", ["SMBIOSBIOSVersion"] = "2.40", ["ReleaseDate"] = "20180308000000.000000+000" }],
        ["Win32_SystemEnclosure"] = [new() { ["ChassisTypes"] = new object[] { 3 } }],
        ["Win32_SystemSlot"] = [new() { ["SlotDesignation"] = "PCI_E1", ["CurrentUsage"] = 4 }, new() { ["SlotDesignation"] = "PCI_E2", ["CurrentUsage"] = 3 }],
        ["MSFT_PhysicalDisk"] =
        [
            Disk("1", "ADATA HM800", 0, 7, "6001175126016"),
            Disk("0", "KINGSTON SKC3000D2048G", 4, 17, "2048408248320"),
        ],
        ["MSFT_Partition"] =
        [
            new() { ["DiskNumber"] = 0, ["DriveLetter"] = (short)0, ["Size"] = "209715200", ["GptType"] = "{c12a7328-f81f-11d2-ba4b-00a0c93ec93b}" },
            new() { ["DiskNumber"] = 0, ["DriveLetter"] = (short)67, ["Size"] = "2047249219584", ["GptType"] = "{ebd0a0a2-b9e5-4433-87c0-68b6b72699c7}" },
            new() { ["DiskNumber"] = 1, ["DriveLetter"] = (short)68, ["Size"] = "6001157734400", ["GptType"] = "{ebd0a0a2-b9e5-4433-87c0-68b6b72699c7}" },
        ],
        ["MSFT_Disk"] = [new() { ["Number"] = 0, ["PartitionStyle"] = (short)2 }, new() { ["Number"] = 1, ["PartitionStyle"] = (short)2 }],
        ["Win32_CDROMDrive"] = [],
        ["MSFT_NetAdapter"] =
        [
            Net("Ethernet", "Realtek PCIe GbE Family Controller", false, 2, null, 14, "{AAAA}"),
            Net("Wi-Fi 2", "Realtek 8188GU Wireless LAN", false, 1, "57800000", 9, "{BBBB}"),
            Net("NordLynx", "NordLynx Tunnel", true, 1, "100000000000", 0, "{CCCC}"),
        ],
        ["Win32_Printer"] =
        [
            new() { ["Name"] = "Microsoft Print to PDF", ["DriverName"] = "Microsoft Print To PDF", ["Default"] = false },
            new() { ["Name"] = "Mária nyomtatója", ["DriverName"] = "Xerox Phaser 3020", ["Default"] = true },
        ],
        ["Win32_PnPEntity"] =
        [
            Device("HID billentyűzet eszköz", "Keyboard", @"HID\VID_1"),
            Device("HID billentyűzet eszköz", "Keyboard", @"HID\VID_2"),
            Device("HID-kompatibilis egér", "Mouse", @"HID\VID_3"),
            Device("Realtek(R) Audio", "MEDIA", @"HDAUDIO\1"),
            Device("AMD High Definition Audio Device", "MEDIA", @"HDAUDIO\2"),
            Device("Mária fejhallgatója Hands-Free", "MEDIA", @"BTHHFENUM\1"),
            Device("Hangszóró (Realtek(R) Audio)", "AudioEndpoint", @"SWD\MMDEVAPI\1"),
            Device("Fejhallgató (Mária fejhallgatója)", "AudioEndpoint", @"SWD\MMDEVAPI\2"),
            Device("Mária telefonja", "Bluetooth", @"BTHENUM\DEV_001122334455\1"),
            Device("Mária telefonja Avrcp Transport", "Bluetooth", @"BTHENUM\{0000110C}\1"),
            Device("Kikapcsolt eszköz", "Net", @"PCI\9", 22),
        ],
        ["BatteryStaticData"] = [],
        ["BatteryFullChargedCapacity"] = [],
        ["BatteryCycleCount"] = [],
    };

    public List<string> Asked { get; } = [];

    public HashSet<string> Refused { get; } = [];

    public BatteryData BatteryState { get; set; } = new(false, null, null, null, null, null);

    public FirewallState FirewallNow { get; set; } = new(true, true, true);

    public IReadOnlyList<VolumeItem> Drives { get; set; } =
    [
        new("C:", VolumeKind.Fixed, null, "NTFS", 2047249215488, 656354709504, true),
        new("D:", VolumeKind.Fixed, "Mária képei", "NTFS", 6001157730304, 1195695407104, false),
        new("Z:", VolumeKind.Network, null, null, null, null, false),
    ];

    public DiskWear? Wear { get; set; } = new(1, 3776, 30114874L * 512000, 900, 100, 0) { Celsius = 51 };

    public IReadOnlyList<GraphicsHeat> GraphicsHeat { get; set; } = [new("0:A077", "AMD Radeon RX 6900 XT", 34, 100)];

    public Dictionary<int, int> DiskHeat { get; } = [];

    /// <summary>How many times each disk was asked in the way used for disks without a health log.</summary>
    public Dictionary<int, int> DiskHeatAsked { get; } = [];

    private static Dictionary<string, object?> Module(string slot) => new()
    {
        ["DeviceLocator"] = slot, ["Capacity"] = "17179869184", ["SMBIOSMemoryType"] = 26, ["FormFactor"] = (short)8, ["ConfiguredClockSpeed"] = 2400, ["Speed"] = 3200,
        ["Manufacturer"] = "Kingston", ["PartNumber"] = "KF3200C16D4/16GX    ",
    };

    public static Dictionary<string, object?> Disk(string id, string name, short media, short bus, string size, short health = 0) => new()
    {
        ["DeviceId"] = id, ["FriendlyName"] = name, ["MediaType"] = media, ["BusType"] = bus, ["Size"] = size, ["HealthStatus"] = health, ["SpindleSpeed"] = 0, ["FirmwareVersion"] = "1.0",
    };

    private static Dictionary<string, object?> Net(string name, string device, bool isVirtual, int state, string? speed, int medium, string id) => new()
    {
        ["Name"] = name, ["InterfaceDescription"] = device, ["Virtual"] = isVirtual, ["HardwareInterface"] = !isVirtual, ["MediaConnectState"] = state, ["Speed"] = speed, ["NdisPhysicalMedium"] = medium,
        ["InterfaceGuid"] = id, ["Hidden"] = false,
    };

    public static Dictionary<string, object?> Device(string name, string cls, string id, int error = 0) => new()
    {
        ["Name"] = name, ["PNPClass"] = cls, ["PNPDeviceID"] = id, ["Manufacturer"] = "(Standard)", ["ConfigManagerErrorCode"] = error,
    };

    public IReadOnlyList<WmiRow> Query(string scope, string className, string[] properties, string? where = null)
    {
        PrivacyGuard.Check(properties);
        lock (Asked)
        {
            Asked.AddRange(properties.Select(p => className + "." + p));
        }
        if (Refused.Contains(className) || Refused.Contains("*"))
        {
            throw new UnauthorizedAccessException("refused");
        }
        return Wmi.TryGetValue(className, out var rows)
            ? rows.Select(r => new WmiRow(properties.ToDictionary(p => p, p => r.TryGetValue(p, out var v) ? v : null))).ToList()
            : throw new InvalidOperationException("the fake computer has no " + className);
    }

    public object? Registry(string key, string name) => name switch
    {
        "DisplayVersion" => "25H2",
        "UBR" => 9974,
        "EnableLUA" => 1,
        "UEFISecureBootEnabled" => 0,
        "Release" => 533509,
        "PowerShellVersion" => "5.1.26100.1",
        "Driver" when key.EndsWith(@"PCI\VEN_1002\1", StringComparison.Ordinal) => @"{4d36e968-e325-11ce-bfc1-08002be10318}\0000",
        "HardwareInformation.qwMemorySize" when key.EndsWith(@"\0000", StringComparison.Ordinal) => 17163091968L,
        _ => null,
    };

    public FirmwareMode Firmware() => FirmwareMode.Uefi;

    public string? TpmVersion { get; set; } = "2.0";

    public string? Tpm() => TpmVersion;

    public MemoryStatus? Memory() => new(34318155776, 9492111360, 43698278400, 10000000000);

    public string? PowerPlan() => "Kiegyensúlyozott";

    public FirewallState? Firewall() => FirewallNow;

    public Dictionary<int, int> Cores { get; set; } = new() { [0] = 6 };

    public IReadOnlyDictionary<int, int> CoresByClass() => Cores;

    public IReadOnlyList<string> InstructionSets() => ["SSE4.2", "AVX2"];

    public IReadOnlyList<(string Key, MonitorItem Monitor)> Monitors() =>
    [
        (@"DISPLAY\GVE2281\7&1&0&UID268", new MonitorItem { Width = 1920, Height = 1080, Hertz = 59.94, Connector = "HDMI", IsMain = true }),
    ];

    public IReadOnlyList<VolumeItem> Volumes() => Drives;

    public DiskWear? WearOfOthers { get; set; }

    public DiskWear? NvmeWear(int diskNumber) => diskNumber == 0 ? Wear : WearOfOthers;

    public int? DiskTemperature(int diskNumber)
    {
        DiskHeatAsked[diskNumber] = DiskHeatAsked.GetValueOrDefault(diskNumber) + 1;
        return DiskHeat.TryGetValue(diskNumber, out var celsius) ? celsius : null;
    }

    public IReadOnlyList<GraphicsHeat> GraphicsTemperatures() => Refused.Contains("graphics") ? throw new EntryPointNotFoundException("refused") : GraphicsHeat;

    public IReadOnlyDictionary<string, AdapterAddresses> Addresses() => new Dictionary<string, AdapterAddresses>
    {
        ["{BBBB}"] = new(["192.168.77.23", "2001:db8::77"], ["192.168.77.1"], ["192.168.77.1"]),
        ["{CCCC}"] = new(["10.5.0.2"], [], []),
    };

    public IReadOnlyList<TaskItem> Tasks() => [new("OneDrive Update-S-1-5-21-1111-2222-3333-1001", true), new("Régi feladat", false)];

    public IReadOnlyList<NameValue> Folders() => [new("Desktop", @"C:\Users\Maria\Desktop")];

    public IReadOnlyList<NameValue> Environment() => [new("USERPROFILE", @"C:\Users\Maria")];

    public BatteryData Battery() => BatteryState;

    public string ComputerName => "MARIA-GEPE";

    public string UserName => "Maria";

    public string TimeZone => "(UTC+01:00) Budapest";

    public string Architecture => "X64";

    /// <summary>Reads everything the way the program does.</summary>
    public SystemData ReadAll()
    {
        var reader = new SystemReader(this, this);
        var data = new SystemData();
        foreach (var loader in Loader.All)
        {
            loader.Read(reader)(data);
        }
        data.Heat = new HeatWatch(this).Read(data.Storage!.Disks, Now);
        return data;
    }

    public static readonly DateTime Now = new(2026, 12, 22, 20, 45, 0);

    public IReadOnlyList<InfoSection> Report(string language = "hu") => new ReportBuilder(Texts.For(language), ReadAll(), Now).Build();

    public InfoSection Section(SectionKind kind, string language = "hu") => Report(language).Single(s => s.Kind == kind);
}
