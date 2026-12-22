// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;

namespace Gepkalauz.Core.Platform;

/// <summary>
/// Where the app keeps its things. Normally: settings in %LOCALAPPDATA%\Gepkalauz, saved texts in Downloads › Gépkalauz.
/// In test mode (<c>--data-dir</c>) everything stays in that folder.
/// </summary>
public sealed class AppPaths
{
    public const string FolderName = "Gépkalauz";

    private AppPaths(string dataDir, string downloads, bool testMode)
    {
        DataDir = dataDir;
        Downloads = downloads;
        IsTestMode = testMode;
    }

    public string DataDir { get; }

    public string Downloads { get; }

    public string OutputDir => Path.Combine(Downloads, FolderName);

    /// <summary>Started with <c>--data-dir</c>: nothing outside that folder is touched (not even the clipboard).</summary>
    public bool IsTestMode { get; }

    public string LogsDir => Path.Combine(DataDir, "logs");

    public static AppPaths Default(string? dataDirOverride)
    {
        if (!string.IsNullOrEmpty(dataDirOverride))
        {
            var root = Path.GetFullPath(dataDirOverride);
            return new AppPaths(root, Path.Combine(root, "Downloads"), testMode: true);
        }
        return new AppPaths(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gepkalauz"), DownloadsFolder(), testMode: false);
    }

    /// <summary>The user's Downloads folder, wherever they moved it.</summary>
    private static string DownloadsFolder()
    {
        var downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        return SHGetKnownFolderPath(downloads, 0, IntPtr.Zero, out var path) == 0 && !string.IsNullOrEmpty(path)
            ? path
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token,
        [MarshalAs(UnmanagedType.LPWStr)] out string path);

    /// <summary>A file name that does not exist yet in the folder: "name.txt", "name (2).txt"…</summary>
    public static string FreeName(string folder, string name, string extension)
    {
        var safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c));
        var path = Path.Combine(folder, safe + extension);
        for (var i = 2; File.Exists(path); i++)
        {
            path = Path.Combine(folder, $"{safe} ({i}){extension}");
        }
        return path;
    }
}
