// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using Gepkalauz.Core.Data;

namespace Gepkalauz.Core.Report;

/// <summary>
/// A line of details. <see cref="Shared"/> is what may leave the window (copied, saved, printed): null for lines that
/// tell who or where the user is.
/// </summary>
public sealed record InfoRow(string Label, string Value)
{
    public string? Shared { get; init; } = Value;

    public static InfoRow Private(string label, string value) => new(label, value) { Shared = null };
}

/// <summary>Lines under one title. A long list is closed until the user opens it.</summary>
public sealed record InfoGroup(string Title, IReadOnlyList<InfoRow> Rows)
{
    public bool IsLong { get; init; }

    public string? Note { get; init; }

    /// <summary>Only on the screen; never copied, saved or printed.</summary>
    public bool IsPrivate { get; init; }
}

public enum StatusLevel { Good, Info, Warning, Bad }

public sealed record StatusLine(StatusLevel Level, string Text)
{
    public string? Shared { get; init; } = Text;
}

/// <summary>The most important line of a section in large letters, with an explanation under it.</summary>
public sealed record Headline(string Main, string? Sub = null)
{
    public string? SharedMain { get; init; } = Main;
}

/// <summary>How full something is.</summary>
public sealed record UsageBar(string Title, string Text, double Used, bool IsLow);

public sealed record InfoSection(SectionKind Kind, string Title)
{
    public bool IsLoading { get; init; }

    public IReadOnlyList<Headline> Headlines { get; init; } = [];

    public IReadOnlyList<UsageBar> Bars { get; init; } = [];

    public IReadOnlyList<StatusLine> Statuses { get; init; } = [];

    public IReadOnlyList<InfoGroup> Groups { get; init; } = [];
}
