// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Windows;
using Gepkalauz.App.Localization;
using Gepkalauz.App.ViewModels;
using Gepkalauz.App.Views;
using Gepkalauz.Core.Platform;
using Gepkalauz.Core.Settings;

namespace Gepkalauz.App;

/// <summary>
/// Start-up. Command line: <c>--data-dir &lt;folder&gt;</c> for tests (settings and saved files stay in that folder, and the
/// clipboard is left alone) and, with it, <c>--ui-test</c>. Only one window runs at a time: a second start brings the
/// first one forward.
/// </summary>
public partial class App : Application
{
    private static AppPaths? _paths;

    private Mutex? _instance;
    private MainViewModel? _main;
    private CancellationTokenSource? _pipe;

    private static string InstanceName(AppPaths paths)
    {
        var user = WindowsIdentity.GetCurrent().User?.Value ?? "user";
        // A test copy runs beside the user's own copy without disturbing it.
        var tag = paths.IsTestMode ? "-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(paths.DataDir.ToLowerInvariant())))[..12] : "";
        return "Gepkalauz-" + user + tag;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, ex) =>
        {
            ReportUnexpected(ex.Exception);
            ex.Handled = true;
        };
        var dataDir = Array.IndexOf(e.Args, "--data-dir") is >= 0 and var i && i + 1 < e.Args.Length ? e.Args[i + 1] : null;
        _paths = AppPaths.Default(dataDir);

        _instance = new Mutex(true, InstanceName(_paths), out var first);
        if (!first)
        {
            _instance.Dispose();
            _instance = null;
            CallRunningInstance(_paths);
            Shutdown();
            return;
        }

        var settings = new SettingsStore(_paths.DataDir);
        Loc.Instance.SetLanguage(settings.Current.Language);
        Appearance.ApplyTheme(settings.Current.Theme);
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(() => Appearance.ApplyTheme(settings.Current.Theme));
        settings.Changed += (_, _) => Appearance.ApplyTheme(settings.Current.Theme);

        _main = new MainViewModel(_paths, settings);
        var window = new MainWindow(_main);
        MainWindow = window;
        // Automated window tests start the window behind all others, so it neither takes the keyboard from the user nor
        // covers what they are working on.
        var background = Environment.GetEnvironmentVariable("GEPKALAUZ_NO_ACTIVATE") == "1"
            || Environment.GetEnvironmentVariable("REPOSHELF_WINDOWS_NO_ACTIVATE") == "1";
        window.ShowActivated = !background;
        if (background)
        {
            window.SourceInitialized += (_, _) => Views.MainWindow.SendToBottom(window);
        }
        window.Show();
        if (_paths.IsTestMode && e.Args.Contains("--ui-test"))
        {
            var test = new UiTest(_main, window);
            window.ContentRendered += async (_, _) => Shutdown(await test.RunAsync());
            return;
        }
        ListenForSecondStart(_paths);
        _ = ReadAtStartAsync(_main);
    }

    private static async Task ReadAtStartAsync(MainViewModel main)
    {
        try
        {
            await main.ReadAsync();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            ReportUnexpected(e);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _pipe?.Cancel();
        _instance?.Dispose();
        base.OnExit(e);
    }

    private static void CallRunningInstance(AppPaths paths)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", InstanceName(paths), PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(3000);
            client.WriteByte(1);
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
        {
        }
    }

    private void ListenForSecondStart(AppPaths paths)
    {
        _pipe = new CancellationTokenSource();
        var ct = _pipe.Token;
        var name = InstanceName(paths);
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync(ct);
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (MainWindow is { ShowActivated: true } w)
                        {
                            if (w.WindowState == WindowState.Minimized)
                            {
                                w.WindowState = WindowState.Normal;
                            }
                            w.Activate();
                        }
                    });
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (IOException)
                {
                    await Task.Delay(500, CancellationToken.None);
                }
            }
        }, ct);
    }

    /// <summary>Unexpected errors are written to the log and shown briefly; the app keeps running.</summary>
    public static void ReportUnexpected(Exception e)
    {
        Log(e.ToString());
        if (Current is App { _main: { } main })
        {
            main.ShowToast(Loc.Get("Error_Unexpected"));
        }
    }

    public static void Log(string text)
    {
        if (_paths is null)
        {
            return;
        }
        try
        {
            Directory.CreateDirectory(_paths.LogsDir);
            var log = Path.Combine(_paths.LogsDir, "errors.log");
            if (File.Exists(log) && new FileInfo(log).Length > 1_000_000)
            {
                File.Move(log, log + ".old", overwrite: true);
            }
            File.AppendAllText(log, $"{DateTimeOffset.Now:O} {text}\n\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
