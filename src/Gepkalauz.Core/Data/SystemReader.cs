// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;

namespace Gepkalauz.Core.Data;

/// <summary>
/// Reads the parts of <see cref="SystemData"/>. The parts can be read at the same time. A question that fails only
/// leaves its own lines empty; what went wrong is collected in <see cref="Problems"/>.
/// </summary>
public sealed class SystemReader
{
    private const string Cim = @"root\cimv2";
    private const string StorageScope = @"root\Microsoft\Windows\Storage";
    private const string WindowsKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    private readonly IWmi _wmi;
    private readonly IMachine _machine;
    private readonly Lazy<IReadOnlyList<WmiRow>> _devices;
    private readonly Lazy<WmiRow?> _computer;
    private readonly List<string> _problems = [];

    public SystemReader(IWmi wmi, IMachine machine)
    {
        _wmi = wmi;
        _machine = machine;
        // Shared by several parts; read once.
        _devices = new(() => Query(Cim, "Win32_PnPEntity", ["Name", "PNPClass", "PNPDeviceID", "Manufacturer", "ConfigManagerErrorCode"], "Present=TRUE"));
        _computer = new(() => First(Cim, "Win32_ComputerSystem", ["Manufacturer", "Model", "HypervisorPresent"]));
    }

    public IReadOnlyList<string> Problems
    {
        get
        {
            lock (_problems)
            {
                return [.. _problems];
            }
        }
    }

    private T Try<T>(string what, Func<T> read, T fallback)
    {
        try
        {
            return read();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            lock (_problems)
            {
                _problems.Add($"{what}: {e.GetType().Name} {e.Message.Trim()}");
            }
            return fallback;
        }
    }

    private IReadOnlyList<WmiRow> Query(string scope, string cls, string[] properties, string? where = null) =>
        Try(cls, () => _wmi.Query(scope, cls, properties, where), []);

    private WmiRow? First(string scope, string cls, string[] properties, string? where = null) => Query(scope, cls, properties, where).FirstOrDefault();

    private object? Reg(string key, string name) => Try("registry " + name, () => _machine.Registry(key, name), null);

    private bool? RegFlag(string key, string name) => Reg(key, name) is int i ? i != 0 : null;

    private static int? Int(long? n) => n is > 0 and <= int.MaxValue ? (int)n : null;

