// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Gepkalauz.App.Localization;
using Gepkalauz.App.ViewModels;

namespace Gepkalauz.App.Views;

public partial class MainWindow : Window
{
    private static readonly IntPtr HwndBottom = new(1);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    /// <summary>Puts the window behind all other windows without activating it (automated window tests only).</summary>
    public static void SendToBottom(Window window) =>
        SetWindowPos(new WindowInteropHelper(window).Handle, HwndBottom, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); // NOSIZE | NOMOVE | NOACTIVATE

    /// <summary>How often the temperatures are read.</summary>
    public static readonly TimeSpan HeatPause = TimeSpan.FromSeconds(5);

    private readonly MainViewModel _vm;
    private readonly DispatcherTimer _heatTimer = new() { Interval = HeatPause };

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        FitToScreen();
        ApplyText();
        vm.SettingsStore.Changed += (_, _) => Dispatcher.BeginInvoke(ApplyText);
        vm.PropertyChanged += OnViewModelChanged;
        vm.FocusContent = () => Dispatcher.BeginInvoke(() => FocusFirst(PageHost), DispatcherPriority.Input);
        vm.Print = (sections, readAt) => PrintedReport.Print(sections, Loc.Instance.Texts, readAt);
        _heatTimer.Tick += async (_, _) =>
        {
            // Nobody sees it while the window is minimized; the first reading belongs to the reading of everything.
            if (WindowState != WindowState.Minimized && !_vm.IsReading)
            {
                await _vm.WatchHeatAsync();
            }
        };
        _heatTimer.Start();
        Closed += (_, _) => _heatTimer.Stop();
    }

    /// <summary>Small screens: never larger than the free part of the screen.</summary>
    private void FitToScreen()
    {
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
    }

    private void ApplyText() => Appearance.ApplyText(Root, this, _vm.SettingsStore.Current);

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.HasDialog) && _vm.HasDialog)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (!FocusFirst(DialogChoices))
                {
                    DialogClose.Focus();
                }
            }, DispatcherPriority.Input);
        }
    }

    /// <summary>The keyboard starts on the first button of a new page or question (Tab moves on from there).</summary>
    private bool FocusFirst(UIElement within)
    {
        if (_vm.HasDialog && ReferenceEquals(within, PageHost))
        {
            return false;
        }
        within.UpdateLayout();
        return FindFirstFocusable(within)?.Focus() == true;
    }

    private static UIElement? FindFirstFocusable(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ButtonBase { Focusable: true, IsVisible: true, IsEnabled: true } button and not RepeatButton)
            {
                return button;
            }
            if (FindFirstFocusable(child) is { } found)
            {
                return found;
            }
        }
        return null;
    }
}
