// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
namespace Gepkalauz.Core.Data;

public enum SectionKind { Windows, Processor, Memory, Graphics, Board, Storage, Sound, Network, Devices, Battery, Health }

public sealed record AntivirusItem(string Name, bool IsOn, bool IsUpToDate);

/// <summary>Is the Windows firewall on for the three kinds of networks?</summary>
public sealed record FirewallState(bool Domain, bool Private, bool Public);

public sealed record WindowsData
{
    public string? Name { get; init; }
    public string? Release { get; init; }
    public string? Build { get; init; }
    public string? Architecture { get; init; }
    public DateTime? Installed { get; init; }
    public DateTime? LastStart { get; init; }
    public IReadOnlyList<string> Languages { get; init; } = [];
    public string? TimeZone { get; init; }
    public string? ComputerName { get; init; }
    public string? UserName { get; init; }
    public bool? UacOn { get; init; }
    public bool? SecureBoot { get; init; }
    public string? PowerPlan { get; init; }
    public string? DotNetFramework { get; init; }
    public string? PowerShell { get; init; }
    public IReadOnlyList<AntivirusItem> Antivirus { get; init; } = [];
    public FirewallState? Firewall { get; init; }
    public IReadOnlyList<NameValue> Folders { get; init; } = [];
    public IReadOnlyList<NameValue> Environment { get; init; } = [];
}

public sealed record NameValue(string Name, string Value);

public sealed record UpdateItem(string Id, string? Kind, DateTime? Installed);

public sealed record ServiceItem(string Name, bool Running, string? StartMode);

public sealed record TaskItem(string Name, bool Enabled);

public sealed record ProcessorItem
{
    public string? Name { get; init; }
    public string? Maker { get; init; }
    public int Cores { get; init; }
    public int Threads { get; init; }
    public int? PerformanceCores { get; init; }
    public int? EfficiencyCores { get; init; }
    public int? MaxMhz { get; init; }
    public string? Socket { get; init; }
    public string? Family { get; init; }
    public long? Level1Kb { get; init; }
    public long? Level2Kb { get; init; }
    public long? Level3Kb { get; init; }
    public bool? Virtualization { get; init; }
}

public sealed record ProcessorData(IReadOnlyList<ProcessorItem> Items, IReadOnlyList<string> InstructionSets);

public sealed record MemoryModule
{
    public string? Slot { get; init; }
    public long Bytes { get; init; }
    public int TypeCode { get; init; }
    public int FormFactor { get; init; }
    public int? ConfiguredSpeed { get; init; }
    public int? Speed { get; init; }
    public string? Maker { get; init; }
    public string? PartNumber { get; init; }
}

/// <summary>Memory as Windows sees it now, in bytes.</summary>
public sealed record MemoryStatus(long Usable, long Free, long CommitLimit, long CommitFree);

public sealed record MemoryData
{
    public IReadOnlyList<MemoryModule> Modules { get; init; } = [];
    public int? Slots { get; init; }
    public long? MaxBytes { get; init; }
    public MemoryStatus? Status { get; init; }
}

public sealed record GraphicsCard
{
    public string? Name { get; init; }
    public long? MemoryBytes { get; init; }
    public string? DriverVersion { get; init; }
    public DateTime? DriverDate { get; init; }
}

public sealed record MonitorItem
{
    public string? Name { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public double Hertz { get; init; }
    public string? Connector { get; init; }
    public double? Inches { get; init; }
    public int? Year { get; init; }
    public bool IsMain { get; init; }
}

public sealed record GraphicsData(IReadOnlyList<GraphicsCard> Cards, IReadOnlyList<MonitorItem> Monitors);

public enum FirmwareMode { Unknown, Bios, Uefi }

public enum ComputerShape { Unknown, Desktop, Laptop, Tablet, AllInOne, Mini, Server, Virtual }

public sealed record SlotItem(string Name, bool? InUse);

public sealed record BoardData
{
    public string? SystemMaker { get; init; }
    public string? SystemModel { get; init; }
    public ComputerShape Shape { get; init; }
    public string? BoardMaker { get; init; }
    public string? BoardProduct { get; init; }
    public string? BoardVersion { get; init; }
    public string? BiosMaker { get; init; }
    public string? BiosVersion { get; init; }
    public DateTime? BiosDate { get; init; }
    public FirmwareMode Firmware { get; init; }
    public bool? SecureBoot { get; init; }
    /// <summary>"2.0"; empty when there is no security chip, null when not known.</summary>
    public string? Tpm { get; init; }
    public IReadOnlyList<SlotItem> Slots { get; init; } = [];
}

public enum DiskKind { Unknown, Hdd, Ssd }

public enum DiskHealth { Unknown, Good, Warning, Bad }

/// <summary>From the health log of an NVMe disk (readable without administrator rights).</summary>
public sealed record DiskWear(int UsedPercent, long PowerOnHours, long WrittenBytes, long PowerCycles, int SparePercent, int CriticalWarning)
{
    /// <summary>The bit of <see cref="CriticalWarning"/> that is about heat; the others are about the state of the disk.</summary>
    public const int TooHot = 2;

    public int? Celsius { get; init; }

    /// <summary>How many times the disk could not give back or keep data.</summary>
    public long MediaErrors { get; init; }

