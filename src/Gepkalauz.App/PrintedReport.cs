// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Gepkalauz.Core.Localization;
using Gepkalauz.Core.Report;

namespace Gepkalauz.App;

/// <summary>The report on paper: black on white, in large letters, with page numbers.</summary>
public static class PrintedReport
{
    /// <summary>A4 in WPF's units (1/96 inch).</summary>
    public static readonly Size A4 = new(793.7, 1122.5);

    /// <summary>Asks for the printer and prints. False when the user closed the window.</summary>
    public static bool Print(IReadOnlyList<InfoSection> sections, Texts t, DateTime readAt)
    {
        var dialog = new PrintDialog { UserPageRangeEnabled = false };
        if (dialog.ShowDialog() != true)
        {
            return false;
        }
        var size = dialog is { PrintableAreaWidth: > 200, PrintableAreaHeight: > 200 } ? new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight) : A4;
        dialog.PrintDocument(Paginate(sections, t, readAt, size), t["App_Name"]);
        return true;
    }

    /// <summary>The computer's default printer, or null. (Also a check that printing works in the finished program.)</summary>
    public static string? DefaultPrinter()
    {
        try
        {
            return LocalPrintServer.GetDefaultPrintQueue()?.Name;
        }
        catch (PrintSystemException)
        {
            return null;
        }
    }

    public static DocumentPaginator Paginate(IReadOnlyList<InfoSection> sections, Texts t, DateTime readAt, Size page)
    {
        var document = Build(sections, t, readAt);
        document.PageWidth = page.Width;
        document.PageHeight = page.Height;
        document.ColumnWidth = double.PositiveInfinity;
        document.PagePadding = new Thickness(60, 56, 60, 72);
        var paginator = ((IDocumentPaginatorSource)document).DocumentPaginator;
        paginator.PageSize = page;
        paginator.ComputePageCount();
        return new NumberedPages(paginator, t);
    }

    private static FlowDocument Build(IReadOnlyList<InfoSection> sections, Texts t, DateTime readAt)
    {
        var document = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 17,
            Foreground = Brushes.Black,
            Background = Brushes.White,
            TextAlignment = TextAlignment.Left,
            Language = System.Windows.Markup.XmlLanguage.GetLanguage(t.Culture.IetfLanguageTag),
        };
        Paragraph Add(BlockCollection to, string text, double size, bool bold = false, double top = 0, double left = 0, bool keep = false)
        {
            var p = new Paragraph(new Run(text)) { FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Margin = new Thickness(left, top, 0, 0), KeepWithNext = keep };
            to.Add(p);
            return p;
        }
        Add(document.Blocks, t.F("Report_Title", t.DateAndTime(readAt)), 24, bold: true);
        Add(document.Blocks, t["Report_Privacy"], 14);
        foreach (var s in sections)
        {
            var title = Add(document.Blocks, s.Title, 16, bold: true, top: 14, keep: true);
            title.BorderBrush = Brushes.Black;
            title.BorderThickness = new Thickness(0, 1.5, 0, 0);
            title.Padding = new Thickness(0, 5, 0, 0);
            foreach (var h in s.Headlines)
            {
                var p = Add(document.Blocks, h.Main, 21, bold: true);
                if (h.Sub is not null)
                {
                    p.Inlines.Add(new Run("  " + h.Sub) { FontSize = 17, FontWeight = FontWeights.Normal });
                }
            }
            foreach (var bar in s.Bars)
            {
                Add(document.Blocks, $"{bar.Title} {bar.Text}", 18);
            }
            foreach (var status in s.Statuses)
            {
                Add(document.Blocks, (status.Level is StatusLevel.Warning or StatusLevel.Bad ? "! " : "") + status.Text, 17, bold: status.Level is StatusLevel.Warning or StatusLevel.Bad);
            }
            foreach (var g in s.Groups)
            {
                Add(document.Blocks, g.Title, 18, bold: true, top: 10, left: 16, keep: true);
                foreach (var r in g.Rows)
                {
                    Add(document.Blocks, r.Label.Length == 0 ? r.Value : $"{r.Label}: {r.Value}", 16, left: 32);
                }
            }
        }
        return document;
    }

    /// <summary>Adds "Page 2" to the bottom of every page when there is more than one.</summary>
    private sealed class NumberedPages(DocumentPaginator inner, Texts t) : DocumentPaginator
    {
        public override DocumentPage GetPage(int pageNumber)
        {
            var page = inner.GetPage(pageNumber);
            if (PageCount < 2)
            {
                return page;
            }
            var visual = new ContainerVisual();
            // The same page may be asked for twice; its picture can only be in one place at a time.
            if (VisualTreeHelper.GetParent(page.Visual) is ContainerVisual earlier)
            {
                earlier.Children.Remove(page.Visual);
            }
            visual.Children.Add(page.Visual);
            var footer = new DrawingVisual();
            using (var dc = footer.RenderOpen())
            {
                var text = new FormattedText(t.F("Print_Page", pageNumber + 1), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 15, Brushes.Black, 1.0);
                dc.DrawText(text, new Point((page.Size.Width - text.Width) / 2, page.Size.Height - 56));
            }
            visual.Children.Add(footer);
            return new DocumentPage(visual, page.Size, page.BleedBox, page.ContentBox);
        }

        public override bool IsPageCountValid => inner.IsPageCountValid;

        public override int PageCount => inner.PageCount;

        public override Size PageSize
        {
            get => inner.PageSize;
            set => inner.PageSize = value;
        }

        public override IDocumentPaginatorSource Source => inner.Source;
    }
}
