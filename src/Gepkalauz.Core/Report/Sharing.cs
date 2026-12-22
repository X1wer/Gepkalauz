// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text;
using Gepkalauz.Core.Localization;

namespace Gepkalauz.Core.Report;

public enum ShareScope { Summary, Details, Everything }

/// <summary>
/// What may leave the window. Copying, saving and printing all start from <see cref="Prepare"/>, so personal lines
/// (computer and user name, network addresses, names given to phones and headsets) are taken out in one place.
/// </summary>
public static class Sharing
{
    /// <param name="scope">Summary: the large lines. Details: also the details. Everything: also the long lists.</param>
    public static IReadOnlyList<InfoSection> Prepare(IEnumerable<InfoSection> sections, ShareScope scope) =>
        sections.Where(s => !s.IsLoading).Select(s => s with
        {
            Headlines = s.Headlines.Where(h => h.SharedMain is not null).Select(h => h with { Main = h.SharedMain! }).ToList(),
            Statuses = s.Statuses.Where(l => l.Shared is not null).Select(l => l with { Text = l.Shared! }).ToList(),
            Groups = scope == ShareScope.Summary
                ? []
                : s.Groups.Where(g => !g.IsPrivate && (scope == ShareScope.Everything || !g.IsLong))
                    .Select(g => g with { Rows = g.Rows.Where(r => r.Shared is not null).Select(r => r with { Value = r.Shared! }).ToList() })
                    .Where(g => g.Rows.Count > 0).ToList(),
        }).Where(s => s.Headlines.Count + s.Bars.Count + s.Statuses.Count + s.Groups.Count > 0).ToList();

    /// <summary>The report as plain text with Windows line ends.</summary>
    public static string ToText(IReadOnlyList<InfoSection> prepared, Texts t, DateTime now)
    {
        var b = new StringBuilder();
        void Line(string s = "") => b.Append(s).Append("\r\n");
        Line(t.F("Report_Title", t.DateAndTime(now)));
        Line(t["Report_Privacy"]);
        foreach (var s in prepared)
        {
            Line();
            Line(s.Title.ToUpper(t.Culture));
            foreach (var h in s.Headlines)
            {
                Line("  " + h.Main);
                if (h.Sub is not null)
                {
                    Line("    " + h.Sub);
                }
            }
            foreach (var bar in s.Bars)
            {
                Line($"  {bar.Title} {bar.Text}");
            }
            foreach (var status in s.Statuses)
            {
                Line((status.Level is StatusLevel.Warning or StatusLevel.Bad ? "  ! " : "  ") + status.Text);
            }
            foreach (var g in s.Groups)
            {
                Line();
                Line("  " + g.Title);
                foreach (var r in g.Rows)
                {
                    Line("    " + (r.Label.Length == 0 ? "- " + r.Value : $"{r.Label}: {r.Value}"));
                }
            }
        }
        return b.ToString();
    }
}