    public WindowsData ReadWindows()
    {
        var os = First(Cim, "Win32_OperatingSystem", ["Caption", "BuildNumber", "InstallDate", "LastBootUpTime", "MUILanguages"]);
        var build = os?.Text("BuildNumber") ?? Reg(WindowsKey, "CurrentBuild") as string;
        var revision = Reg(WindowsKey, "UBR") is int r ? "." + r.ToString(CultureInfo.InvariantCulture) : "";
        var name = os?.Text("Caption");
        const string prefix = "Microsoft ";
        return new WindowsData
        {
            Name = name is not null && name.StartsWith(prefix, StringComparison.Ordinal) ? name[prefix.Length..] : name,
            Release = WmiRow.Clean(Reg(WindowsKey, "DisplayVersion") as string),
            Build = build is null ? null : build + revision,
            Architecture = Try("architecture", () => _machine.Architecture, null!),
            Installed = os?.Date("InstallDate"),
            LastStart = os?.Date("LastBootUpTime"),
            Languages = os?["MUILanguages"] is Array a ? a.OfType<string>().ToList() : [],
            TimeZone = Try("time zone", () => _machine.TimeZone, null!),
            ComputerName = Try("computer name", () => _machine.ComputerName, null!),
            UserName = Try("user name", () => _machine.UserName, null!),
            UacOn = RegFlag(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA"),
            PowerPlan = Try("power plan", _machine.PowerPlan, null),
            DotNetFramework = Names.DotNetFramework(Reg(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release") is int n ? n : null),
            PowerShell = WmiRow.Clean(Reg(@"SOFTWARE\Microsoft\PowerShell\3\PowerShellEngine", "PowerShellVersion") as string),
            Antivirus = Query(@"root\SecurityCenter2", "AntiVirusProduct", ["displayName", "productState"])
                .Where(v => v.Text("displayName") is not null)
                .Select(v => ParseAntivirus(v.Text("displayName")!, v.Number("productState") ?? 0)).DistinctBy(v => v.Name).ToList(),
            Firewall = Try("firewall", _machine.Firewall, null),
            Folders = Try("folders", _machine.Folders, []),
            Environment = Try("environment", _machine.Environment, []),
        };
    }

    /// <summary>The state number of the Windows Security Center: 0x1000 = switched on, 0x10 = out of date.</summary>
    internal static AntivirusItem ParseAntivirus(string name, long state) =>
        new(name == "Windows Defender" ? "Microsoft Defender" : name, (state & 0xF000) == 0x1000, (state & 0xF0) == 0);

    public IReadOnlyList<UpdateItem> ReadUpdates() =>
        Query(Cim, "Win32_QuickFixEngineering", ["HotFixID", "Description", "InstalledOn"])
            .Where(u => u.Text("HotFixID") is not null)
            .Select(u => new UpdateItem(u.Text("HotFixID")!, u.Text("Description"), ParseInstalledOn(u.Text("InstalledOn"))))
            .OrderByDescending(u => u.Installed).ToList();

    /// <summary>Windows writes this date as month/day/year whatever the language is.</summary>
    internal static DateTime? ParseInstalledOn(string? s) =>
        DateTime.TryParseExact(s, "M/d/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    public IReadOnlyList<ServiceItem> ReadServices() =>
        Query(Cim, "Win32_Service", ["DisplayName", "State", "StartMode"])
            .Where(s => s.Text("DisplayName") is not null)
            .Select(s => new ServiceItem(Names.WithoutSession(s.Text("DisplayName")!), s.Text("State") == "Running", s.Text("StartMode")))
            .OrderByDescending(s => s.Running).ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    public IReadOnlyList<TaskItem> ReadTasks() =>
        Try("tasks", _machine.Tasks, []).Select(t => t with { Name = Names.WithoutAccountId(t.Name) })
            .OrderByDescending(t => t.Enabled).ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    public ProcessorData ReadProcessor()
    {
        var rows = Query(Cim, "Win32_Processor",
            ["Name", "Manufacturer", "Caption", "SocketDesignation", "NumberOfCores", "NumberOfLogicalProcessors", "MaxClockSpeed", "L2CacheSize", "L3CacheSize", "VirtualizationFirmwareEnabled"]);
        var level1 = Query(Cim, "Win32_CacheMemory", ["Level", "InstalledSize"]).Where(c => c.Number("Level") == 3).Sum(c => c.Number("InstalledSize") ?? 0);
        var classes = Try("cores", _machine.CoresByClass, new Dictionary<int, int>());
        var hypervisor = _computer.Value?.Flag("HypervisorPresent") == true;
        var items = rows.Select(p => new ProcessorItem
        {
            Name = p.Text("Name"),
            Maker = Names.Maker(p.Text("Manufacturer")),
            Cores = Int(p.Number("NumberOfCores")) ?? 0,
            Threads = Int(p.Number("NumberOfLogicalProcessors")) ?? 0,
            PerformanceCores = classes.Count == 2 && rows.Count == 1 ? classes[classes.Keys.Max()] : null,
            EfficiencyCores = classes.Count == 2 && rows.Count == 1 ? classes[classes.Keys.Min()] : null,
            MaxMhz = Int(p.Number("MaxClockSpeed")),
            Socket = Names.Socket(p.Text("SocketDesignation")),
            Family = p.Text("Caption"),
            Level1Kb = rows.Count > 0 && level1 > 0 ? level1 / rows.Count : null,
            Level2Kb = p.Number("L2CacheSize") is > 0 and var l2 ? l2 : null,
            Level3Kb = p.Number("L3CacheSize") is > 0 and var l3 ? l3 : null,
            // With a hypervisor running (Hyper-V, core isolation) Windows says "no" here, though it is in use.
            Virtualization = hypervisor ? true : p.Flag("VirtualizationFirmwareEnabled"),
        }).ToList();
        return new ProcessorData(items, Try("instruction sets", _machine.InstructionSets, []));
    }

    public MemoryData ReadMemory()
    {
        var modules = Query(Cim, "Win32_PhysicalMemory",
            ["DeviceLocator", "Capacity", "SMBIOSMemoryType", "FormFactor", "ConfiguredClockSpeed", "Speed", "Manufacturer", "PartNumber"]);
        var arrays = Query(Cim, "Win32_PhysicalMemoryArray", ["MemoryDevices", "MaxCapacityEx"], "Use=3");
        return new MemoryData
        {
            Modules = modules.Where(m => m.Number("Capacity") > 0).Select(m => new MemoryModule
            {
                Slot = Names.Real(m.Text("DeviceLocator")),
                Bytes = m.Number("Capacity") ?? 0,
                TypeCode = Int(m.Number("SMBIOSMemoryType")) ?? 0,
                FormFactor = Int(m.Number("FormFactor")) ?? 0,
                ConfiguredSpeed = Int(m.Number("ConfiguredClockSpeed")),
                Speed = Int(m.Number("Speed")),
                Maker = Names.Maker(m.Text("Manufacturer")),
                PartNumber = Names.Real(m.Text("PartNumber")),
            }).ToList(),
            Slots = Int(arrays.Sum(a => a.Number("MemoryDevices") ?? 0)),
            MaxBytes = arrays.Sum(a => a.Number("MaxCapacityEx") ?? 0) is > 0 and var kb ? kb * 1024 : null,
            Status = Try("memory", _machine.Memory, null),
        };
    }

    public GraphicsData ReadGraphics()
    {
        var cards = Query(Cim, "Win32_VideoController", ["Name", "AdapterRAM", "DriverVersion", "DriverDate", "PNPDeviceID"])
            .Where(c => c.Text("Name") is not null)
            .Select(c => new GraphicsCard
            {
                Name = c.Text("Name"),
                MemoryBytes = VideoMemory(c),
                DriverVersion = c.Text("DriverVersion"),
                DriverDate = c.Date("DriverDate"),
            }).ToList();
        var monitors = Try("monitors", _machine.Monitors, []);
        var details = monitors.Count == 0
            ? []
            : Query(@"root\wmi", "WmiMonitorID", ["InstanceName", "UserFriendlyName", "YearOfManufacture"])
                .GroupBy(m => MonitorKey(m.Text("InstanceName"))).ToDictionary(g => g.Key, g => g.First());
        var sizes = monitors.Count == 0
            ? []
            : Query(@"root\wmi", "WmiMonitorBasicDisplayParams", ["InstanceName", "MaxHorizontalImageSize", "MaxVerticalImageSize"])
                .GroupBy(m => MonitorKey(m.Text("InstanceName"))).ToDictionary(g => g.Key, g => g.First());
        return new GraphicsData(cards, monitors.Select(m =>
        {
            details.TryGetValue(m.Key, out var d);
            sizes.TryGetValue(m.Key, out var s);
            return m.Monitor with
            {
                Name = m.Monitor.Name ?? d?.CodedText("UserFriendlyName"),
                Year = d?.Number("YearOfManufacture") is >= 1990 and <= 2100 and var y ? (int)y : null,
                Inches = Inches(s?.Number("MaxHorizontalImageSize"), s?.Number("MaxVerticalImageSize")),
            };
        }).OrderByDescending(m => m.IsMain).ToList());
    }

    /// <summary>"DISPLAY\SAM0659\7&amp;1&amp;0&amp;UID260_0" → the form used by <see cref="IMachine.Monitors"/>.</summary>
    internal static string MonitorKey(string? instance)
    {
        var s = (instance ?? "").ToUpperInvariant();
        var end = s.LastIndexOf('_');
        return end > 0 ? s[..end] : s;
    }

    /// <summary>The diagonal. Televisions and projectors report only their shape (16 × 9), so tiny sizes are ignored.</summary>
    internal static double? Inches(long? widthCm, long? heightCm) =>
        widthCm is >= 20 && heightCm is >= 11 ? Math.Sqrt((double)(widthCm * widthCm + heightCm * heightCm)) / 2.54 : null;

    private const string CardClass = "{4d36e968-e325-11ce-bfc1-08002be10318}";

    /// <summary>
    /// The card's own memory. WMI's number has only 32 bits and stops at 4 GB, so the driver's own 64-bit number is
    /// used when there is one.
    /// </summary>
    private long? VideoMemory(WmiRow card)
    {
        if (card.Text("PNPDeviceID") is { } id
            && Reg(@"SYSTEM\CurrentControlSet\Enum\" + id, "Driver") is string driver && driver.StartsWith(CardClass, StringComparison.OrdinalIgnoreCase))
        {
            var bytes = Reg(@"SYSTEM\CurrentControlSet\Control\Class\" + driver, "HardwareInformation.qwMemorySize") switch
            {
                long l => l,
                byte[] { Length: 8 } b => BitConverter.ToInt64(b),
                _ => 0,
            };
            if (bytes > 0)
            {
                return bytes;
            }
        }
        // Close to 4 GB means "4 GB or more": better no number than a wrong one.
        return card.Number("AdapterRAM") is > 0 and < 0xFFF00000 and var small ? small : null;
    }

    public BoardData ReadBoard()
    {
        var system = _computer.Value;
        var board = First(Cim, "Win32_BaseBoard", ["Manufacturer", "Product", "Version"]);
        var bios = First(Cim, "Win32_BIOS", ["Manufacturer", "SMBIOSBIOSVersion", "ReleaseDate"]);
        var chassis = Query(Cim, "Win32_SystemEnclosure", ["ChassisTypes"]).SelectMany(c => c.Numbers("ChassisTypes"));
        var model = Names.Real(system?.Text("Model"));
        var isVirtual = model is not null && (model.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || model.StartsWith("VMware", StringComparison.OrdinalIgnoreCase));
        return new BoardData
        {
            SystemMaker = Names.Maker(system?.Text("Manufacturer")),
            SystemModel = model,
            Shape = Names.Shape(chassis, isVirtual),
            BoardMaker = Names.Maker(board?.Text("Manufacturer")),
            BoardProduct = Names.Real(board?.Text("Product")),
            BoardVersion = Names.Real(board?.Text("Version")),
            BiosMaker = Names.Maker(bios?.Text("Manufacturer")),
            BiosVersion = Names.Real(bios?.Text("SMBIOSBIOSVersion")),
            BiosDate = bios?.Date("ReleaseDate"),
            Firmware = Try("firmware", _machine.Firmware, FirmwareMode.Unknown),
            SecureBoot = RegFlag(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled"),
            Tpm = Try("TPM", _machine.Tpm, null),
            Slots = Query(Cim, "Win32_SystemSlot", ["SlotDesignation", "CurrentUsage"]).Where(s => Names.Real(s.Text("SlotDesignation")) is not null)
                .Select(s => new SlotItem(s.Text("SlotDesignation")!, s.Number("CurrentUsage") switch { 3 => false, 4 => true, _ => null })).ToList(),
        };
    }

    public StorageData ReadStorage()
    {
        var disks = Query(StorageScope, "MSFT_PhysicalDisk", ["DeviceId", "FriendlyName", "MediaType", "BusType", "Size", "HealthStatus", "SpindleSpeed", "FirmwareVersion"]);
        var partitions = Query(StorageScope, "MSFT_Partition", ["DiskNumber", "DriveLetter", "Size", "GptType"]);
        var styles = Query(StorageScope, "MSFT_Disk", ["Number", "PartitionStyle"]);
        var items = disks.Select(d =>
        {
            var number = d.Number("DeviceId") is >= 0 and < 1000 and var n ? (int?)n : null;
            var bus = d.Number("BusType");
            var rpm = d.Number("SpindleSpeed");
            return new DiskItem
            {
                Number = number,
                Name = d.Text("FriendlyName"),
                Kind = d.Number("MediaType") switch { 3 => DiskKind.Hdd, 4 => DiskKind.Ssd, _ => bus == 17 ? DiskKind.Ssd : DiskKind.Unknown },
                Bus = bus switch { 3 => "ATA", 7 => "USB", 8 => "RAID", 10 => "SAS", 11 => "SATA", 12 => "SD", 13 => "MMC", 17 => "NVMe", 19 => "UFS", _ => null },
                IsExternal = bus is 4 or 7 or 12,
                Bytes = d.Number("Size") ?? 0,
                Health = d.Number("HealthStatus") switch { 0 => DiskHealth.Good, 1 => DiskHealth.Warning, 2 => DiskHealth.Bad, _ => DiskHealth.Unknown },
                Rpm = rpm is > 1000 and < 100_000 ? (int)rpm : null,
                Firmware = Names.Real(d.Text("FirmwareVersion")),
                PartitionStyle = styles.FirstOrDefault(s => s.Number("Number") == number)?.Number("PartitionStyle") switch { 1 => "MBR", 2 => "GPT", _ => null },
                Wear = number is { } disk && bus == 17 ? Try("NVMe", () => _machine.NvmeWear(disk), null) : null,
                Partitions = partitions.Where(p => p.Number("DiskNumber") == number)
                    .Select(p => new PartitionItem(p.Number("DriveLetter") is >= 'A' and <= 'Z' and var c ? (char)c + ":" : null, p.Number("Size") ?? 0, p.Text("GptType")?.ToLowerInvariant())).ToList(),
            };
        }).ToList();
        if (items.Count == 0)
        {
            // Older or damaged Windows without the storage classes: the names and sizes at least.
            items = Query(Cim, "Win32_DiskDrive", ["Index", "Model", "Size", "InterfaceType"]).Select(d => new DiskItem
            {
                Number = (int?)d.Number("Index"),
                Name = d.Text("Model"),
                Bus = d.Text("InterfaceType") == "USB" ? "USB" : null,
                IsExternal = d.Text("InterfaceType") == "USB",
                Bytes = d.Number("Size") ?? 0,
            }).ToList();
        }
        return new StorageData(
            items.OrderBy(d => d.Number ?? int.MaxValue).ToList(),
            Try("volumes", _machine.Volumes, []),
            Query(Cim, "Win32_CDROMDrive", ["Name"]).Select(c => c.Text("Name")).OfType<string>().ToList());
    }

    private static bool IsBluetooth(WmiRow device) => device.Text("PNPDeviceID")?.StartsWith("BTH", StringComparison.OrdinalIgnoreCase) == true;

    private static string? Class(WmiRow device) => device.Text("PNPClass");

    public SoundData ReadSound()
    {
        var devices = _devices.Value.Where(d => Class(d) == "MEDIA" && d.Text("Name") is not null)
            .Select(d => new NamedDevice(d.Text("Name")!, IsBluetooth(d), Names.Maker(d.Text("Manufacturer")))).DistinctBy(d => d.Name)
            .OrderBy(d => d.IsPrivate).ToList();
        // "Speakers (Realtek Audio)": anyone can rename these in Windows, so a person's name may be in any of them.
        var endpoints = _devices.Value.Where(d => Class(d) == "AudioEndpoint" && d.Text("Name") is not null)
            .Select(d => d.Text("Name")!).Distinct()
            .Select(n => new NamedDevice(n, IsPrivate: true)).ToList();
        return new SoundData(devices, endpoints);
    }

    public NetworkData ReadNetwork()
    {
        var adapters = Query(@"root\StandardCimv2", "MSFT_NetAdapter",
            ["Name", "InterfaceDescription", "Virtual", "HardwareInterface", "MediaConnectState", "Speed", "NdisPhysicalMedium", "InterfaceGuid", "Hidden"]);
        var addresses = Try("addresses", _machine.Addresses, new Dictionary<string, AdapterAddresses>());
        return new NetworkData(adapters.Where(a => a.Flag("Hidden") != true).Select(a =>
        {
            var connected = a.Number("MediaConnectState") == 1;
            AdapterAddresses? ip = null;
            if (connected && a.Text("InterfaceGuid") is { } id)
            {
                addresses.TryGetValue(id, out ip);
            }
            return new NetworkAdapter
            {
                Name = a.Text("Name"),
                Device = a.Text("InterfaceDescription"),
                Kind = a.Number("NdisPhysicalMedium") switch { 1 or 9 => NetworkKind.WiFi, 8 => NetworkKind.Mobile, 10 => NetworkKind.Bluetooth, 14 => NetworkKind.Cable, _ => NetworkKind.Other },
                IsVirtual = a.Flag("Virtual") == true || a.Flag("HardwareInterface") == false,
                Connected = connected,
                BitsPerSecond = connected && a.Number("Speed") is > 0 and < 10_000_000_000_000 and var speed ? speed : null,
                Addresses = ip?.Addresses ?? [],
                Gateways = ip?.Gateways ?? [],
                DnsServers = ip?.DnsServers ?? [],
            };
        }).OrderBy(a => a.IsVirtual).ThenByDescending(a => a.Connected).ToList());
    }

    /// <summary>Not faults: switched off by the user (22), not connected now (45), waiting for a restart (14).</summary>
    private static bool IsProblem(int code) => code is not (0 or 14 or 22 or 45);

    public DevicesData ReadDevices()
    {
        var devices = _devices.Value.Where(d => d.Text("Name") is not null).ToList();
        IReadOnlyList<NamedDevice> Of(Func<WmiRow, bool> match, Func<WmiRow, bool> isPrivate) =>
            devices.Where(match).Select(d => new NamedDevice(d.Text("Name")!, isPrivate(d))).DistinctBy(d => d.Name).ToList();
        var groups = new Dictionary<DeviceGroup, IReadOnlyList<NamedDevice>>
        {
            [DeviceGroup.Keyboard] = Of(d => Class(d) == "Keyboard", IsBluetooth),
            [DeviceGroup.Mouse] = Of(d => Class(d) == "Mouse", IsBluetooth),
            [DeviceGroup.Camera] = Of(d => Class(d) is "Camera" or "Image", _ => false),
            [DeviceGroup.Bluetooth] = Of(d => Class(d) == "Bluetooth" && d.Text("PNPDeviceID")!.StartsWith(@"BTHENUM\DEV_", StringComparison.OrdinalIgnoreCase)
                || d.Text("PNPDeviceID")?.StartsWith(@"BTHLE\DEV_", StringComparison.OrdinalIgnoreCase) == true, _ => true),
            [DeviceGroup.Phone] = Of(d => Class(d) == "WPD" && d.Text("PNPDeviceID")?.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) == true, _ => true),
            [DeviceGroup.GameController] = Of(d => Class(d) is "XnaComposite" or "XboxComposite", _ => false),
            [DeviceGroup.Biometric] = Of(d => Class(d) == "Biometric", _ => false),
            [DeviceGroup.CardReader] = Of(d => Class(d) == "SmartCardReader", _ => false),
        };
        var all = devices.Select(d => new DeviceEntry(d.Text("Name")!, Class(d) ?? "", MayBePersonal(d), (int)(d.Number("ConfigManagerErrorCode") ?? 0)))
            .OrderBy(d => d.ClassName, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        return new DevicesData
        {
            Printers = Query(Cim, "Win32_Printer", ["Name", "DriverName", "Default"]).Where(p => p.Text("Name") is not null)
                .Select(p => new PrinterItem(p.Text("Name")!, p.Text("DriverName"), p.Flag("Default") == true)).OrderByDescending(p => p.IsDefault).ToList(),
            Groups = groups,
            All = all,
            Problems = all.Where(d => IsProblem(d.ErrorCode)).ToList(),
        };
    }

    /// <summary>Names given by people: Bluetooth devices, phones and drives, printers, and what Windows derives from them.</summary>
    private static bool MayBePersonal(WmiRow d) =>
        IsBluetooth(d) || Class(d) is "WPD" or "PrintQueue" or "AudioEndpoint" or "Volume" || d.Text("PNPDeviceID")?.StartsWith(@"SWD\", StringComparison.OrdinalIgnoreCase) == true;

    public BatteryData ReadBattery()
    {
        var battery = Try("battery", _machine.Battery, new BatteryData(false, null, null, null, null, null));
        if (!battery.Present)
        {
            return battery;
        }
        var designed = Query(@"root\wmi", "BatteryStaticData", ["DesignedCapacity"]).Sum(b => b.Number("DesignedCapacity") ?? 0);
        var full = Query(@"root\wmi", "BatteryFullChargedCapacity", ["FullChargedCapacity"]).Sum(b => b.Number("FullChargedCapacity") ?? 0);
        var cycles = Query(@"root\wmi", "BatteryCycleCount", ["CycleCount"]).Select(b => Int(b.Number("CycleCount"))).Max();
        return battery with { DesignedMwh = designed > 0 ? designed : null, FullMwh = full > 0 ? full : null, Cycles = cycles };
    }
}
