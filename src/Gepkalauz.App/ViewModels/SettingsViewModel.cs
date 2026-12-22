// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Reflection;
using System.Windows.Input;
using Gepkalauz.App.Localization;
using Gepkalauz.Core.Settings;

namespace Gepkalauz.App.ViewModels;

/// <summary>Opening files and folders with Windows.</summary>
public static class Shell
{
    public static bool Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return false;
        }
    }

    /// <summary>Opens File Explorer with the file selected.</summary>
    public static void ShowInFolder(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false })?.Dispose();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }
}

/// <summary>The settings page: every change applies at once.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        SmallerCommand = new RelayCommand(() => TextPercent -= 10, () => TextPercent > (int)Math.Round(AppSettings.MinTextScale * 100));
        LargerCommand = new RelayCommand(() => TextPercent += 10, () => TextPercent < (int)Math.Round(AppSettings.MaxTextScale * 100));
        ResetTextCommand = new RelayCommand(() => TextPercent = 100, () => TextPercent != 100);
        AboutCommand = main.AboutCommand;
    }

    private AppSettings S => _main.SettingsStore.Current;

    private void Change(Action<AppSettings> change, string name)
    {
        _main.SettingsStore.Update(change);
        Raise(name);
    }

    public int TextPercent
    {
        get => (int)Math.Round(S.ClampedTextScale * 100);
        set
        {
            var v = Math.Clamp(value, (int)Math.Round(AppSettings.MinTextScale * 100), (int)Math.Round(AppSettings.MaxTextScale * 100));
            Change(s => s.TextScale = v / 100.0, nameof(TextPercent));
            Raise(nameof(TextPercentText));
        }
    }

    public string TextPercentText => Loc.F("Settings_TextSizeValue", TextPercent);

    public TextWeight Weight
    {
        get => S.TextWeight;
        set => Change(s => s.TextWeight = value, nameof(Weight));
    }

    public IconSize IconSize
    {
        get => S.IconSize;
        set => Change(s => s.IconSize = value, nameof(IconSize));
    }

    public ThemeChoice Theme
    {
        get => S.Theme;
        set => Change(s => s.Theme = value, nameof(Theme));
    }

    public string Language
    {
        get => S.Language;
        set
        {
            Change(s => s.Language = value, nameof(Language));
            Loc.Instance.SetLanguage(value);
            RaiseAll();
        }
    }

    public bool AskWhere
    {
        get => S.AskWhereToSave;
        set
        {
            Change(s => s.AskWhereToSave = value, nameof(AskWhere));
            Raise(nameof(SavingText));
        }
    }

    public string SavingText => AskWhere ? Loc.Get("Settings_AskWhereOn") : Loc.F("Settings_AskWhereOff", _main.FriendlyFolder(_main.Paths.OutputDir));

    public ICommand SmallerCommand { get; }

    public ICommand LargerCommand { get; }

    public ICommand ResetTextCommand { get; }

    public ICommand AboutCommand { get; }
}

/// <summary>Version, privacy, licences.</summary>
public sealed class AboutViewModel : ObservableObject
{
    private string? _shownText;

    public AboutViewModel()
    {
        ShowLicensesCommand = new RelayCommand(() => ShownText = ShownText == Notices ? null : Notices);
        ShowGplCommand = new RelayCommand(() => ShownText = ShownText == Gpl ? null : Gpl);
    }

    public string Version => Loc.F("About_Version",
        typeof(AboutViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]);

    public ICommand ShowLicensesCommand { get; }

    public ICommand ShowGplCommand { get; }

    /// <summary>The licence text that is open, if any.</summary>
    public string? ShownText
    {
        get => _shownText;
        private set => Set(ref _shownText, value);
    }

    private static string Notices => Resource("Gepkalauz.App.THIRD_PARTY_NOTICES.md");

    private static string Gpl => Resource("Gepkalauz.App.LICENSE");

    private static string Resource(string name)
    {
        using var stream = typeof(AboutViewModel).Assembly.GetManifestResourceStream(name);
        if (stream is null)
        {
            return "";
        }
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
