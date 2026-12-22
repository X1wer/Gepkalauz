// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using Gepkalauz.Core.Platform;
using Gepkalauz.Core.Settings;

namespace Gepkalauz.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("gepkalauz-test-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void SettingsAreKept()
    {
        new SettingsStore(_dir).Update(s =>
        {
            s.TextScale = 1.6;
            s.Theme = ThemeChoice.Dark;
            s.Language = "hu";
        });
        var again = new SettingsStore(_dir).Current;
        Assert.Equal((1.6, ThemeChoice.Dark, "hu"), (again.TextScale, again.Theme, again.Language));
    }

    [Fact]
    public void DamagedSettingsAreReplacedByTheDefaults()
    {
        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{ broken");
        Assert.Equal(1.0, new SettingsStore(_dir).Current.ClampedTextScale);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{ \"textScale\": 99 }");
        Assert.Equal(AppSettings.MaxTextScale, new SettingsStore(_dir).Current.ClampedTextScale);
    }

    [Fact]
    public void TestModeStaysInItsFolder()
    {
        var paths = AppPaths.Default(_dir);
        Assert.True(paths.IsTestMode);
        Assert.StartsWith(_dir, paths.OutputDir);
        Assert.False(AppPaths.Default(null).IsTestMode);
    }

    [Fact]
    public void SavedFilesDoNotReplaceEachOther()
    {
        var first = AppPaths.FreeName(_dir, "Gép: 1", ".txt");
        Assert.Equal("Gép- 1.txt", Path.GetFileName(first));
        File.WriteAllText(first, "");
        Assert.Equal("Gép- 1 (2).txt", Path.GetFileName(AppPaths.FreeName(_dir, "Gép: 1", ".txt")));
    }
}
