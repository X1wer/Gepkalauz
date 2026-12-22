// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using Gepkalauz.App.Localization;
using Gepkalauz.Core.Data;
using Gepkalauz.Core.Report;

namespace Gepkalauz.App.ViewModels;

/// <summary>One card on the page. It stays the same object when its content changes, so what the user opened stays open.</summary>
public sealed class SectionViewModel(InfoSection section) : ObservableObject
{
    private InfoSection _section = section;
    private IReadOnlyList<GroupViewModel>? _groups;
    private bool _isExpanded;

    public SectionKind Kind => _section.Kind;

    public InfoSection Section
    {
        get => _section;
        set
        {
            var open = _groups?.Select(g => g.IsOpen).ToList();
            _section = value;
            _groups = null;
            if (open is not null && open.Count == value.Groups.Count)
            {
                for (var i = 0; i < open.Count; i++)
                {
                    AllGroups[i].IsOpen = open[i];
                }
            }
            RaiseAll();
        }
    }

    public string Title => _section.Title;

    public bool IsLoading => _section.IsLoading;

    public IReadOnlyList<Headline> Headlines => _section.Headlines;

    public IReadOnlyList<UsageBar> Bars => _section.Bars;

    public IReadOnlyList<StatusLine> Statuses => _section.Statuses;

    public bool HasDetails => _section.Groups.Count > 0;

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (Set(ref _isExpanded, value))
            {
                Raise(nameof(Groups));
                Raise(nameof(DetailsText));
                Raise(nameof(DetailsName));
            }
        }
    }

    public string DetailsText => Loc.Get(IsExpanded ? "Common_Less" : "Common_Details");

    /// <summary>For screen readers: which card this button belongs to.</summary>
    public string DetailsName => $"{Title}: {DetailsText}";

    private IReadOnlyList<GroupViewModel> AllGroups => _groups ??= _section.Groups.Select(g => new GroupViewModel(g)).ToList();

    /// <summary>The details; empty while the card is closed, so nothing is drawn needlessly.</summary>
    public IReadOnlyList<GroupViewModel> Groups => IsExpanded ? AllGroups : [];
}

/// <summary>Details under one title. Long lists have their own button to open them.</summary>
public sealed class GroupViewModel(InfoGroup group) : ObservableObject
{
    private bool _isOpen = !group.IsLong;

    public string Title => group.Title;

    public string? Note => group.Note;

    public bool IsLong => group.IsLong;

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (Set(ref _isOpen, value))
            {
                Raise(nameof(Rows));
            }
        }
    }

    public IReadOnlyList<InfoRow> Rows => IsOpen ? group.Rows : [];
}
