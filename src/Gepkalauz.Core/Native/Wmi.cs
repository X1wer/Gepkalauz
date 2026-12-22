// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
using Gepkalauz.Core.Data;

namespace Gepkalauz.Core.Native;

/// <summary>WMI through the scripting interface built into Windows (read only, this computer only).</summary>
public sealed class Wmi : IWmi
{
    private const int ReturnImmediately = 0x10;
    private const int Impersonate = 3;

    public IReadOnlyList<WmiRow> Query(string scope, string className, string[] properties, string? where = null)
    {
        PrivacyGuard.Check(properties);
        var type = Type.GetTypeFromProgID("WbemScripting.SWbemLocator") ?? throw new InvalidOperationException("WMI is not available");
        dynamic locator = Activator.CreateInstance(type) ?? throw new InvalidOperationException("WMI is not available");
        try
        {
            // Questions are asked in the user's own name.
            locator.Security_.ImpersonationLevel = Impersonate;
            dynamic services = locator.ConnectServer(".", scope);
            var query = $"SELECT {string.Join(",", properties)} FROM {className}" + (where is null ? "" : " WHERE " + where);
            // Not "forward only": .NET asks for the list's enumerator more than once, which such a list refuses.
            dynamic found = services.ExecQuery(query, "WQL", ReturnImmediately);
            var rows = new List<WmiRow>();
            foreach (var item in found)
            {
                var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var property in item.Properties_)
                {
                    values[(string)property.Name] = (object?)property.Value;
                }
                rows.Add(new WmiRow(values));
            }
            return rows;
        }
        finally
        {
            Marshal.FinalReleaseComObject(locator);
        }
    }
}
