// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text.RegularExpressions;

namespace Gepkalauz.Core.Data;

/// <summary>Turns the names in the hardware into ones people recognise.</summary>
public static partial class Names
{
    [GeneratedRegex(@"\((R|TM|C)\)|®", RegexOptions.IgnoreCase)]
    private static partial Regex Marks();

    [GeneratedRegex(@"^\d+(th|st|nd|rd) Gen\s+", RegexOptions.IgnoreCase)]
    private static partial Regex Generation();

    [GeneratedRegex(@"\s+(@.*|(\w+-Core )?Processor\b.*|with .*Graphics.*|,?\s*\d+ Compute Cores.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ProcessorTail();

    /// <summary>"Intel(R) Core(TM) i7-8700K CPU @ 3.70GHz" → "Intel Core i7-8700K".</summary>
    public static string? Processor(string? raw)
    {
        if (WmiRow.Clean(raw) is not { } s)
        {
            return null;
        }
        s = Marks().Replace(s, " ");
        s = Generation().Replace(WmiRow.Clean(s) ?? "", "");
        s = ProcessorTail().Replace(s, "");
        s = Regex.Replace(s, @"\bCPU\b", " ");
        return WmiRow.Clean(s) ?? WmiRow.Clean(raw);
    }

    [GeneratedRegex(@"\b(FC)?(LGA|BGA|PGA)|^r?PGA|\bAM\d|\bFM\d|\bF[PTS]\d|\bs?TRX?\d|\bSP\d|^Socket \S", RegexOptions.IgnoreCase)]
    private static partial Regex KnownSocket();

    /// <summary>The processor's socket; many mainboards put a meaningless part mark ("U3E1") here, which is left out.</summary>
    public static string? Socket(string? raw) => Real(raw) is { } s && KnownSocket().IsMatch(s) ? s : null;

    private static readonly (string Start, string Name)[] Makers =
    [
        ("Micro-Star", "MSI"), ("ASUSTeK", "ASUS"), ("Gigabyte", "Gigabyte"), ("ASRock", "ASRock"), ("Hewlett-Packard", "HP"), ("HP Inc", "HP"),
        ("Dell", "Dell"), ("LENOVO", "Lenovo"), ("Acer", "Acer"), ("Fujitsu", "Fujitsu"), ("TOSHIBA", "Toshiba"), ("Dynabook", "Dynabook"),
        ("SAMSUNG", "Samsung"), ("Intel", "Intel"), ("GenuineIntel", "Intel"), ("AuthenticAMD", "AMD"), ("Advanced Micro Devices", "AMD"),
        ("American Megatrends", "American Megatrends (AMI)"), ("Biostar", "Biostar"), ("Microsoft", "Microsoft"), ("HUAWEI", "Huawei"),
        ("Apple", "Apple"), ("Medion", "Medion"), ("Kingston", "Kingston"), ("Crucial", "Crucial"), ("Corsair", "Corsair"), ("G.Skill", "G.Skill"),
        ("SK hynix", "SK hynix"), ("Hynix", "SK hynix"), ("Micron", "Micron"), ("Realtek", "Realtek"), ("Qualcomm", "Qualcomm"),
    ];

    /// <summary>A company name in its everyday form; null for the empty phrases factories leave in.</summary>
    public static string? Maker(string? raw)
    {
        if (Real(raw) is not { } s)
        {
            return null;
        }
        foreach (var (start, name) in Makers)
        {
            if (s.StartsWith(start, StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }
        }
        return s;
    }

    private static readonly string[] Placeholders =
    [
        "to be filled", "default string", "system manufacturer", "system product name", "system version", "not specified", "not applicable", "o.e.m",
        "undefined", "unknown", "none", "n/a", "invalid", "type2 -", "base board",
    ];

    /// <summary>The text, unless it is one of the phrases factories leave in ("To be filled by O.E.M.").</summary>
    public static string? Real(string? raw)
    {
        var s = WmiRow.Clean(raw);
        return s is null || s.All(c => c is '0' or '.' or '-' or ' ' or 'x' or 'X') || Placeholders.Any(p => s.StartsWith(p, StringComparison.OrdinalIgnoreCase)) ? null : s;
    }

    /// <summary>The memory type from its SMBIOS number.</summary>
    public static string? MemoryType(int code) => code switch
    {
        20 => "DDR",
        21 or 22 => "DDR2",
        24 => "DDR3",
        26 => "DDR4",
        27 => "LPDDR",
        28 => "LPDDR2",
        29 => "LPDDR3",
        30 => "LPDDR4",
        34 => "DDR5",
        35 => "LPDDR5",
        _ => null,
    };

    public static ComputerShape Shape(IEnumerable<long> chassisTypes, bool isVirtual)
    {
        if (isVirtual)
        {
            return ComputerShape.Virtual;
        }
        foreach (var t in chassisTypes)
        {
            switch (t)
            {
                case 3 or 4 or 5 or 6 or 7 or 15 or 16 or 24:
                    return ComputerShape.Desktop;
                case 8 or 9 or 10 or 14 or 31 or 32:
                    return ComputerShape.Laptop;
                case 11 or 30:
                    return ComputerShape.Tablet;
                case 13:
                    return ComputerShape.AllInOne;
                case 34 or 35 or 36:
                    return ComputerShape.Mini;
                case 17 or 23 or 28 or 29:
                    return ComputerShape.Server;
            }
        }
        return ComputerShape.Unknown;
    }

    /// <summary>The .NET Framework 4 version from its release number in the registry.</summary>
    public static string? DotNetFramework(long? release) => release switch
    {
        null => null,
        >= 533320 => "4.8.1",
        >= 528040 => "4.8",
        >= 461808 => "4.7.2",
        >= 461308 => "4.7.1",
        >= 460798 => "4.7",
        >= 394802 => "4.6.2",
        _ => "4",
    };

    [GeneratedRegex(@"[-_ ]?S-1-\d+(-\d+)+")]
    private static partial Regex AccountId();

    /// <summary>Removes account identifiers from the names of scheduled tasks.</summary>
    public static string WithoutAccountId(string name) => WmiRow.Clean(AccountId().Replace(name, "")) ?? name;

    [GeneratedRegex(@"_[0-9a-f]{4,8}$")]
    private static partial Regex SessionSuffix();

    /// <summary>Per-user services carry a session number at the end ("…_5a3c1"), which says nothing.</summary>
    public static string WithoutSession(string name) => SessionSuffix().Replace(name, "");
}
