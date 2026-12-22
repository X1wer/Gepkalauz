// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows;
using System.Windows.Controls;

namespace Gepkalauz.App.Views;

/// <summary>
/// A name and its value: side by side when there is room, under each other when the text is very large or the window
/// narrow. Without a name the value takes the whole width.
/// </summary>
public sealed class RowPanel : Panel
{
    private const double SideBySideFrom = 560;
    private const double Gap = 20;

    private static bool IsUsed(UIElement e) => e.Visibility != Visibility.Collapsed;

    private (bool Side, double Label) Layout(double width)
    {
        if (InternalChildren.Count < 2 || !IsUsed(InternalChildren[0]) || double.IsInfinity(width) || width < SideBySideFrom)
        {
            return (false, width);
        }
        return (true, Math.Min(400, Math.Floor(width * 0.42)));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (side, label) = Layout(availableSize.Width);
        double height = 0;
        double width = 0;
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var child = InternalChildren[i];
            var room = !side ? availableSize.Width : i == 0 ? label : Math.Max(1, availableSize.Width - label - Gap);
            child.Measure(new Size(room, double.PositiveInfinity));
            height = side ? Math.Max(height, child.DesiredSize.Height) : height + child.DesiredSize.Height;
            width = Math.Max(width, child.DesiredSize.Width);
        }
        return new Size(double.IsInfinity(availableSize.Width) ? width : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (side, label) = Layout(finalSize.Width);
        double y = 0;
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var child = InternalChildren[i];
            if (side)
            {
                child.Arrange(i == 0 ? new Rect(0, 0, label, finalSize.Height) : new Rect(label + Gap, 0, Math.Max(1, finalSize.Width - label - Gap), finalSize.Height));
            }
            else
            {
                child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height;
            }
        }
        return finalSize;
    }
}
