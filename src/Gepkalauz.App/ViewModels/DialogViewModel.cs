// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows.Input;

namespace Gepkalauz.App.ViewModels;

/// <summary>One answer to a question (a big button).</summary>
public sealed record DialogChoice(string Text, ICommand Command);

/// <summary>A question or message inside the window (no separate Windows dialog box) with big buttons.</summary>
public sealed class DialogViewModel : ObservableObject
{
    private readonly TaskCompletionSource<int> _done = new();

    public DialogViewModel(string title, string text, IReadOnlyList<string> choices, string closeText)
    {
        Title = title;
        Text = text;
        CloseText = closeText;
        CloseCommand = new RelayCommand(() => _done.TrySetResult(-1));
        Choices = choices.Select((c, i) => new DialogChoice(c, new RelayCommand(() => _done.TrySetResult(i)))).ToList();
    }

    public string Title { get; }

    public string Text { get; }

    public IReadOnlyList<DialogChoice> Choices { get; }

    public string CloseText { get; }

    public ICommand CloseCommand { get; }

    /// <summary>The number of the chosen answer, or -1 when the question was closed.</summary>
    public Task<int> Answer => _done.Task;
}
