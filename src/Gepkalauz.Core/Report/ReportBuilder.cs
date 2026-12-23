// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using Gepkalauz.Core.Data;
using Gepkalauz.Core.Localization;

namespace Gepkalauz.Core.Report;

/// <summary>Turns the raw data into the sections shown on the screen, in the chosen language.</summary>
public sealed class ReportBuilder(Texts t, SystemData data, DateTime now)
{
    public static readonly IReadOnlyList<SectionKind> Order =
    [
        SectionKind.Windows, SectionKind.Health, SectionKind.Processor, SectionKind.Memory, SectionKind.Graphics, SectionKind.Storage, SectionKind.Board,
        SectionKind.Battery, SectionKind.Sound, SectionKind.Network, SectionKind.Devices,
    ];

    /// <summary>Lines with something to say; empty values leave no line behind.</summary>
    private sealed class Rows : List<InfoRow>
    {
        public void Add(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                Add(new InfoRow(label, value));
            }
        }

        public void AddPrivate(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                Add(InfoRow.Private(label, value));
            }
        }
    }

    private static IReadOnlyList<InfoGroup> Groups(params InfoGroup?[] groups) => groups.OfType<InfoGroup>().Where(g => g.Rows.Count > 0).ToList();

    public string TitleOf(SectionKind kind) => t["Section_" + kind];

    private InfoSection New(SectionKind kind) => new(kind, TitleOf(kind));

    private InfoSection Loading(SectionKind kind) => data.Failed.Contains(kind) ? New(kind) with { Headlines = [Unreadable] } : New(kind) with { IsLoading = true };

    private Headline Unreadable => new(t["Common_Unreadable"]);

    /// <summary>All sections in order. Those not read yet are marked as loading; a computer without a battery has no battery section.</summary>
    public IReadOnlyList<InfoSection> Build() => Order.Select(Section).OfType<InfoSection>().ToList();

    public InfoSection? Section(SectionKind kind) => kind switch
    {
        SectionKind.Windows => data.Windows is { } w ? Windows(w) : Loading(kind),
        SectionKind.Health => data.Heat is { } h ? Health(h) : Loading(kind),
        SectionKind.Processor => data.Processor is { } p ? Processor(p) : Loading(kind),
        SectionKind.Memory => data.Memory is { } m ? Memory(m) : Loading(kind),
        SectionKind.Graphics => data.Graphics is { } g ? Graphics(g) : Loading(kind),
        SectionKind.Storage => data.Storage is { } s ? Storage(s) : Loading(kind),
        SectionKind.Board => data.Board is { } b ? Board(b) : Loading(kind),
        SectionKind.Battery => data.Battery is { Present: true } a ? Battery(a) : null,
        SectionKind.Sound => data.Sound is { } s ? Sound(s) : Loading(kind),
        SectionKind.Network => data.Network is { } n ? Network(n) : Loading(kind),
        SectionKind.Devices => data.Devices is { } d ? Devices(d) : Loading(kind),
        _ => null,
    };

    private string Duration(TimeSpan span)
    {
        if (span.TotalDays >= 1)
        {
            return t.F("Format_DaysHours", (int)span.TotalDays, span.Hours);
        }
        return span.TotalHours >= 1 ? t.F("Format_HoursMinutes", (int)span.TotalHours, span.Minutes) : t.F("Format_Minutes", Math.Max(0, (int)span.TotalMinutes));
    }

    private InfoSection Windows(WindowsData w)
    {
        var statuses = new List<StatusLine>();
        foreach (var a in w.Antivirus.Where(a => a.IsOn))
        {
            statuses.Add(a.IsUpToDate ? new(StatusLevel.Good, t.F("Windows_AntivirusOn", a.Name)) : new(StatusLevel.Warning, t.F("Windows_AntivirusOld", a.Name)));
        }
        if (w.Antivirus.Count > 0 && !w.Antivirus.Any(a => a.IsOn))
        {
            statuses.Add(new(StatusLevel.Warning, t["Windows_AntivirusOff"]));
        }
        if (w.Firewall is { } f)
        {
            statuses.Add(f is { Domain: true, Private: true, Public: true } ? new(StatusLevel.Good, t["Windows_FirewallOn"]) : new(StatusLevel.Warning, t["Windows_FirewallOff"]));
        }

        var about = new Rows();
        about.Add(t["Windows_Name"], w.Name);
        about.Add(t["Windows_Release"], w.Release);
        about.Add(t["Windows_Build"], w.Build);
        about.Add(t["Windows_Architecture"], w.Architecture switch { "X64" => t["Windows_X64"], "Arm64" => t["Windows_Arm64"], var other => other });
        about.Add(t["Windows_Installed"], w.Installed is { } i ? t.Date(i) : null);
        about.Add(t["Windows_LastStart"], w.LastStart is { } l ? t.DateAndTime(l) : null);
        about.Add(t["Windows_Uptime"], w.LastStart is { } u && now > u ? Duration(now - u) : null);
        about.Add(t["Windows_Languages"], string.Join(", ", w.Languages.Select(LanguageName)));
        about.Add(t["Windows_TimeZone"], w.TimeZone);
        about.Add(t["Windows_PowerPlan"], w.PowerPlan);
        about.Add(".NET Framework", w.DotNetFramework);
        about.Add("Windows PowerShell", w.PowerShell);
        about.AddPrivate(t["Windows_ComputerName"], w.ComputerName);
        about.AddPrivate(t["Windows_UserName"], w.UserName);

        var protection = new Rows();
        foreach (var a in w.Antivirus)
        {
            protection.Add(a.Name, a.IsOn ? t[a.IsUpToDate ? "Windows_OnFresh" : "Windows_OnOld"] : t["Common_Off"]);
        }
        if (w.Firewall is { } fw)
        {
            protection.Add(t["Windows_FirewallPrivate"], t.OnOff(fw.Private));
            protection.Add(t["Windows_FirewallPublic"], t.OnOff(fw.Public));
            protection.Add(t["Windows_FirewallDomain"], t.OnOff(fw.Domain));
        }
        protection.Add(t["Windows_Uac"], w.UacOn is { } uac ? t.OnOff(uac) : null);

        return New(SectionKind.Windows) with
        {
            Headlines = [w.Name is null ? Unreadable : new Headline(w.Name, w.Release is null ? null : t.F("Windows_ReleaseLine", w.Release))],
            Statuses = statuses,
            Groups = Groups(
                new InfoGroup(t["Windows_About"], about),
                new InfoGroup(t["Windows_Protection"], protection),
                List("Windows_Updates", data.Updates, u => new InfoRow(u.Id, Join(", ", UpdateKind(u.Kind), u.Installed is { } on ? t.Date(on) : null))),
                List("Windows_Services", data.Services, s => new InfoRow(s.Name, t[s.Running ? "Windows_ServiceRuns" : "Windows_ServiceStopped"])),
                List("Windows_Tasks", data.Tasks, s => new InfoRow(s.Name, t[s.Enabled ? "Windows_TaskOn" : "Windows_TaskOff"]), isPrivate: true),
                List("Windows_Folders", w.Folders, f => new InfoRow(t["Folder_" + f.Name], f.Value), isPrivate: true),
                List("Windows_Environment", w.Environment, e => new InfoRow(e.Name, e.Value), isPrivate: true)),
        };
    }

    private string? UpdateKind(string? kind) => kind switch
    {
        "Security Update" => t["Update_Security"],
        "Update" => t["Update_Normal"],
        "Hotfix" => t["Update_Hotfix"],
        _ => kind,
    };

    private string LanguageName(string tag)
    {
        try
        {
            var c = System.Globalization.CultureInfo.GetCultureInfo(tag);
            return t.Language == "hu" && c.TwoLetterISOLanguageName == "hu" ? "magyar" : t.Language == "hu" && c.TwoLetterISOLanguageName == "en" ? "angol" : c.EnglishName;
        }
        catch (System.Globalization.CultureNotFoundException)
        {
            return tag;
        }
    }

    /// <summary>A long list with its length in the title; null while it is still being read.</summary>
    private InfoGroup? List<T>(string titleKey, IReadOnlyList<T>? items, Func<T, InfoRow> row, bool isPrivate = false) =>
        items is null ? null : new InfoGroup(t.F(titleKey, items.Count), items.Select(row).ToList()) { IsLong = true, IsPrivate = isPrivate, Note = isPrivate ? t["Common_OnlyHere"] : null };

    private static string Join(string separator, params string?[] parts) => string.Join(separator, parts.Where(p => !string.IsNullOrEmpty(p)));

    private InfoSection Processor(ProcessorData p)
    {
        string Cores(ProcessorItem i) => i is { PerformanceCores: { } fast, EfficiencyCores: { } slow }
            ? t.F("Processor_CoresHybrid", i.Cores, fast, slow, i.Threads)
            : t.F("Processor_Cores", i.Cores, i.Threads);
        var groups = p.Items.Select((i, n) =>
        {
            var rows = new Rows();
            rows.Add(t["Processor_FullName"], i.Name);
            rows.Add(t["Common_Maker"], i.Maker);
            rows.Add(t["Processor_CoreCount"], i.Cores > 0 ? i.Cores.ToString(t.Culture) : null);
            if (i is { PerformanceCores: { } fast, EfficiencyCores: { } slow })
            {
                rows.Add(t["Processor_CoreKinds"], t.F("Processor_CoreKindsValue", fast, slow));
            }
            rows.Add(t["Processor_ThreadCount"], i.Threads > 0 ? i.Threads.ToString(t.Culture) : null);
            rows.Add(t["Processor_BaseSpeed"], i.MaxMhz is { } mhz ? Units.Ghz(mhz, t.Culture) : null);
            rows.Add(t["Processor_Socket"], i.Socket);
            rows.Add(t["Processor_Family"], i.Family);
            rows.Add(t.F("Processor_Cache", 1), i.Level1Kb is { } l1 ? Units.Cache(l1, t.Culture) : null);
            rows.Add(t.F("Processor_Cache", 2), i.Level2Kb is { } l2 ? Units.Cache(l2, t.Culture) : null);
            rows.Add(t.F("Processor_Cache", 3), i.Level3Kb is { } l3 ? Units.Cache(l3, t.Culture) : null);
            rows.Add(t["Processor_Virtualization"], i.Virtualization is { } v ? t.OnOff(v) : null);
            rows.Add(t["Processor_Instructions"], string.Join(", ", p.InstructionSets));
            rows.Add(t["Heat_Temperature"], t["Heat_ProcessorWhy"]);
            return new InfoGroup(p.Items.Count > 1 ? t.F("Processor_Numbered", n + 1) : TitleOf(SectionKind.Processor), rows);
        }).ToArray();
        return New(SectionKind.Processor) with
        {
            Headlines = p.Items.Count == 0
                ? [Unreadable]
                : p.Items.Select(i => new Headline(Names.Processor(i.Name) ?? t["Common_Unknown"],
                    i.Cores == 0 ? null : Join(", ", Cores(i), i.MaxMhz is { } mhz ? Units.Ghz(mhz, t.Culture) : null))).ToList(),
            Groups = Groups(groups),
        };
    }

    private InfoSection Memory(MemoryData m)
    {
        var installed = m.Modules.Sum(x => x.Bytes);
        var total = installed > 0 ? installed : m.Status?.Usable ?? 0;
        var type = m.Modules.Select(x => Names.MemoryType(x.TypeCode)).OfType<string>().FirstOrDefault();
        var speed = m.Modules.Select(x => x.ConfiguredSpeed ?? x.Speed).FirstOrDefault(s => s is not null);

        var all = new Rows();
        all.Add(t["Memory_Installed"], installed > 0 ? Units.Memory(installed, t.Culture) : null);
        if (m.Status is { } s)
        {
            all.Add(t["Memory_Usable"], Units.MemoryExact(s.Usable, t.Culture));
            all.Add(t["Memory_InUse"], Units.MemoryExact(s.Usable - s.Free, t.Culture));
            all.Add(t["Memory_Free"], Units.MemoryExact(s.Free, t.Culture));
            all.Add(t["Memory_PageFile"], s.CommitLimit > s.Usable ? Units.MemoryExact(s.CommitLimit - s.Usable, t.Culture) : null);
        }
        if (m.Slots is { } slots && slots >= m.Modules.Count && m.Modules.Count > 0)
        {
            all.Add(t["Memory_Slots"], t.F("Memory_SlotsValue", slots, m.Modules.Count));
        }
        all.Add(t["Memory_Max"], m.MaxBytes is { } max && max >= installed ? Units.Memory(max, t.Culture) : null);

        var groups = new List<InfoGroup?> { new(TitleOf(SectionKind.Memory), all) };
        groups.AddRange(m.Modules.Select((x, n) =>
        {
            var rows = new Rows();
            rows.Add(t["Memory_Size"], Units.Memory(x.Bytes, t.Culture));
            rows.Add(t["Memory_Type"], Join(" ", Names.MemoryType(x.TypeCode), x.FormFactor switch { 8 => "DIMM", 12 => "SO-DIMM", _ => null }));
            rows.Add(t["Memory_Speed"], (x.ConfiguredSpeed ?? x.Speed) is { } now ? now.ToString(t.Culture) + " MT/s" : null);
            rows.Add(t["Memory_RatedSpeed"], x.Speed is { } rated && x.ConfiguredSpeed is { } set && rated != set ? rated.ToString(t.Culture) + " MT/s" : null);
            rows.Add(t["Common_Maker"], x.Maker);
            rows.Add(t["Memory_Part"], x.PartNumber);
            rows.Add(t["Memory_Slot"], x.Slot);
            return new InfoGroup(t.F("Memory_Module", n + 1), rows);
        }));

        return New(SectionKind.Memory) with
        {
            Headlines =
            [
                total == 0
                    ? Unreadable
                    : new Headline(Join(" ", Units.Memory(total, t.Culture), type),
                        m.Modules.Count == 0 ? null : Join(", ", t.F(m.Modules.Count == 1 ? "Memory_ModulesOne" : "Memory_Modules", m.Modules.Count), speed is { } mts ? mts.ToString(t.Culture) + " MT/s" : null)),
            ],
            Bars = m.Status is { Usable: > 0 } st
                ? [new UsageBar(t["Memory_BarTitle"], t.F("Memory_BarText", Units.MemoryExact(st.Usable - st.Free, t.Culture), Units.MemoryExact(st.Usable, t.Culture)), 1 - (double)st.Free / st.Usable, false)]
                : [],
            Groups = Groups([.. groups]),
        };
    }

    private InfoSection Graphics(GraphicsData g)
    {
        string Picture(MonitorItem m) => m.Width == 0 ? "" : $"{m.Width} × {m.Height}" + (m.Hertz >= 1 ? ", " + Units.Hertz(m.Hertz) : "");
        string Name(MonitorItem m, int n) => m switch
        {
            { Connector: "internal" } => t["Monitor_Internal"],
            { Name: { } name } => t.F("Monitor_Line", name),
            _ => g.Monitors.Count > 1 ? t.F("Monitor_Numbered", n + 1) : t["Monitor_Single"],
        };
        // Monitors showing the same picture are all at the same place, so each looks like the main one.
        var mirrored = g.Monitors.Count(m => m.IsMain) > 1;
        var headlines = g.Cards.OrderByDescending(c => c.MemoryBytes ?? 0)
            .Select(c => new Headline(c.Name!, c.MemoryBytes is { } b ? t.F("Graphics_MemoryLine", Units.Memory(b, t.Culture)) : null)).ToList();
        if (headlines.Count == 0)
        {
            headlines.Add(Unreadable);
        }
        headlines.AddRange(g.Monitors.Select((m, n) => new Headline(Name(m, n), Picture(m) is { Length: > 0 } p ? p : null)));

        var groups = new List<InfoGroup?>();
        foreach (var c in g.Cards.OrderByDescending(c => c.MemoryBytes ?? 0))
        {
            var rows = new Rows();
            rows.Add(t["Graphics_Memory"], c.MemoryBytes is { } b ? Units.Memory(b, t.Culture) : null);
            rows.Add(t["Graphics_Driver"], c.DriverVersion);
            rows.Add(t["Graphics_DriverDate"], c.DriverDate is { } d ? t.Date(d) : null);
            groups.Add(new InfoGroup(c.Name!, rows));
        }
        for (var n = 0; n < g.Monitors.Count; n++)
        {
            var m = g.Monitors[n];
            var rows = new Rows();
            rows.Add(t["Monitor_Picture"], m.Width == 0 ? null : t.F("Monitor_PictureValue", m.Width, m.Height));
            rows.Add(t["Monitor_Refresh"], m.Hertz >= 1 ? Units.Hertz(m.Hertz) : null);
            rows.Add(t["Monitor_Size"], m.Inches is { } inch ? t.F("Monitor_SizeValue", inch, inch * 2.54) : null);
            rows.Add(t["Monitor_Connector"], m.Connector == "internal" ? t["Monitor_BuiltIn"] : m.Connector);
            rows.Add(t["Monitor_Year"], m.Year?.ToString(t.Culture));
            rows.Add(t["Monitor_Main"], g.Monitors.Count > 1 && !mirrored ? t.YesNo(m.IsMain) : null);
            rows.Add(t["Monitor_Mirrored"], mirrored && m.IsMain ? t["Common_Yes"] : null);
            groups.Add(new InfoGroup(Name(m, n), rows));
        }
        return New(SectionKind.Graphics) with { Headlines = headlines, Groups = Groups([.. groups]) };
    }

    private InfoSection Board(BoardData b)
    {
        var board = Join(" ", b.BoardMaker, b.BoardProduct);
        // A ready-made computer has a model name of its own; in a home-built one the board's name stands there too.
        var hasModel = b.SystemModel is not null && b.BoardProduct?.Contains(b.SystemModel, StringComparison.OrdinalIgnoreCase) != true;
        var computer = hasModel
            ? b.SystemMaker is { } maker && !b.SystemModel!.StartsWith(maker, StringComparison.OrdinalIgnoreCase) ? maker + " " + b.SystemModel : b.SystemModel
            : null;
        var shape = b.Shape == ComputerShape.Unknown ? null : t["Shape_" + b.Shape];
        var main = new Headline(computer ?? (board.Length > 0 ? board : null) ?? t["Common_Unreadable"],
            computer is null ? shape : Join(", ", shape, board.Length > 0 ? t.F("Board_Line", board) : null));

        var rows = new Rows();
        rows.Add(t["Board_Computer"], computer);
        rows.Add(t["Board_Shape"], shape);
        rows.Add(t["Board_Maker"], b.BoardMaker);
        rows.Add(t["Board_Product"], b.BoardProduct);
        rows.Add(t["Board_Version"], b.BoardVersion);

        var bios = new Rows();
        bios.Add(t["Common_Maker"], b.BiosMaker);
        bios.Add(t["Bios_Version"], b.BiosVersion);
        bios.Add(t["Bios_Date"], b.BiosDate is { } d ? t.Date(d) : null);
        bios.Add(t["Bios_Mode"], b.Firmware switch { FirmwareMode.Uefi => "UEFI", FirmwareMode.Bios => t["Bios_Legacy"], _ => null });
        bios.Add(t["Bios_SecureBoot"], b.SecureBoot is { } secure ? t.OnOff(secure) : null);
        bios.Add(t["Bios_Tpm"], b.Tpm switch { null => null, "" => t["Bios_NoTpm"], var version => t.F("Bios_TpmValue", version) });

        return New(SectionKind.Board) with
        {
            Headlines = [main],
            Groups = Groups(
                new InfoGroup(TitleOf(SectionKind.Board), rows),
                new InfoGroup("BIOS", bios),
                // Many mainboards simply report every slot as used; only a mixed answer says something.
                !b.Slots.Any(s => s.InUse == false) ? null : new InfoGroup(t["Board_Slots"], b.Slots.Select(s => new InfoRow(s.Name, s.InUse switch { true => t["Slot_Used"], false => t["Slot_Free"], _ => t["Common_Unknown"] })).ToList())),
        };
    }

    private string DiskKindName(DiskItem d) => d.IsExternal ? t["Disk_External"] : d.Kind switch { DiskKind.Ssd => "SSD", DiskKind.Hdd => t["Disk_Hdd"], _ => t["Disk_Plain"] };

    /// <summary>Little room left: under 10 GB, or under a tenth of the drive when that is less than 100 GB.</summary>
    internal static bool IsLow(VolumeItem v) =>
        v is { Bytes: > 20L << 30, Free: { } free } && (free < 10L << 30 || free < v.Bytes / 10 && free < 100L << 30);

    private List<StatusLine> DiskTroubles(IReadOnlyList<DiskItem> disks)
    {
        var statuses = new List<StatusLine>();
        foreach (var d in disks)
        {
            var name = d.Name ?? t["Common_Unknown"];
            if (d.Health == DiskHealth.Bad)
            {
                statuses.Add(new(StatusLevel.Bad, t.F("Disk_StatusBad", name)));
            }
            else if (d.Health == DiskHealth.Warning || d.Wear is { HasWarning: true })
            {
                statuses.Add(new(StatusLevel.Warning, t.F("Disk_StatusWarning", name)));
            }
            else if (d.Wear is { UsedPercent: >= 90 })
            {
                statuses.Add(new(StatusLevel.Warning, t.F("Disk_StatusWorn", name, d.Wear.UsedPercent)));
            }
        }
        return statuses;
    }

    private static string Degrees(int celsius) => $"{celsius} °C";

    private string HeatName(Thermometer m) => m.Disk is null ? t["Heat_Graphics"] : m.DiskKind switch { DiskKind.Ssd => "SSD", DiskKind.Hdd => t["Heat_Hdd"], _ => t["Heat_Disk"] };

    /// <summary>The temperatures and how much life the parts that wear out still have.</summary>
    private InfoSection Health(IReadOnlyList<Thermometer> heat)
    {
        var disks = data.Storage?.Disks ?? [];
        var worn = disks.Where(d => d.Wear is not null).ToList();
        var battery = data.Battery is { Present: true } b ? b : null;

        var headlines = heat.Select(m => new Headline(t.F("Heat_Line", HeatName(m), Degrees(m.Celsius)), m.Name)).ToList();
        if (headlines.Count == 0)
        {
            headlines.Add(new Headline(t["Heat_None"]));
        }

        var statuses = heat.Where(m => m.Level != HeatLevel.Good).OrderByDescending(m => m.Level)
            .Select(m => new StatusLine(m.Level == HeatLevel.Hot ? StatusLevel.Bad : StatusLevel.Warning, t.F(m.Level == HeatLevel.Hot ? "Heat_StatusHot" : "Heat_StatusWarm", m.Name ?? HeatName(m)))).ToList();
        if (heat.Count > 0 && statuses.Count == 0)
        {
            statuses.Add(new(StatusLevel.Good, t[heat.Count == 1 ? "Heat_StatusGoodOne" : "Heat_StatusGood"]));
        }
        var troubles = DiskTroubles(disks);
        statuses.AddRange(troubles);
        if (troubles.Count == 0 && worn.Count > 0)
        {
            statuses.Add(new(StatusLevel.Good, t["Life_StatusGood"]));
        }
        if (battery?.HealthPercent is < WornBattery and var low)
        {
            statuses.Add(new(StatusLevel.Warning, t.F("Battery_Worn", low)));
        }

        // With one such disk its model is already in the line above.
        var bars = worn.Select(d => new UsageBar(worn.Count == 1 ? t["Life_BarTitle"] : t.F("Life_BarTitleOf", d.Name ?? DiskKindName(d)), t.F("Life_BarText", d.Wear!.LeftPercent), d.Wear.LeftPercent / 100.0, d.Wear.LeftPercent <= 10)).ToList();
        if (battery?.HealthPercent is { } left)
        {
            bars.Add(new UsageBar(t["Life_BatteryBarTitle"], t.F("Life_BatteryBarText", left), left / 100.0, left < WornBattery));
        }

        var groups = new List<InfoGroup?>();
        foreach (var m in heat)
        {
            var rows = new Rows();
            rows.Add(t["Heat_Now"], t.F("Heat_NowValue", Degrees(m.Celsius), t[m.Level switch { HeatLevel.Hot => "Heat_Hot", HeatLevel.Warm => "Heat_Warm", _ => "Heat_Good" }]));
            rows.Add(t["Heat_Lowest"], Degrees(m.Lowest));
            rows.Add(t["Heat_Highest"], Degrees(m.Highest));
            rows.Add(t["Heat_WarmFrom"], Degrees(m.WarmFrom));
            rows.Add(t["Heat_HotFrom"], Degrees(m.HotFrom));
            if (disks.FirstOrDefault(d => m.Disk is not null && d.Number == m.Disk)?.Wear is { } log)
            {
                rows.Add(t["Heat_HotTime"], log.HotMinutes == 0 ? t["Heat_Never"] : Duration(TimeSpan.FromMinutes(log.HotMinutes)));
            }
            groups.Add(new InfoGroup(t.F("Heat_Title", m.Name ?? HeatName(m)), rows));
        }
        groups.Add(new InfoGroup(t.F("Heat_Title", TitleOf(SectionKind.Processor)), [new InfoRow("", t["Heat_ProcessorWhy"])]));
        foreach (var d in worn)
        {
            var w = d.Wear!;
            var rows = new Rows();
            rows.Add(t["Life_Left"], $"{w.LeftPercent}%");
            rows.Add(t["Life_Years"], w switch
            {
                { LeftPercent: 0 } => t["Life_Over"],
                { YearsLeft: null } => t["Life_TooEarly"],
                { YearsLeft: >= 20 } => t["Life_Many"],
                { YearsLeft: < 1 } => t["Life_Under1"],
                { YearsLeft: { } years } => t.F("Life_YearsValue", (int)years),
            });
            rows.Add(t["Disk_Written"], Units.DiskSize(w.WrittenBytes, t.Culture));
            rows.Add(t["Disk_Hours"], t.F("Disk_HoursValue", w.PowerOnHours));
            rows.Add(t["Life_Spare"], $"{w.SparePercent}%");
            rows.Add(t["Life_Errors"], w.MediaErrors.ToString("N0", t.Culture));
            groups.Add(new InfoGroup(t.F("Life_Title", d.Name ?? DiskKindName(d)), rows) { Note = t["Life_Note"] });
        }
        groups.Add(new InfoGroup(t["Life_Others"], disks.Where(d => d.Wear is null).Select(d => new InfoRow(d.Name ?? DiskKindName(d), t.F("Life_OthersValue", t["Health_" + d.Health]))).ToList()) { Note = t["Life_OthersNote"] });
        if (battery is not null)
        {
            var rows = new Rows();
            rows.Add(t["Battery_Health"], battery.HealthPercent is { } h ? $"{h}%" : t["Common_Unknown"]);
            rows.Add(t["Battery_Cycles"], battery.Cycles?.ToString("N0", t.Culture));
            groups.Add(new InfoGroup(t.F("Life_Title", TitleOf(SectionKind.Battery)), rows));
        }
        return New(SectionKind.Health) with { Headlines = headlines, Statuses = statuses, Bars = bars, Groups = Groups([.. groups]) };
    }

    private InfoSection Storage(StorageData s)
    {
        var headlines = s.Disks.Select(d => new Headline($"{Units.DiskSize(d.Bytes, t.Culture)} {DiskKindName(d)}", d.Name)).ToList();
        if (headlines.Count == 0)
        {
            headlines.Add(Unreadable);
        }

        var statuses = DiskTroubles(s.Disks);
        if (statuses.Count == 0 && s.Disks.Count > 0 && s.Disks.All(d => d.Health == DiskHealth.Good))
        {
            statuses.Add(new(StatusLevel.Good, t[s.Disks.Count == 1 ? "Disk_StatusGoodOne" : "Disk_StatusGood"]));
        }
        statuses.AddRange(s.Volumes.Where(IsLow).Select(v => new StatusLine(StatusLevel.Warning, t.F("Volume_StatusLow", v.Letter))));

        var bars = s.Volumes.Where(v => v is { Bytes: > 0, Free: not null })
            .Select(v => new UsageBar(v.Letter, t.F("Volume_BarText", Units.Space(v.Free!.Value, t.Culture), Units.Space(v.Bytes!.Value, t.Culture)), 1 - (double)v.Free.Value / v.Bytes.Value, IsLow(v))).ToList();

        var groups = new List<InfoGroup?>();
        foreach (var d in s.Disks)
        {
            var rows = new Rows();
            rows.Add(t["Disk_Size"], t.F("Disk_SizeValue", Units.DiskSize(d.Bytes, t.Culture), Units.Space(d.Bytes, t.Culture)));
            rows.Add(t["Disk_Kind"], d.Kind switch { DiskKind.Ssd => "SSD", DiskKind.Hdd => t["Disk_Hdd"], _ => null });
            rows.Add(t["Disk_Bus"], d.IsExternal && d.Bus is not null ? t.F("Disk_BusExternal", d.Bus) : d.Bus);
            rows.Add(t["Disk_Rpm"], d.Rpm is { } rpm ? t.F("Disk_RpmValue", rpm) : null);
            rows.Add(t["Disk_Health"], t["Health_" + d.Health]);
            if (d.Wear is { } w)
            {
                rows.Add(t["Disk_Wear"], t.F("Disk_WearValue", w.UsedPercent));
                rows.Add(t["Disk_Hours"], t.F("Disk_HoursValue", w.PowerOnHours));
                rows.Add(t["Disk_Starts"], w.PowerCycles.ToString("N0", t.Culture));
                rows.Add(t["Disk_Written"], Units.DiskSize(w.WrittenBytes, t.Culture));
            }
            rows.Add(t["Disk_Letters"], string.Join(", ", d.Partitions.Select(p => p.Letter).OfType<string>()));
            rows.Add(t["Disk_Partitions"], string.Join("; ", d.Partitions.Select(p => $"{p.Letter ?? PartitionName(p)} {Units.Space(p.Bytes, t.Culture)}")));
            rows.Add(t["Disk_Style"], d.PartitionStyle);
            rows.Add(t["Disk_Firmware"], d.Firmware);
            groups.Add(new InfoGroup(d.Name ?? t["Disk_Plain"], rows));
        }
        foreach (var v in s.Volumes)
        {
            var rows = new Rows();
            rows.AddPrivate(t["Volume_Label"], v.Label);
            rows.Add(t["Volume_Kind"], t["Volume_" + v.Kind]);
            rows.Add(t["Volume_FileSystem"], v.FileSystem);
            rows.Add(t["Volume_Total"], v.Bytes is { } b ? Units.Space(b, t.Culture) : null);
            rows.Add(t["Volume_Used"], v is { Bytes: { } all, Free: { } free } ? Units.Space(all - free, t.Culture) : null);
            rows.Add(t["Volume_Free"], v.Free is { } f ? Units.Space(f, t.Culture) : null);
            rows.Add(t["Volume_System"], v.IsSystem ? t["Common_Yes"] : null);
            groups.Add(new InfoGroup(t.F("Volume_Title", v.Letter), rows));
        }
        groups.Add(new InfoGroup(t["Disk_Optical"], s.OpticalDrives.Select(o => new InfoRow("", o)).ToList()));

        var ready = Groups([.. groups]);
        return New(SectionKind.Storage) with
        {
            Headlines = headlines,
            Statuses = statuses,
            Bars = bars,
            // Two ways of counting meet here; say why the numbers differ.
            Groups = ready.Count > 0 && s.Disks.Count > 0 ? [ready[0] with { Note = t["Disk_SizeNote"] }, .. ready.Skip(1)] : ready,
        };
    }

    private string PartitionName(PartitionItem p) => t[p.TypeGuid switch
    {
        "{c12a7328-f81f-11d2-ba4b-00a0c93ec93b}" => "Partition_Efi",
        "{e3c9e316-0b5c-4db8-817d-f92df00215ae}" => "Partition_Reserved",
        "{de94bba4-06d1-4d40-a16a-bfd50179d6ac}" => "Partition_Recovery",
        _ => "Partition_Other",
    }];

    private InfoSection Sound(SoundData s)
    {
        // The sound of the graphics card goes to a monitor or television; the computer's own sound comes first.
        static int Rank(NamedDevice d) => d.Name.Contains("AMD ", StringComparison.Ordinal) || d.Name.Contains("NVIDIA", StringComparison.Ordinal) || d.Name.Contains("HDMI", StringComparison.Ordinal) || d.Name.Contains("Intel(R) Display", StringComparison.Ordinal) ? 1 : 0;
        var own = s.Devices.Where(d => !d.IsPrivate).OrderBy(Rank).ToList();
        return New(SectionKind.Sound) with
        {
            Headlines = own.Count == 0 ? [new Headline(t["Sound_None"])] : [new Headline(own[0].Name, own.Count > 1 ? string.Join(", ", own.Skip(1).Select(d => d.Name)) : null)],
            Groups = Groups(
                new InfoGroup(t["Sound_Devices"], own.Select(d => Item(d)).ToList()),
                new InfoGroup(t["Sound_Bluetooth"], s.Devices.Where(d => d.IsPrivate).Select(d => Item(d)).ToList()),
                new InfoGroup(t["Sound_Endpoints"], s.Endpoints.Select(d => Item(d)).ToList())),
        };
    }

    private static InfoRow Item(NamedDevice d) => d.IsPrivate ? InfoRow.Private("", d.Name) : new InfoRow("", d.Name);

    private string NetworkKindName(NetworkAdapter a) => t["Network_" + a.Kind];

    private InfoSection Network(NetworkData n)
    {
        var real = n.Adapters.Where(a => !a.IsVirtual && a.Kind != NetworkKind.Bluetooth).ToList();
        var connected = real.Where(a => a.Connected).ToList();
        var headlines = connected.Select(a => new Headline(t.F("Network_ConnectedLine", NetworkKindName(a)),
            Join(", ", a.Device, a.BitsPerSecond is { } s ? Units.Speed(s, t.Culture) : null))).ToList();
        if (headlines.Count == 0)
        {
            headlines.Add(new Headline(t[real.Count == 0 ? "Network_NoAdapter" : "Network_NotConnected"]));
        }
        InfoGroup Group(NetworkAdapter a)
        {
            var rows = new Rows();
            rows.Add(t["Network_Kind"], NetworkKindName(a));
            rows.Add(t["Network_State"], t[a.Connected ? "Network_Connected" : "Network_Disconnected"]);
            rows.Add(t["Network_Speed"], a.BitsPerSecond is { } s ? Units.Speed(s, t.Culture) : null);
            rows.AddPrivate(t["Network_Address"], string.Join(", ", a.Addresses));
            rows.AddPrivate(t["Network_Gateway"], string.Join(", ", a.Gateways));
            rows.AddPrivate(t["Network_Dns"], string.Join(", ", a.DnsServers));
            return new InfoGroup(a.Device ?? a.Name ?? t["Common_Unknown"], rows);
        }
        var others = n.Adapters.Where(a => !real.Contains(a)).ToList();
        return New(SectionKind.Network) with
        {
            Headlines = headlines,
            Groups = Groups([.. real.Select(Group),
                others.Count == 0 ? null : List("Network_Virtual", others, a => new InfoRow(a.Device ?? a.Name ?? t["Common_Unknown"], t[a.Connected ? "Network_On" : "Network_Off"]))]),
        };
    }

    private static readonly string[] VirtualPrinters = ["Microsoft Print", "Microsoft XPS", "OneNote", "Fax", "PDF"];

    private static bool IsVirtualPrinter(PrinterItem p) => VirtualPrinters.Any(v => p.Name.Contains(v, StringComparison.OrdinalIgnoreCase));

    private InfoSection Devices(DevicesData d)
    {
        // A printer's name can be anything ("Mary's printer"); what is shared is the name of its driver.
        static string? SharedName(PrinterItem p) => p.Driver;
        var printers = d.Printers.Where(p => !IsVirtualPrinter(p)).ToList();
        var headlines = printers.Count == 0
            ? [new Headline(t["Devices_NoPrinter"])]
            : printers.Select(p => new Headline(t.F("Devices_PrinterLine", p.Name), p.IsDefault ? t["Devices_DefaultPrinter"] : null)
            {
                SharedMain = SharedName(p) is { } driver ? t.F("Devices_PrinterLine", driver) : null,
            }).ToList();
        var statuses = new List<StatusLine>();
        if (d.Problems.Count > 0)
        {
            var names = d.Problems.Select(p => p.Name).Distinct().ToList();
            var shared = d.Problems.Where(p => !p.IsPrivate).Select(p => p.Name).Distinct().ToList();
            statuses.Add(new StatusLine(StatusLevel.Warning, t.F("Devices_Problem", string.Join(", ", names)))
            {
                Shared = shared.Count == 0 ? null : t.F("Devices_Problem", string.Join(", ", shared)),
            });
        }
        else if (d.All.Count > 0)
        {
            statuses.Add(new(StatusLevel.Good, t["Devices_AllWork"]));
        }
        var groups = new List<InfoGroup?>
        {
            new(t["Devices_Printers"], d.Printers.Select(p => new InfoRow("", p.Name + (p.IsDefault ? $" ({t["Devices_DefaultPrinter"]})" : "")) { Shared = SharedName(p) }).ToList()),
        };
        groups.AddRange(Enum.GetValues<DeviceGroup>().Where(g => g != DeviceGroup.Printer && d.Groups.ContainsKey(g))
            .Select(g => new InfoGroup(t["DeviceGroup_" + g], d.Groups[g].Select(Item).ToList())));
        groups.Add(d.Problems.Count == 0 ? null : new InfoGroup(t["Devices_Problems"],
            d.Problems.Select(p => new InfoRow(p.Name, t.F("Devices_ProblemCode", p.ErrorCode)) { Shared = p.IsPrivate ? null : t.F("Devices_ProblemCode", p.ErrorCode) }).ToList()));
        groups.Add(List("Devices_All", d.All, x => x.IsPrivate ? InfoRow.Private(ClassName(x.ClassName), x.Name) : new InfoRow(ClassName(x.ClassName), x.Name)));
        return New(SectionKind.Devices) with { Headlines = headlines, Statuses = statuses, Groups = Groups([.. groups]) };
    }

    private string ClassName(string pnpClass) => pnpClass.Length == 0 ? t["Common_Other"] : pnpClass;

    /// <summary>Under this part of the original capacity (percent) a battery counts as worn.</summary>
    private const int WornBattery = 60;

    private InfoSection Battery(BatteryData b)
    {
        var health = b.HealthPercent;
        var rows = new Rows();
        rows.Add(t["Battery_Charge"], b.Percent is { } p ? $"{p}%" : null);
        rows.Add(t["Battery_Power"], b.PluggedIn is { } plugged ? t[plugged ? "Battery_PluggedIn" : "Battery_OnBattery"] : null);
        rows.Add(t["Battery_TimeLeft"], b.MinutesLeft is { } minutes ? Duration(TimeSpan.FromMinutes(minutes)) : null);
        rows.Add(t["Battery_Designed"], b.DesignedMwh is { } designed ? (designed / 1000.0).ToString("0.0", t.Culture) + " Wh" : null);
        rows.Add(t["Battery_Full"], b.FullMwh is { } full ? (full / 1000.0).ToString("0.0", t.Culture) + " Wh" : null);
        rows.Add(t["Battery_Health"], health is { } h ? $"{h}%" : null);
        rows.Add(t["Battery_Cycles"], b.Cycles?.ToString("N0", t.Culture));
        return New(SectionKind.Battery) with
        {
            Headlines = [new Headline(b.Percent is { } now ? t.F("Battery_Line", now) : t["Common_Unknown"], b.PluggedIn is { } on ? t[on ? "Battery_PluggedIn" : "Battery_OnBattery"] : null)],
            Statuses = health switch
            {
                null => [],
                < WornBattery => [new(StatusLevel.Warning, t.F("Battery_Worn", health))],
                _ => [new(StatusLevel.Good, t.F("Battery_Good", health))],
            },
            Groups = Groups(new InfoGroup(TitleOf(SectionKind.Battery), rows)),
        };
    }
}
