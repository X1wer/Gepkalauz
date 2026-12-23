// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Xps.Packaging;
using Gepkalauz.App.Localization;
using Gepkalauz.App.ViewModels;
using Gepkalauz.Core.Data;
using Gepkalauz.Core.Localization;
using Gepkalauz.Core.Report;
using Gepkalauz.Core.Settings;

namespace Gepkalauz.App;

/// <summary>
/// The automated window test: <c>--data-dir &lt;folder&gt; --ui-test</c> (with GEPKALAUZ_NO_ACTIVATE=1). The program reads this
/// computer's real data, walks through its pages in its real window, behind all other windows, tries copying (into a
/// file instead of the clipboard), saving and the pages of the printout, saves a picture of every step into
/// &lt;data-dir&gt;\ui-test, writes report.txt there and exits (exit code 0 = every check passed).
/// </summary>
public sealed class UiTest(MainViewModel main, Window window)
{
    private readonly List<string> _report = [];
    private int _failures;
    private int _shot;

    private string OutDir => Path.Combine(main.Paths.DataDir, "ui-test");

    public async Task<int> RunAsync()
    {
        Directory.CreateDirectory(OutDir);
        try
        {
            await StepsAsync();
        }
        catch (Exception e)
        {
            Check(false, "crash: " + e);
        }
        _report.Add(_failures == 0 ? "RESULT: all checks passed" : $"RESULT: {_failures} check(s) failed");
        File.WriteAllLines(Path.Combine(OutDir, "report.txt"), _report);
        return _failures == 0 ? 0 : 1;
    }

    private void Check(bool ok, string what)
    {
        _report.Add((ok ? "ok   " : "FAIL ") + what);
        if (!ok)
        {
            _failures++;
        }
    }

    /// <summary>Lets WPF lay out and draw.</summary>
    private static async Task Settle(int ms = 200)
    {
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Task.Delay(ms);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }

