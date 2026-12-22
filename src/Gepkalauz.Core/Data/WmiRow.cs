// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;

namespace Gepkalauz.Core.Data;

/// <summary>
/// One object read from Windows' management interface (WMI), as property names and values. The values arrive in the
/// scripting interface's types: 64-bit numbers as text, unsigned 32-bit numbers as signed ones, dates as DMTF text.
/// </summary>
public sealed class WmiRow(IReadOnlyDictionary<string, object?> values)
{
    public object? this[string name] => values.TryGetValue(name, out var v) ? v : null;

    /// <summary>The text without surrounding and doubled spaces; null when empty.</summary>
    public string? Text(string name) => Clean(this[name] as string);

    internal static string? Clean(string? s)
    {
        if (s is null)
        {
            return null;
        }
        var cleaned = string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim('\0', ' ');
        return cleaned.Length == 0 ? null : cleaned;
    }

    public long? Number(string name) => ToLong(this[name]);

    private static long? ToLong(object? value) => value switch
    {
        null or DBNull => null,
        int i => i < 0 ? unchecked((uint)i) : i,
        short s => s < 0 ? unchecked((ushort)s) : s,
        string t => long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) ? l : null,
        ulong u => u > long.MaxValue ? null : (long)u,
        double d => (long)d,
        decimal m => (long)m,
        bool b => b ? 1 : 0,
        char c => c,
        IConvertible c => c.ToInt64(CultureInfo.InvariantCulture),
        _ => null,
    };

    public bool? Flag(string name) => this[name] switch
    {
        bool b => b,
        null or DBNull => null,
        var v => ToLong(v) is { } n ? n != 0 : null,
    };

    public IReadOnlyList<long> Numbers(string name) =>
        this[name] is Array a ? a.Cast<object?>().Select(ToLong).Where(n => n is not null).Select(n => n!.Value).ToList() : [];

    /// <summary>Text stored as an array of character codes (monitor names).</summary>
    public string? CodedText(string name)
    {
        var chars = Numbers(name).TakeWhile(n => n != 0).Select(n => (char)n).ToArray();
        return Clean(new string(chars));
    }

    /// <summary>A DMTF date ("20261222103648.500000+060") as local time.</summary>
    public DateTime? Date(string name) => ParseDate(this[name] as string);

    internal static DateTime? ParseDate(string? s)
    {
        if (s is null || s.Length < 14
            || !DateTime.TryParseExact(s[..14], "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
        {
            return null;
        }
        if (s.Length >= 25 && s[21] is '+' or '-' && int.TryParse(s.AsSpan(22, 3), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes))
        {
            var offset = TimeSpan.FromMinutes(s[21] == '-' ? -minutes : minutes);
            return new DateTimeOffset(t, offset).LocalDateTime;
        }
        return t;
    }
}

public interface IWmi
{
    /// <summary>Reads the named properties of every object of a class. Throws when Windows refuses.</summary>
    IReadOnlyList<WmiRow> Query(string scope, string className, string[] properties, string? where = null);
}

/// <summary>
/// What the program never asks Windows for: serial numbers, product keys and other identifiers of the computer. Every
/// WMI query goes through this check, so such data cannot get into the program at all.
/// </summary>
public static class PrivacyGuard
{
    private static readonly string[] Forbidden =
    [
        "serial", "identifyingnumber", "uuid", "productkey", "partialproductkey", "productid", "assettag", "processorid",
        "uniqueid", "objectid", "macaddress", "permanentaddress", "networkaddress", "registereduser", "username", "guid_id",
    ];

    public static bool IsForbidden(string property) =>
        Forbidden.Any(f => property.Contains(f, StringComparison.OrdinalIgnoreCase));

    public static void Check(string[] properties)
    {
        if (properties.Length == 0)
        {
            throw new ArgumentException("the properties must be named one by one", nameof(properties));
        }
        if (Array.Find(properties, IsForbidden) is { } bad)
        {
            throw new InvalidOperationException($"'{bad}' must not be read");
        }
    }
}
