using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;
using Grid = System.Windows.Controls.Grid;
using Button = System.Windows.Controls.Button;
using TextElement = System.Windows.Documents.TextElement;

namespace Modularis.Revit.Mcp.Agent;

/// <summary>Asistan yanıtlarındaki Markdown'ı (başlık, liste, kalın/italik, kod, tablo, alıntı, bağlantı) WPF öğelerine çevirir.</summary>
public sealed class MarkdownView : ContentControl
{
    public static readonly DependencyProperty MarkdownProperty = DependencyProperty.Register(
        nameof(Markdown), typeof(string), typeof(MarkdownView),
        new PropertyMetadata(string.Empty, (d, _) => ((MarkdownView)d).Rebuild()));

    public MarkdownView()
    {
        Focusable = false;
        IsTabStop = false;
    }

    public string Markdown
    {
        get => (string)GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    private void Rebuild() => Content = MarkdownRenderer.Render(Markdown ?? string.Empty);
}

internal static class MarkdownRenderer
{
    private const double BodySize = 13;
    private const double LineHeight = 20;

    private static readonly Regex HeadingPattern = new(@"^(#{1,4})\s+(.*?)\s*#*\s*$", RegexOptions.Compiled);
    private static readonly Regex RulePattern = new(@"^(-{3,}|\*{3,}|_{3,})\s*$", RegexOptions.Compiled);
    private static readonly Regex ListPattern = new(@"^(\s*)([-*+•]|\d+[.)])\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex TableSeparator = new(@"^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$", RegexOptions.Compiled);
    private static readonly Regex InlinePattern = new(
        @"\*\*(?<b>[^*\n]+?)\*\*|`(?<c>[^`\n]+)`|(?<![\w*])\*(?<i>[^*\s][^*\n]*?)\*(?![\w*])|\[(?<lt>[^\]\n]+)\]\((?<lu>https?://[^)\s]+)\)",
        RegexOptions.Compiled);

    public static UIElement Render(string markdown)
    {
        var root = new StackPanel();
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var paragraph = new List<string>();
        var index = 0;

        void FlushParagraph()
        {
            if (paragraph.Count == 0) return;
            root.Children.Add(Paragraph(string.Join("\n", paragraph), 0, 8));
            paragraph.Clear();
        }

        while (index < lines.Length)
        {
            var line = lines[index];
            var trimmed = line.TrimStart();

            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                FlushParagraph();
                var code = new List<string>();
                index++;
                while (index < lines.Length && !lines[index].TrimStart().StartsWith("```", StringComparison.Ordinal))
                    code.Add(lines[index++]);
                index++;
                root.Children.Add(CodeBlock(string.Join("\n", code)));
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                FlushParagraph();
                index++;
                continue;
            }

            var heading = HeadingPattern.Match(trimmed);
            if (heading.Success)
            {
                FlushParagraph();
                root.Children.Add(Heading(heading.Groups[1].Length, heading.Groups[2].Value));
                index++;
                continue;
            }

            if (RulePattern.IsMatch(trimmed))
            {
                FlushParagraph();
                var rule = new Border { Height = 1, Margin = new Thickness(0, 6, 0, 10) };
                rule.SetResourceReference(Border.BackgroundProperty, "Brush.Border.Subtle");
                root.Children.Add(rule);
                index++;
                continue;
            }

            if (trimmed.StartsWith(">", StringComparison.Ordinal))
            {
                FlushParagraph();
                var quote = new List<string>();
                while (index < lines.Length && lines[index].TrimStart().StartsWith(">", StringComparison.Ordinal))
                    quote.Add(lines[index++].TrimStart().TrimStart('>').TrimStart());
                root.Children.Add(Quote(string.Join("\n", quote)));
                continue;
            }

            if (trimmed.StartsWith("|", StringComparison.Ordinal) && index + 1 < lines.Length && TableSeparator.IsMatch(lines[index + 1]))
            {
                FlushParagraph();
                var rows = new List<string> { line };
                index += 2;
                while (index < lines.Length && lines[index].TrimStart().StartsWith("|", StringComparison.Ordinal))
                    rows.Add(lines[index++]);
                root.Children.Add(Table(rows));
                continue;
            }

            var list = ListPattern.Match(line);
            if (list.Success)
            {
                FlushParagraph();
                var marker = list.Groups[2].Value;
                var ordered = char.IsDigit(marker[0]);
                root.Children.Add(ListItem(list.Groups[1].Value.Length / 2, ordered ? marker : "•", list.Groups[3].Value));
                index++;
                continue;
            }

            paragraph.Add(line);
            index++;
        }

        FlushParagraph();
        return root;
    }