    private static void SavePng(BitmapSource picture, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private async Task Shot(string name)
    {
        await Settle();
        // The window's own visual: the content with its zoom (text size setting) applied.
        var root = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var dpi = VisualTreeHelper.GetDpi(window);
        var area = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
        var bitmap = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(area.Width * dpi.DpiScaleX)), Math.Max(1, (int)Math.Ceiling(area.Height * dpi.DpiScaleY)),
            96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle((Brush)Application.Current.Resources["GkWindowBrush"], null, area);
            // Exactly the window's area: by default the brush would shrink the picture to fit in hidden parts that reach beyond it.
            dc.DrawRectangle(new VisualBrush(root) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area }, null, area);
        }
        bitmap.Render(visual);
        SavePng(bitmap, Path.Combine(OutDir, $"{++_shot:D2}-{name}.png"));
    }

    private static T? Find<T>(DependencyObject root, Func<T, bool>? match = null) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t && match?.Invoke(t) != false)
            {
                return t;
            }
            if (Find(child, match) is { } found)
            {
                return found;
            }
        }
        return null;
    }

    private ScrollViewer Page => Find<ScrollViewer>(window, s => s.Name == "HomeScroll") ?? throw new InvalidOperationException("no page");

    private SectionViewModel Card(SectionKind kind) => main.Sections.First(s => s.Kind == kind);

    /// <summary>Pictures of the whole page, one window height after the other.</summary>
    private async Task ShotPage(string name, int most = 20)
    {
        Page.ScrollToTop();
        await Settle(100);
        for (var i = 1; i <= most; i++)
        {
            await Shot($"{name}-{i}");
            if (Page.VerticalOffset >= Page.ScrollableHeight - 1)
            {
                break;
            }
            Page.ScrollToVerticalOffset(Page.VerticalOffset + Page.ViewportHeight - 60);
        }
        Page.ScrollToTop();
    }

    private async Task Answer(Task running, int choice)
    {
        for (var i = 0; i < 50 && main.Dialog is null; i++)
        {
            await Task.Delay(50);
        }
        if (main.Dialog is not { } d)
        {
            Check(false, "no question came up");
            return;
        }
        (choice < 0 ? d.CloseCommand : d.Choices[choice].Command).Execute(null);
        await Task.WhenAny(running, Task.Delay(1500));
    }

    private async Task StepsAsync()
    {
        main.SettingsStore.Update(s => { s.Theme = ThemeChoice.Light; s.Language = "hu"; });
        Loc.Instance.SetLanguage("hu");
        await Settle();
        Check(main.IsHome && main.Sections.Count >= 9 && main.Sections.All(s => s.IsLoading), "starts with the cards, all still loading");
        await Shot("loading");

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var reading = main.ReadAsync();
        Check(!main.CopyCommand.CanExecute(null), "copying waits until everything has been read");
        double? cards = null;
        while (!reading.IsCompleted)
        {
            await Task.Delay(50);
            if (cards is null && main.Sections.All(s => !s.IsLoading))
            {
                cards = clock.Elapsed.TotalSeconds;
            }
        }
        await reading;
        _report.Add($"     every card filled after {cards ?? clock.Elapsed.TotalSeconds:0.0} s, everything read after {clock.Elapsed.TotalSeconds:0.0} s");
        foreach (var p in main.Problems)
        {
            _report.Add("     not readable: " + p);
        }
        _report.Add("     seconds: " + string.Join(", ", main.Timings.OrderByDescending(t => t.Value).Select(t => $"{t.Key} {t.Value:0.0}")));
        var unreadable = Loc.Get("Common_Unreadable");
        foreach (var s in main.Sections)
        {
            Check(!s.IsLoading && s.Headlines.Count > 0 && s.Headlines.All(h => h.Main != unreadable) && s.HasDetails, $"{s.Title}: {string.Join(" | ", s.Headlines.Select(h => h.Main))}");
        }
        await ShotPage("summary");

        await CheckHeatAsync();

        // Every card opens.
        main.AllOpen = true;
        await Settle(400);
        Check(main.Sections.All(s => s.IsExpanded && s.Groups.Count > 0), "all details open");
        await ShotPage("details");
        main.AllOpen = false;

        // The long lists.
        var windows = Card(SectionKind.Windows);
        windows.IsExpanded = true;
        var lists = windows.Groups.Where(g => g.IsLong).ToList();
        Check(lists.Count == 5 && lists.All(g => g.Rows.Count == 0), "Windows: five long lists, closed at first");
        foreach (var g in lists)
        {
            g.IsOpen = true;
            await Settle(50);
            Check(g.Rows.Count > 0, $"opens: {g.Title}");
        }
        await main.ReadAsync();
        Check(windows.IsExpanded && windows.Groups.Where(g => g.IsLong).All(g => g.IsOpen), "what was open stays open after reading again");
        windows.IsExpanded = false;

        // Copy.
        var copy = main.CopyAsync();
        await Settle(100);
        await Shot("copy-question");
        await Answer(copy, 0);
        var clipboard = Path.Combine(main.Paths.DataDir, "clipboard.txt");
        var summary = File.Exists(clipboard) ? File.ReadAllText(clipboard) : "";
        Check(summary.Contains("PROCESSZOR") && !summary.Contains("Utasításkészletek"), "copies the main points");
        await Shot("copied");
        await Answer(main.CopyAsync(), 2);
        var everything = File.ReadAllText(clipboard);
        Check(everything.Length > summary.Length * 3 && everything.Contains("Szolgáltatások ("), "copies everything");
        CheckPrivate(everything);

        // A question can be closed.
        File.Delete(clipboard);
        await Answer(main.CopyAsync(), -1);
        Check(!File.Exists(clipboard) && !main.HasDialog, "closing the question copies nothing");

        // Save.
        var save = main.SaveAsync();
        await Answer(save, 1);
        await Settle(100);
        Check(main.LastSaved is not null && File.Exists(main.LastSaved) && main.LastSaved.StartsWith(main.Paths.DataDir, StringComparison.OrdinalIgnoreCase), "saves: " + Path.GetFileName(main.LastSaved));
        await Shot("saved");
        main.Dialog?.CloseCommand.Execute(null);
        await save;
        await Answer(main.SaveAsync(), 0);
        await Settle(100);
        Check(main.LastSaved!.EndsWith("(2).txt", StringComparison.Ordinal), "a second file on the same day gets its own name");
        main.Dialog?.CloseCommand.Execute(null);

        // Print: the real pages, but no print window (it would come to the front) and no paper.
        var t = Loc.Instance.Texts;
        var sections = main.Sections.Select(s => s.Section).ToList();
        foreach (var scope in new[] { ShareScope.Summary, ShareScope.Details })
        {
            var pages = PrintedReport.Paginate(Sharing.Prepare(sections, scope), t, DateTime.Now, PrintedReport.A4);
            Check(pages.PageCount is > 0 and < 15, $"printout ({scope}): {pages.PageCount} page(s)");
            for (var i = 0; i < Math.Min(2, pages.PageCount); i++)
            {
                using var page = pages.GetPage(i);
                var bitmap = new RenderTargetBitmap((int)page.Size.Width, (int)page.Size.Height, 96, 96, PixelFormats.Pbgra32);
                var white = new DrawingVisual();
                using (var dc = white.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(page.Size));
                }
                bitmap.Render(white);
                bitmap.Render(page.Visual);
                SavePng(bitmap, Path.Combine(OutDir, $"print-{scope}-{i + 1}.png"));
            }
            var xps = Path.Combine(OutDir, $"print-{scope}.xps");
            File.Delete(xps);
            using (var document = new XpsDocument(xps, FileAccess.ReadWrite))
            {
                XpsDocument.CreateXpsDocumentWriter(document).Write(pages);
            }
            Check(new FileInfo(xps).Length > 1000, $"printout ({scope}) in the form sent to printers");
        }
        _report.Add("     default printer: " + (PrintedReport.DefaultPrinter() is null ? "none" : "found"));

        // Other sizes, colours and language.
        foreach (var (percent, theme) in new[] { (70, ThemeChoice.Light), (160, ThemeChoice.Dark), (250, ThemeChoice.Light) })
        {
            main.SettingsStore.Update(s => { s.TextScale = percent / 100.0; s.Theme = theme; });
            await Settle();
            Card(SectionKind.Storage).IsExpanded = percent != 70;
            await ShotPage($"{percent}-{theme}", 4);
            Check(Page.ExtentWidth <= Page.ViewportWidth + 1, $"nothing is cut off at the side at {percent}%");
        }
        main.SettingsStore.Update(s => { s.TextScale = 1; s.Theme = ThemeChoice.Dark; });
        Card(SectionKind.Storage).IsExpanded = false;
        await Settle();
        await ShotPage("dark", 2);
        main.SettingsStore.Update(s => s.Theme = ThemeChoice.Light);

        main.SettingsCommand.Execute(null);
        await Settle();
        Check(main.Content is SettingsViewModel, "opens the settings");
        await Shot("settings");
        ((SettingsViewModel)main.Content).Language = "en";
        await Settle();
        Check(main.Title == "Settings" && Card(SectionKind.Memory).Title == "Memory", "switches to English");
        await Shot("settings-english");
        main.AboutCommand.Execute(null);
        await Settle();
        ((AboutViewModel)main.Content).ShowLicensesCommand.Execute(null);
        Check(((AboutViewModel)main.Content).ShownText?.Contains("WPF") == true, "shows the licences");
        await Shot("about");
        main.Back();
        main.Back();
        await Settle();
        Check(main.IsHome, "back to the cards");
        main.Sections.ToList().ForEach(s => s.IsExpanded = true);
        await Settle();
        await ShotPage("english", 3);
        var hungarian = Texts.For("hu");
        Check(!main.Sections.SelectMany(s => s.Section.Groups).Any(g => g.Title == hungarian["Windows_Protection"]), "no Hungarian titles are left in English");
    }

    /// <summary>The temperatures move by themselves, and what the user is looking at stays in its place meanwhile.</summary>
    private async Task CheckHeatAsync()
    {
        var card = Card(SectionKind.Health);
        card.IsExpanded = true;
        await Settle();
        await ShotPage("heat", 4);
        Page.ScrollToVerticalOffset(300);
        await Settle(100);
        var offset = Page.VerticalOffset;
        var focused = Find<System.Windows.Controls.Primitives.ToggleButton>(window, b => ReferenceEquals(b.DataContext, card));
        var changes = 0;
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => changes++;
        card.PropertyChanged += Changed;
        var seen = new HashSet<string>();
        for (var i = 0; i < 24; i++)
        {
            seen.Add(string.Join(", ", card.Headlines.Select(h => h.Main)));
            await Task.Delay(500);
        }
        card.PropertyChanged -= Changed;
        await Settle(100);
        _report.Add($"     temperatures in 12 s: {string.Join(" | ", seen)}; the card was drawn again: {(changes > 0 ? "yes" : "no")}");
        Check(card.IsExpanded && card.Groups.Count > 0 && Math.Abs(Page.VerticalOffset - offset) < 1, "the card stays open and in its place while the temperatures change");
        Check(focused is not null && ReferenceEquals(focused, Find<System.Windows.Controls.Primitives.ToggleButton>(window, b => ReferenceEquals(b.DataContext, card))), "its button is still the same (the keyboard does not lose its place)");
        foreach (var g in card.Groups)
        {
            _report.Add($"     {g.Title}: {string.Join("; ", g.Rows.Select(r => r.Label.Length == 0 ? r.Value : $"{r.Label}: {r.Value}"))}");
        }
        card.IsExpanded = false;
        Page.ScrollToTop();
    }

    /// <summary>With this computer's real data: nothing personal is in what leaves the window.</summary>
    private void CheckPrivate(string text)
    {
        var machine = new Core.Native.Machine();
        Check(!text.Contains(machine.ComputerName, StringComparison.OrdinalIgnoreCase), "the copied text has no computer name");
        Check(!text.Contains(machine.UserName, StringComparison.OrdinalIgnoreCase), "the copied text has no user name");
        var addresses = machine.Addresses().Values.SelectMany(a => a.Addresses.Concat(a.Gateways)).Where(a => a.Length > 4).ToList();
        Check(!addresses.Any(a => text.Contains(a, StringComparison.OrdinalIgnoreCase)), $"the copied text has none of the {addresses.Count} network addresses");
        // The long list of all devices is cautious (it holds back whole classes, printers too); from there only Bluetooth counts.
        var all = Loc.F("Devices_All", Card(SectionKind.Devices).Section.Groups[^1].Rows.Count);
        var personal = main.Sections.SelectMany(s => s.Section.Groups)
            .SelectMany(g => g.Rows.Where(r => g.Title != all || r.Label is "Bluetooth" or "WPD"))
            .Where(r => r.Shared is null && r.Value.Length > 5 && r.Value != "Bluetooth").Select(r => r.Value).Distinct().ToList();
        var leaked = personal.Where(p => text.Contains(p, StringComparison.OrdinalIgnoreCase)).ToList();
        Check(leaked.Count == 0, $"the copied text has none of the {personal.Count} private values; found: {string.Join(" | ", leaked)}");
    }
}
