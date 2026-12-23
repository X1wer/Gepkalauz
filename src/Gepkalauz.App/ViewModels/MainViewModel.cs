// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Input;
using Gepkalauz.App.Localization;
using Gepkalauz.Core.Data;
using Gepkalauz.Core.Native;
using Gepkalauz.Core.Platform;
using Gepkalauz.Core.Report;
using Gepkalauz.Core.Settings;

namespace Gepkalauz.App.ViewModels;

/// <summary>The page with the cards.</summary>
public sealed class HomeViewModel(MainViewModel main)
{
    public MainViewModel Main { get; } = main;
}

public sealed class MainViewModel : ObservableObject
{
    /// <summary>A part that takes longer than this is given up: the rest of the page must not wait for it forever.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly HomeViewModel _home;
    private readonly SystemData _data = new();
    private object _content;
    private DialogViewModel? _dialog;
    private string? _toast;
    private int _toastNumber;
    private bool _isReading;
    private DateTime _readAt = DateTime.Now;

    public MainViewModel(AppPaths paths, SettingsStore settings)
    {
        Paths = paths;
        SettingsStore = settings;
        _home = new HomeViewModel(this);
        _content = _home;
        CopyCommand = new AsyncCommand(CopyAsync, () => CanShare);
        SaveCommand = new AsyncCommand(SaveAsync, () => CanShare);
        PrintCommand = new AsyncCommand(PrintAsync, () => CanShare);
        RefreshCommand = new AsyncCommand(ReadAsync, () => !IsReading && IsHome && !HasDialog);
        ToggleAllCommand = new RelayCommand(() => AllOpen = !AllOpen);
        SettingsCommand = new RelayCommand(() => Show(new SettingsViewModel(this)));
        AboutCommand = new RelayCommand(() => Show(new AboutViewModel()));
        BackCommand = new RelayCommand(Back, () => HasDialog || CanGoBack);
        Loc.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Loc.Texts))
            {
                Rebuild();
                RaiseAll();
            }
        };
        Rebuild();
    }

    public AppPaths Paths { get; }

    public SettingsStore SettingsStore { get; }

    public ObservableCollection<SectionViewModel> Sections { get; } = [];

    /// <summary>The window moves the keyboard to the first button of a new page.</summary>
    public Action? FocusContent { get; set; }

    /// <summary>Shows the print window and prints; false when the user closed it. Set by the window.</summary>
    public Func<IReadOnlyList<InfoSection>, DateTime, bool>? Print { get; set; }

    // ----- Pages -----

    public object Content
    {
        get => _content;
        private set
        {
            if (Set(ref _content, value))
            {
                Raise(nameof(IsHome));
                Raise(nameof(CanGoBack));
                Raise(nameof(Title));
                FocusContent?.Invoke();
            }
        }
    }

    public bool IsHome => Content is HomeViewModel;

    public bool CanGoBack => !IsHome;

    public string Title => Loc.Get(Content switch { SettingsViewModel => "Common_Settings", AboutViewModel => "Common_About", _ => "App_Name" });

    public void Show(object page) => Content = page;

    public void Back()
    {
        if (Dialog is { } d)
        {
            d.CloseCommand.Execute(null);
        }
        else if (Content is AboutViewModel)
        {
            Show(new SettingsViewModel(this));
        }
        else
        {
            Show(_home);
        }
    }

    // ----- Reading -----

    public bool IsReading
    {
        get => _isReading;
        private set => Set(ref _isReading, value);
    }

    /// <summary>What could not be read, for the log.</summary>
    public IReadOnlyList<string> Problems { get; private set; } = [];

    /// <summary>How many seconds each part took (for the window test).</summary>
    public Dictionary<string, double> Timings { get; } = [];

    public async Task ReadAsync()
    {
        if (IsReading)
        {
            return;
        }
        IsReading = true;
        try
        {
            var reader = new SystemReader(new Wmi(), new Machine());
            _data.Failed.Clear();
            _readAt = DateTime.Now;
            var late = new List<string>();
            // The long lists are slow and use the same Windows services, so they wait until every card has its content.
            await Task.WhenAll(Loader.All.Where(l => l.IsMain).Select(l => ReadPartAsync(l, reader, late)));
            await Task.WhenAll(Loader.All.Where(l => !l.IsMain).Select(l => ReadPartAsync(l, reader, late)));
            Problems = [.. reader.Problems, .. late];
            if (Problems.Count > 0)
            {
                App.Log(string.Join(Environment.NewLine, Problems));
            }
        }
        finally
        {
            IsReading = false;
        }
    }

    private async Task ReadPartAsync(Loader loader, SystemReader reader, List<string> late)
    {
        // Own threads: Windows' answers can take seconds, and the small thread pool of an old computer would queue them.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var read = Task.Factory.StartNew(() => loader.Read(reader), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try
        {
            (await read.WaitAsync(Patience))(_data);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            late.Add($"{loader.Name}: {e.GetType().Name} {e.Message}");
            if (loader.IsMain)
            {
                _data.Failed.Add(loader.Section);
            }
        }
        Timings[loader.Name] = clock.Elapsed.TotalSeconds;
        Rebuild(loader.Section);
        if (loader.Section is SectionKind.Storage)
        {
            // Which disks have a temperature is known from now on.
            await WatchHeatAsync();
        }
        if (loader.Section is SectionKind.Storage or SectionKind.Battery)
        {
            // Their wear is on the card of the temperatures too.
            Rebuild(SectionKind.Health);
        }
    }

    // ----- Temperatures -----

    private readonly HeatWatch _heat = new(new Machine());
    private bool _isWatching;
    private string? _heatProblem;

    /// <summary>
    /// Reads the temperatures again and shows them when they have changed. The window calls it every few seconds; when
    /// the last reading has not finished yet, it does nothing.
    /// </summary>
    public async Task WatchHeatAsync()
    {
        if (_isWatching)
        {
            return;
        }
        _isWatching = true;
        try
        {
            var disks = _data.Storage?.Disks ?? [];
            var heat = await Task.Run(() => _heat.Read(disks, DateTime.UtcNow));
            if (_heat.Problem is { } problem && problem != _heatProblem)
            {
                _heatProblem = problem;
                App.Log(problem);
            }
            if (_data.Heat is null || !_data.Heat.SequenceEqual(heat))
            {
                _data.Heat = heat;
                Rebuild(SectionKind.Health);
            }
        }
        finally
        {
            _isWatching = false;
        }
    }

    private ReportBuilder Builder => new(Loc.Instance.Texts, _data, _readAt);

    private void Rebuild(SectionKind? only = null)
    {
        var builder = Builder;
        var place = 0;
        foreach (var kind in ReportBuilder.Order)
        {
            var existing = Sections.FirstOrDefault(s => s.Kind == kind);
            var section = only is null || only == kind ? builder.Section(kind) : existing?.Section;
            if (section is null)
            {
                if (existing is not null)
                {
                    Sections.Remove(existing);
                }
                continue;
            }
            if (existing is null)
            {
                Sections.Insert(place, new SectionViewModel(section) { IsExpanded = AllOpen });
            }
            else if (!ReferenceEquals(existing.Section, section))
            {
                existing.Section = section;
            }
            place++;
        }
    }

    // ----- Details -----

    private bool _allOpen;

    public bool AllOpen
    {
        get => _allOpen;
        set
        {
            if (Set(ref _allOpen, value))
            {
                foreach (var s in Sections)
                {
                    s.IsExpanded = value;
                }
                Raise(nameof(ToggleAllText));
            }
        }
    }

    public string ToggleAllText => Loc.Get(AllOpen ? "Main_CloseAll" : "Main_OpenAll");

    // ----- Copy, save, print -----

    private bool CanShare => !IsReading && IsHome && !HasDialog;

    private async Task<IReadOnlyList<InfoSection>?> AskWhatAsync(string titleKey, params ShareScope[] scopes)
    {
        var answer = await AskAsync(Loc.Get(titleKey), Loc.Get("Share_Text"), scopes.Select(s => Loc.Get("Share_" + s)).ToList(), Loc.Get("Common_Cancel"));
        return answer < 0 ? null : Sharing.Prepare(Builder.Build(), scopes[answer]);
    }

    private string AsText(IReadOnlyList<InfoSection> prepared) => Sharing.ToText(prepared, Loc.Instance.Texts, _readAt);

    public async Task CopyAsync()
    {
        if (await AskWhatAsync("Share_CopyTitle", ShareScope.Summary, ShareScope.Details, ShareScope.Everything) is not { } prepared)
        {
            return;
        }
        ShowToast(Loc.Get(await SetClipboardAsync(AsText(prepared)) ? "Copy_Done" : "Copy_Failed"));
    }

    private async Task<bool> SetClipboardAsync(string text)
    {
        if (Paths.IsTestMode)
        {
            // Tests must not replace what the user has on the clipboard.
            Directory.CreateDirectory(Paths.DataDir);
            await File.WriteAllTextAsync(Path.Combine(Paths.DataDir, "clipboard.txt"), text);
            return true;
        }
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetDataObject(text, copy: true);
                return true;
            }
            catch (ExternalException)
            {
                // Another program has the clipboard open; it is usually free again in a moment.
                await Task.Delay(100);
            }
        }
        return false;
    }

    public async Task SaveAsync()
    {
        if (await AskWhatAsync("Share_SaveTitle", ShareScope.Summary, ShareScope.Details, ShareScope.Everything) is not { } prepared)
        {
            return;
        }
        var name = Loc.F("Report_File", _readAt.ToString("yyyy-MM-dd"));
        var folder = Paths.OutputDir;
        string path;
        if (SettingsStore.Current.AskWhereToSave && !Paths.IsTestMode)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = name,
                DefaultExt = ".txt",
                Filter = Loc.Get("Save_Filter") + " (*.txt)|*.txt",
                InitialDirectory = Directory.Exists(folder) ? folder : Paths.Downloads,
            };
            if (dialog.ShowDialog() != true)
            {
                return;
            }
            path = dialog.FileName;
        }
        else
        {
            path = AppPaths.FreeName(folder, name, ".txt");
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // With a byte order mark, so every text editor shows the accented letters correctly.
            await File.WriteAllTextAsync(path, AsText(prepared), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Log(e.ToString());
            ShowToast(Loc.F("Save_Failed", FriendlyFolder(Path.GetDirectoryName(path)!)));
            return;
        }
        LastSaved = path;
        var answer = await AskAsync(Loc.Get("Save_Done"), Loc.F("Save_DoneText", Path.GetFileName(path), FriendlyFolder(Path.GetDirectoryName(path)!)),
            [Loc.Get("Save_Open"), Loc.Get("Save_Show")], Loc.Get("Common_Ok"));
        if (answer == 0 && !Shell.Open(path))
        {
            ShowToast(Loc.Get("Error_CannotOpen"));
        }
        else if (answer == 1)
        {
            Shell.ShowInFolder(path);
        }
    }

    public string? LastSaved { get; private set; }

    /// <summary>"Downloads › Gépkalauz" instead of a long path when it is there.</summary>
    public string FriendlyFolder(string folder)
    {
        var root = Path.GetFullPath(Paths.Downloads).TrimEnd('\\');
        var full = Path.GetFullPath(folder).TrimEnd('\\');
        if (!(full + "\\").StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
        {
            return full;
        }
        return string.Join(" › ", full[root.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries).Prepend(Loc.Get("Save_Downloads")));
    }

    public async Task PrintAsync()
    {
        if (await AskWhatAsync("Share_PrintTitle", ShareScope.Summary, ShareScope.Details) is not { } prepared || Print is null)
        {
            return;
        }
        try
        {
            if (Print(prepared, _readAt))
            {
                ShowToast(Loc.Get("Print_Done"));
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            App.Log(e.ToString());
            ShowToast(Loc.Get("Print_Failed"));
        }
    }

    // ----- Messages -----

    public DialogViewModel? Dialog
    {
        get => _dialog;
        private set
        {
            if (Set(ref _dialog, value))
            {
                Raise(nameof(HasDialog));
            }
        }
    }

    public bool HasDialog => Dialog is not null;

    private async Task<int> AskAsync(string title, string text, IReadOnlyList<string> choices, string closeText)
    {
        var dialog = new DialogViewModel(title, text, choices, closeText);
        Dialog = dialog;
        try
        {
            return await dialog.Answer;
        }
        finally
        {
            Dialog = null;
            FocusContent?.Invoke();
        }
    }

    public string? Toast
    {
        get => _toast;
        private set => Set(ref _toast, value);
    }

    public async void ShowToast(string text)
    {
        var number = ++_toastNumber;
        Toast = text;
        await Task.Delay(TimeSpan.FromSeconds(6));
        if (number == _toastNumber)
        {
            Toast = null;
        }
    }

    public ICommand CopyCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand PrintCommand { get; }

    public ICommand RefreshCommand { get; }

    public ICommand ToggleAllCommand { get; }

    public ICommand SettingsCommand { get; }

    public ICommand AboutCommand { get; }

    public ICommand BackCommand { get; }
}