    private static TextBlock Paragraph(string text, double fontSizeDelta, double bottomMargin)
    {
        var block = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = BodySize + fontSizeDelta,
            LineHeight = LineHeight,
            Margin = new Thickness(0, 0, 0, bottomMargin)
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text.Primary");
        AddInlines(block.Inlines, text);
        return block;
    }

    private static UIElement Heading(int level, string text)
    {
        var block = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.SemiBold,
            FontSize = level switch { 1 => 17, 2 => 15, _ => 14 },
            Margin = new Thickness(0, 8, 0, 4)
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text.Primary");
        AddInlines(block.Inlines, text);
        return block;
    }

    private static UIElement ListItem(int indentLevel, string marker, string text)
    {
        var grid = new Grid { Margin = new Thickness(indentLevel * 16, 0, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var bullet = new TextBlock { Text = marker, FontSize = BodySize, LineHeight = LineHeight, HorizontalAlignment = HorizontalAlignment.Left };
        bullet.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text.Secondary");
        grid.Children.Add(bullet);

        var content = Paragraph(text, 0, 0);
        Grid.SetColumn(content, 1);
        grid.Children.Add(content);
        return grid;
    }

    private static UIElement Quote(string text)
    {
        var border = new Border { BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(10, 2, 0, 2), Margin = new Thickness(0, 0, 0, 8) };
        border.SetResourceReference(Border.BorderBrushProperty, "Brush.Border.Strong");
        var block = Paragraph(text, 0, 0);
        block.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text.Secondary");
        border.Child = block;
        return border;
    }

    private static UIElement CodeBlock(string code)
    {
        var border = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 2, 0, 10)
        };
        border.SetResourceReference(Border.BackgroundProperty, "Brush.Background.Subtle");
        border.SetResourceReference(Border.BorderBrushProperty, "Brush.Border.Subtle");

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Kod bloğunun sağ üstünde Copy
        var copy = ToolButton("Copy", button => CopyText(button, code));
        copy.HorizontalAlignment = HorizontalAlignment.Right;
        copy.Margin = new Thickness(0, -4, -6, 2);
        grid.Children.Add(copy);

        var block = new TextBlock { Text = code, FontSize = 12, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Mono");
        block.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text.Primary");
        Grid.SetRow(block, 1);
        grid.Children.Add(block);
        border.Child = grid;
        return border;
    }

    private static readonly Regex IdHeader = new(@"^(element|eleman|revit)?\s*_?\s*id$|^element$|^eleman$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex IdValue = new(@"^\d{1,12}$", RegexOptions.Compiled);
    private static readonly Regex MarkdownMarks = new(@"\*\*|`|(?<!\w)\*|\*(?!\w)", RegexOptions.Compiled);

    private static UIElement Table(List<string> rows)
    {
        var parsed = rows.ConvertAll(SplitRow);
        var columns = 0;
        foreach (var row in parsed) columns = Math.Max(columns, row.Count);
        if (columns == 0) return new Border();

        // Element Id sütunu: başlığı "Id", "Element Id", "ElementId"… olan ilk sütun
        var idColumn = -1;
        for (var column = 0; column < parsed[0].Count; column++)
            if (IdHeader.IsMatch(Plain(parsed[0][column]))) { idColumn = column; break; }
        var allIds = new List<long>();

        var frame = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 2, 0, 10), ClipToBounds = true };
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border.Subtle");
        var outer = new StackPanel();
        frame.Child = outer;

        var grid = new Grid();
        for (var column = 0; column < columns; column++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 48 });

        for (var rowIndex = 0; rowIndex < parsed.Count; rowIndex++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (var column = 0; column < parsed[rowIndex].Count && column < columns; column++)
            {
                var cell = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(8, 5, 8, 5) };
                cell.SetResourceReference(Border.BorderBrushProperty, "Brush.Border.Subtle");
                if (rowIndex == 0) cell.SetResourceReference(Border.BackgroundProperty, "Brush.Background.Subtle");

                var text = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, FontWeight = rowIndex == 0 ? FontWeights.SemiBold : FontWeights.Normal };
                text.SetResourceReference(TextBlock.ForegroundProperty, rowIndex == 0 ? "Brush.Text.Secondary" : "Brush.Text.Primary");

                var raw = parsed[rowIndex][column];
                if (rowIndex > 0 && column == idColumn && TryParseId(raw, out var id))
                {
                    allIds.Add(id);
                    // Tek bir Id'ye tıklayınca o eleman Revit'te seçilir
                    var link = new Hyperlink(new Run(Plain(raw))) { ToolTip = "Select in Revit" };
                    link.SetResourceReference(TextElement.ForegroundProperty, "Brush.Text.Link");
                    link.TextDecorations = null;
                    link.Click += (_, _) => RevitSelection.Select(new[] { id });
                    text.Inlines.Add(link);
                }
                else
                {
                    AddInlines(text.Inlines, raw);
                }

