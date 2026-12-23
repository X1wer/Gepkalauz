// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
namespace Gepkalauz.Core.Data;

/// <summary>What is read from Windows outside WMI (registry, system calls). Tests use a made-up computer.</summary>
public interface IMachine
{
    /// <summary>A value under HKEY_LOCAL_MACHINE; null when it does not exist.</summary>
    object? Registry(string key, string name);

    FirmwareMode Firmware();

    /// <summary>The version of the security chip ("2.0"); empty when there is none, null when Windows does not say.</summary>
    string? Tpm();

    MemoryStatus? Memory();

    string? PowerPlan();

    FirewallState? Firewall();

    /// <summary>Number of cores by efficiency class (one entry on processors with equal cores).</summary>
    IReadOnlyDictionary<int, int> CoresByClass();

    IReadOnlyList<string> InstructionSets();

    /// <summary>The active monitors; the key is the monitor's device path in WMI's form ("DISPLAY\SAM0659\…").</summary>
    IReadOnlyList<(string Key, MonitorItem Monitor)> Monitors();

    IReadOnlyList<VolumeItem> Volumes();

    DiskWear? NvmeWear(int diskNumber);

    /// <summary>The temperature of a disk in °C, for disks without an NVMe health log; null when it does not tell.</summary>
    int? DiskTemperature(int diskNumber);

    /// <summary>The graphics cards that tell their temperature.</summary>
    IReadOnlyList<GraphicsHeat> GraphicsTemperatures();

    /// <summary>Addresses of the network adapters by their identifier in Windows ("{…}").</summary>
    IReadOnlyDictionary<string, AdapterAddresses> Addresses();

    IReadOnlyList<TaskItem> Tasks();

    IReadOnlyList<NameValue> Folders();

    IReadOnlyList<NameValue> Environment();

    BatteryData Battery();

    string ComputerName { get; }

    string UserName { get; }

    string TimeZone { get; }

    string Architecture { get; }
}

public sealed record AdapterAddresses(IReadOnlyList<string> Addresses, IReadOnlyList<string> Gateways, IReadOnlyList<string> DnsServers);