    /// <summary>Minutes spent too hot in the whole life of the disk.</summary>
    public long HotMinutes { get; init; }

    public bool HasWarning => (CriticalWarning & ~TooHot) != 0;

    /// <summary>The planned life still left, in percent. The disk may count above 100 when it lives longer than planned.</summary>
    public int LeftPercent => Math.Clamp(100 - UsedPercent, 0, 100);

    /// <summary>
    /// Years left at the pace so far, with 8 hours of use a day; null while there is too little to judge by. The disk
    /// counts whole percents only, so the wear is taken one percent higher: rather too few years than too many.
    /// </summary>
    public double? YearsLeft => PowerOnHours < 500 ? null : PowerOnHours * (double)LeftPercent / (UsedPercent + 1) / (8 * 365.25);
}

public sealed record PartitionItem(string? Letter, long Bytes, string? TypeGuid);

public sealed record DiskItem
{
    public int? Number { get; init; }
    public string? Name { get; init; }
    public DiskKind Kind { get; init; }
    public string? Bus { get; init; }
    public bool IsExternal { get; init; }
    public long Bytes { get; init; }
    public DiskHealth Health { get; init; }
    public int? Rpm { get; init; }
    public string? Firmware { get; init; }
    public string? PartitionStyle { get; init; }
    public DiskWear? Wear { get; init; }
    public IReadOnlyList<PartitionItem> Partitions { get; init; } = [];
}

public enum VolumeKind { Fixed, Removable, Optical, Network }

public sealed record VolumeItem(string Letter, VolumeKind Kind, string? Label, string? FileSystem, long? Bytes, long? Free, bool IsSystem);

public sealed record StorageData(IReadOnlyList<DiskItem> Disks, IReadOnlyList<VolumeItem> Volumes, IReadOnlyList<string> OpticalDrives);

/// <summary>A name the user may have given (a phone, a headset with someone's name) is private.</summary>
public sealed record NamedDevice(string Name, bool IsPrivate = false, string? Maker = null);

public sealed record SoundData(IReadOnlyList<NamedDevice> Devices, IReadOnlyList<NamedDevice> Endpoints);

public enum NetworkKind { Other, Cable, WiFi, Bluetooth, Mobile }

public sealed record NetworkAdapter
{
    public string? Name { get; init; }
    public string? Device { get; init; }
    public NetworkKind Kind { get; init; }
    public bool IsVirtual { get; init; }
    public bool Connected { get; init; }
    public long? BitsPerSecond { get; init; }
    public IReadOnlyList<string> Addresses { get; init; } = [];
    public IReadOnlyList<string> Gateways { get; init; } = [];
    public IReadOnlyList<string> DnsServers { get; init; } = [];
}

public sealed record NetworkData(IReadOnlyList<NetworkAdapter> Adapters);

public enum DeviceGroup { Keyboard, Mouse, Printer, Camera, Bluetooth, Phone, GameController, Biometric, CardReader }

public sealed record PrinterItem(string Name, string? Driver, bool IsDefault);

public sealed record DeviceEntry(string Name, string ClassName, bool IsPrivate, int ErrorCode);

public sealed record DevicesData
{
    public IReadOnlyList<PrinterItem> Printers { get; init; } = [];
    public IReadOnlyDictionary<DeviceGroup, IReadOnlyList<NamedDevice>> Groups { get; init; } = new Dictionary<DeviceGroup, IReadOnlyList<NamedDevice>>();
    public IReadOnlyList<DeviceEntry> All { get; init; } = [];
    public IReadOnlyList<DeviceEntry> Problems { get; init; } = [];
}

/// <summary><see cref="Present"/> is false on a computer without a battery.</summary>
public sealed record BatteryData(bool Present, int? Percent, bool? PluggedIn, long? DesignedMwh, long? FullMwh, int? MinutesLeft)
{
    /// <summary>How many times it has been charged; null when the battery does not tell.</summary>
    public int? Cycles { get; init; }

    /// <summary>The part of the original capacity that is left, in percent.</summary>
    public int? HealthPercent => this is { DesignedMwh: > 0, FullMwh: > 0 } ? (int)Math.Min(100, Math.Round(100.0 * FullMwh.Value / DesignedMwh.Value)) : null;
}

/// <summary>Everything read about the computer. A part that is null has not arrived yet (or could not be read).</summary>
public sealed class SystemData
{
    public WindowsData? Windows { get; set; }
    public IReadOnlyList<UpdateItem>? Updates { get; set; }
    public IReadOnlyList<ServiceItem>? Services { get; set; }
    public IReadOnlyList<TaskItem>? Tasks { get; set; }
    public ProcessorData? Processor { get; set; }
    public MemoryData? Memory { get; set; }
    public GraphicsData? Graphics { get; set; }
    public BoardData? Board { get; set; }
    public StorageData? Storage { get; set; }
    public SoundData? Sound { get; set; }
    public NetworkData? Network { get; set; }
    public DevicesData? Devices { get; set; }
    public BatteryData? Battery { get; set; }

    /// <summary>The temperatures now; read again every few seconds.</summary>
    public IReadOnlyList<Thermometer>? Heat { get; set; }

    /// <summary>Sections whose main part could not be read (an error, or Windows did not answer in time).</summary>
    public HashSet<SectionKind> Failed { get; } = [];
}