                cell.Child = text;
                Grid.SetRow(cell, rowIndex);
                Grid.SetColumn(cell, column);
                grid.Children.Add(cell);
            }
        }

        outer.Children.Add(grid);

        // Tablo altı araç çubuğu: satır sayısı · Copy · Export CSV · Select in Revit
        var bar = new DockPanel { LastChildFill = false, Margin = new Thickness(8, 3, 4, 3) };
        var count = new TextBlock { Text = (parsed.Count - 1) + (parsed.Count - 1 == 1 ? " row" : " rows"), FontSize = 11, VerticalAlignment = System.Windows.VerticalAlignment.Center };
        count.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text.Secondary");
        DockPanel.SetDock(count, Dock.Left);
        bar.Children.Add(count);

        if (allIds.Count > 0)
        {
            var ids = allIds.ToArray();
            var select = ToolButton(ids.Length == 1 ? "Select in Revit" : $"Select {ids.Length} in Revit", button =>
            {
                RevitSelection.Select(ids);
                Flash(button, "Selected");
            });
            DockPanel.SetDock(select, Dock.Right);
            bar.Children.Add(select);
        }

        var export = ToolButton("Export", _ => ExportTable(parsed));
        export.ToolTip = "Save the table as an Excel (.xlsx) or CSV file";
        DockPanel.SetDock(export, Dock.Right);
        bar.Children.Add(export);

        var copyTable = ToolButton("Copy", button => CopyText(button, ToDelimited(parsed, "\t", false)));
        copyTable.ToolTip = "Copy the table; it pastes into Excel as cells";
        DockPanel.SetDock(copyTable, Dock.Right);
        bar.Children.Add(copyTable);

        outer.Children.Add(bar);
        return frame;
    }

    private static bool TryParseId(string cell, out long id)
    {
        var digits = Plain(cell).Replace(" ", string.Empty).Replace("\u00A0", string.Empty).Replace("\u202F", string.Empty);
        id = 0;
        return IdValue.IsMatch(digits) && long.TryParse(digits, out id) && id > 0;
    }

    private static string Plain(string cell) => MarkdownMarks.Replace(cell, string.Empty).Trim();

    private static string ToDelimited(List<List<string>> rows, string separator, bool quote)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var row in rows)
        {
            var cells = row.ConvertAll(cell =>
            {
                var value = Plain(cell);
                return quote && (value.Contains(separator) || value.Contains("\"") || value.Contains("\n"))
                    ? "\"" + value.Replace("\"", "\"\"") + "\""
                    : value.Replace("\t", " ");
            });
            builder.AppendLine(string.Join(separator, cells));
        }

        return builder.ToString();
    }

    private static void ExportTable(List<List<string>> rows)
    {
        try
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Export table",
                Filter = "Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv",
                FileName = "modularis-table-" + DateTime.Now.ToString("yyyyMMdd-HHmm")
            };
            if (dialog.ShowDialog() != true) return;
            if (dialog.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                Modularis.Revit.Agent.XlsxWriter.Write(dialog.FileName, rows.ConvertAll(row => (IReadOnlyList<string>)row.ConvertAll(Plain)));
                return;
            }

            // Excel Türkçe karakterleri doğru açsın diye BOM'lu UTF-8; ayırıcı Excel'in liste ayırıcısı
            var separator = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ListSeparator;
            if (string.IsNullOrEmpty(separator)) separator = ",";
            System.IO.File.WriteAllText(dialog.FileName, ToDelimited(rows, separator, true), new System.Text.UTF8Encoding(true));
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show("The table could not be saved: " + exception.Message, "Modularis Agent");
        }
    }

    private static void CopyText(Button button, string text)
    {
        try
        {
            Clipboard.SetText(text);
            Flash(button, "Copied");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Pano başka bir uygulamada kilitli olabilir.
        }
    }

    private static void Flash(Button button, string message)
    {
        if (button.Content is not TextBlock label) return;
        var original = label.Text;
        label.Text = message;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        timer.Tick += (_, _) => { label.Text = original; timer.Stop(); };
        timer.Start();
    }

    private static ControlTemplate? _toolTemplate;

    // Küçük metin düğmesi: üstüne gelince gri zemin
    private static Button ToolButton(string text, Action<Button> onClick)
    {
        _toolTemplate ??= (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
            "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
            "<Border x:Name='Box' Background='Transparent' CornerRadius='6' Padding='7,3'>" +
            "<ContentPresenter VerticalAlignment='Center' /></Border>" +
            "<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'>" +
            "<Setter TargetName='Box' Property='Background' Value='{DynamicResource Brush.Background.Subtle}' /></Trigger></ControlTemplate.Triggers>" +
            "</ControlTemplate>");

        var label = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text.Secondary");
        var button = new Button { Content = label, Template = _toolTemplate, Cursor = System.Windows.Input.Cursors.Hand, Focusable = false };
        button.Click += (_, _) => onClick(button);
        return button;
    }

    private static List<string> SplitRow(string row)
    {
        var text = row.Trim();
        if (text.StartsWith("|", StringComparison.Ordinal)) text = text.Substring(1);
        if (text.EndsWith("|", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 1);
        var cells = new List<string>();
        foreach (var cell in text.Split('|')) cells.Add(cell.Trim());
        return cells;
    }

    private static void AddInlines(InlineCollection inlines, string text)
    {
        var position = 0;
        foreach (Match match in InlinePattern.Matches(text))
        {
            if (match.Index > position) AddPlain(inlines, text.Substring(position, match.Index - position));
            position = match.Index + match.Length;

            if (match.Groups["b"].Success)
            {
                var bold = new Bold();
                AddPlain(bold.Inlines, match.Groups["b"].Value);
                inlines.Add(bold);
            }
            else if (match.Groups["c"].Success)
            {
                var codeText = match.Groups["c"].Value;
                if (TryParseId(codeText, out var codeId))
                {
                    var link = new Hyperlink(new Run(codeText)) { ToolTip = "Select in Revit" };
                    link.SetResourceReference(TextElement.ForegroundProperty, "Brush.Text.Link");
                    link.TextDecorations = null;
                    link.Click += (_, _) => RevitSelection.Select(new[] { codeId });
                    inlines.Add(link);
                }
                else
                {
                    var code = new Run(codeText) { FontSize = 12 };
                    code.SetResourceReference(TextElement.FontFamilyProperty, "Font.Mono");
                    code.SetResourceReference(TextElement.BackgroundProperty, "Brush.Background.Subtle");
                    inlines.Add(code);
                }
            }
            else if (match.Groups["i"].Success)
            {
                var italic = new Italic();
                AddPlain(italic.Inlines, match.Groups["i"].Value);
                inlines.Add(italic);
            }
            else if (match.Groups["lt"].Success)
            {
                var link = new Hyperlink(new Run(match.Groups["lt"].Value));
                if (Uri.TryCreate(match.Groups["lu"].Value, UriKind.Absolute, out var uri))
                {
                    link.NavigateUri = uri;
                    link.RequestNavigate += OnRequestNavigate;
                }

                link.SetResourceReference(TextElement.ForegroundProperty, "Brush.Text.Link");
                inlines.Add(link);
            }
        }

        if (position < text.Length) AddPlain(inlines, text.Substring(position));
    }

    private static readonly Regex InlineIdPattern = new(@"(?<![\d.,:/-])(?<id>\d{6,8})(?![\d.,:/-])", RegexOptions.Compiled);

    // Satır sonlarını koru: tek satır sonu LineBreak olur; satır içi Revit Element ID'leri tıklanabilir olur.
    private static void AddPlain(InlineCollection inlines, string text)
    {
        var parts = text.Split('\n');
        for (var i = 0; i < parts.Length; i++)
        {
            if (i > 0) inlines.Add(new LineBreak());
            var line = parts[i];
            if (line.Length == 0) continue;
            var pos = 0;
            foreach (Match m in InlineIdPattern.Matches(line))
            {
                if (m.Index > pos) inlines.Add(new Run(line.Substring(pos, m.Index - pos)));
                pos = m.Index + m.Length;
                if (long.TryParse(m.Groups["id"].Value, out var id) && id > 0)
                {
                    var link = new Hyperlink(new Run(m.Value)) { ToolTip = "Select in Revit" };
                    link.SetResourceReference(TextElement.ForegroundProperty, "Brush.Text.Link");
                    link.TextDecorations = null;
                    link.Click += (_, _) => RevitSelection.Select(new[] { id });
                    inlines.Add(link);
                }
                else
                {
                    inlines.Add(new Run(m.Value));
                }
            }
            if (pos < line.Length) inlines.Add(new Run(line.Substring(pos)));
        }
    }

    private static void OnRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            if (e.Uri.Scheme is "http" or "https")
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // Bağlantı açılamazsa sessizce geç.
        }

        e.Handled = true;
    }
}
