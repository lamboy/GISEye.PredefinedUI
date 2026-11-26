using System;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Helpers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

// Avalonia 也有 Inline 类型，这里统一用别名指 Markdig 的行内节点
using MdInline = Markdig.Syntax.Inlines.Inline;

namespace GISEye.PredefinedUI.Previews.Markdowns;

/// <summary>
/// Markdown → Avalonia 控件的只读渲染器（语法子集：标题、段落、列表、引用、代码块、表格、
/// 分隔线、强调/行内代码/链接）。
/// </summary>
/// <remarks>
/// <para>刻意不引第三方 markdown 控件库、也不走 HTML/WebView：预览是对**不可信内容**的只读展示，
/// 自绘能保证不执行任何脚本，且 AOT/裁剪行为完全可控。</para>
/// <para>渲染出的控件树必须在 UI 线程创建；解析（<see cref="Parse"/>）可以放到后台线程。</para>
/// </remarks>
internal static class MarkdownFlowRenderer
{
    private static readonly MarkdownPipeline s_pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseAutoLinks()
        .UseEmphasisExtras()
        .UseTaskLists()
        .Build();

    private static readonly FontFamily s_monospace = FontFamily.Parse("Consolas, monospace");

    /// <summary>解析 Markdown 文本（纯 CPU，可在后台线程调用）。</summary>
    public static MarkdownDocument Parse(string markdown) => Markdown.Parse(markdown, s_pipeline);

    /// <summary>把解析结果渲染为可放进 ScrollViewer 的控件树（必须 UI 线程调用）。</summary>
    public static Control Render(MarkdownDocument document)
    {
        var root = new StackPanel { Spacing = 10 };
        AddBlocks(root, document);
        return root;
    }

    // ---- 块级 ----

    private static void AddBlocks(Panel panel, ContainerBlock container)
    {
        foreach (var block in container)
        {
            var control = CreateBlock(block);
            if (control != null)
                panel.Children.Add(control);
        }
    }

    private static Control? CreateBlock(Block block) => block switch
    {
        HeadingBlock heading => CreateHeading(heading),
        ParagraphBlock paragraph => CreateParagraph(paragraph),
        ListBlock list => CreateList(list),
        QuoteBlock quote => CreateQuote(quote),
        CodeBlock code => CreateCodeBlock(code),
        Table table => CreateTable(table),
        ThematicBreakBlock => CreateRule(),
        HtmlBlock html => CreateHtmlBlock(html),
        ContainerBlock container => CreateContainer(container),
        _ => null, // 空行、链接引用定义等没有展示价值
    };

    private static Control? CreateHeading(HeadingBlock heading)
    {
        if (heading.Inline == null) return null;

        var text = CreateTextBlock();
        text.FontSize = heading.Level switch
        {
            1 => 22,
            2 => 19,
            3 => 16,
            4 => 14,
            _ => 13,
        };
        text.FontWeight = FontWeight.Bold;
        text.Margin = new Thickness(0, 6, 0, 0);
        AddInlines(text.Inlines!, heading.Inline);
        return text;
    }

    private static Control? CreateParagraph(ParagraphBlock paragraph)
    {
        if (paragraph.Inline == null) return null;

        var text = CreateTextBlock();
        AddInlines(text.Inlines!, paragraph.Inline);
        return text;
    }

    private static Control CreateList(ListBlock list)
    {
        var panel = new StackPanel { Spacing = 4 };

        var start = 1;
        if (list.IsOrdered && !string.IsNullOrEmpty(list.OrderedStart))
            int.TryParse(list.OrderedStart, out start);

        var bullet = list.BulletType is '.' or ')' ? list.BulletType : '.';
        var index = 0;

        foreach (var item in list.OfType<ListItemBlock>())
        {
            var marker = new TextBlock
            {
                Text = list.IsOrdered ? $"{start + index++}{bullet}" : "•",
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Top,
            };

            var content = new StackPanel { Spacing = 4 };
            AddBlocks(content, item);

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(marker, 0);
            Grid.SetColumn(content, 1);
            row.Children.Add(marker);
            row.Children.Add(content);
            panel.Children.Add(row);
        }

        return panel;
    }

    private static Control CreateQuote(QuoteBlock quote)
    {
        var inner = new StackPanel { Spacing = 8 };
        AddBlocks(inner, quote);

        var border = new Border
        {
            BorderThickness = new Thickness(3, 0, 0, 0),
            Padding = new Thickness(12, 2, 0, 2),
            Child = inner,
        };
        border.Bind(Border.BorderBrushProperty,
            new DynamicResourceExtension("SystemControlBackgroundListMediumBrush"));
        return border;
    }

    private static Control CreateCodeBlock(CodeBlock block)
    {
        var code = new SelectableTextBlock
        {
            Text = ExtractLines(block.Lines),
            FontFamily = s_monospace,
            FontSize = 12,
            TextWrapping = TextWrapping.NoWrap,
        };

        // 代码不换行，但在块内横向滚动：外层只负责纵向滚动，否则整篇正文都不会折行
        var codeScroll = new ScrollViewer
        {
            Content = code,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };

        // 先组好内容再挂到边框上：控件一旦有了父级就不能再被加到别处
        Control content = codeScroll;
        if (block is FencedCodeBlock fenced && !string.IsNullOrWhiteSpace(fenced.Info))
        {
            var stack = new StackPanel { Spacing = 2 };
            stack.Children.Add(new TextBlock { Text = fenced.Info.Trim(), FontSize = 11, Opacity = 0.6 });
            stack.Children.Add(codeScroll);
            content = stack;
        }

        var border = new Border
        {
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 8),
            Child = content,
        };
        border.Bind(Border.BackgroundProperty,
            new DynamicResourceExtension("SystemControlBackgroundListLowBrush"));

        return border;
    }

    private static Control CreateTable(Table table)
    {
        var rows = table.OfType<TableRow>().ToList();
        var columnCount = table.ColumnDefinitions.Count;
        if (columnCount == 0 && rows.Count > 0)
            columnCount = rows.Max(r => r.Count);
        if (columnCount <= 0)
            return new StackPanel();

        var grid = new Grid();
        for (var c = 0; c < columnCount; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        for (var r = 0; r < rows.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var row = rows[r];

            for (var c = 0; c < row.Count && c < columnCount; c++)
            {
                if (row[c] is not TableCell cell) continue;

                var content = new StackPanel { Spacing = 4 };
                AddBlocks(content, cell);
                if (row.IsHeader)
                    ApplyBold(content);

                var cellBorder = new Border
                {
                    Padding = new Thickness(8, 4),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = content,
                };
                cellBorder.Bind(Border.BorderBrushProperty,
                    new DynamicResourceExtension("SystemControlBackgroundListMediumBrush"));

                Grid.SetRow(cellBorder, r);
                Grid.SetColumn(cellBorder, c);
                grid.Children.Add(cellBorder);
            }
        }

        var outer = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Child = grid,
        };
        outer.Bind(Border.BorderBrushProperty,
            new DynamicResourceExtension("SystemControlBackgroundListMediumBrush"));
        return outer;
    }

    private static Control CreateRule()
    {
        var rule = new Border { Height = 1, Margin = new Thickness(0, 4) };
        rule.Bind(Border.BackgroundProperty,
            new DynamicResourceExtension("SystemControlBackgroundListMediumBrush"));
        return rule;
    }

    /// <summary>HTML 块按源码展示，绝不解析/执行。</summary>
    private static Control CreateHtmlBlock(HtmlBlock html) => new SelectableTextBlock
    {
        Text = ExtractLines(html.Lines),
        FontFamily = s_monospace,
        FontSize = 11,
        TextWrapping = TextWrapping.Wrap,
        Opacity = 0.75,
    };

    private static Control? CreateContainer(ContainerBlock container)
    {
        var panel = new StackPanel { Spacing = 8 };
        AddBlocks(panel, container);
        // 链接引用定义组之类没有可展示的子块，返回 null 避免留下一段空白
        return panel.Children.Count > 0 ? panel : null;
    }

    // ---- 行内 ----

    private static void AddInlines(InlineCollection target, ContainerInline? container)
    {
        if (container == null) return;

        for (var inline = container.FirstChild; inline != null; inline = inline.NextSibling)
            AddInline(target, inline);
    }

    private static void AddInline(InlineCollection target, MdInline inline)
    {
        switch (inline)
        {
            case LiteralInline literal:
                target.Add(new Run(literal.Content.ToString()));
                break;

            case CodeInline code:
                target.Add(new Run(code.Content) { FontFamily = s_monospace });
                break;

            case EmphasisInline emphasis:
            {
                var span = new Span { Inlines = new InlineCollection() };
                ApplyEmphasis(span, emphasis);
                AddInlines(span.Inlines, emphasis);
                target.Add(span);
                break;
            }

            case LinkInline link:
                AddLink(target, link);
                break;

            case AutolinkInline autolink:
                AddRun(target, autolink.Url, "SystemControlForegroundAccentBrush");
                break;

            case TaskList taskList:
                AddRun(target, taskList.Checked ? "☑ " : "☐ ");
                break;

            case LineBreakInline lineBreak:
                if (lineBreak.IsHard)
                    target.Add(new LineBreak());
                else
                    AddRun(target, " ");
                break;

            case HtmlInline html:
                // 行内 HTML 同样只当文本看
                AddRun(target, html.Tag, "SystemControlForegroundBaseMediumBrush");
                break;

            case ContainerInline container:
                AddInlines(target, container);
                break;

            default:
            {
                var text = inline.ToString();
                if (!string.IsNullOrEmpty(text))
                    AddRun(target, text);
                break;
            }
        }
    }

    private static void AddLink(InlineCollection target, LinkInline link)
    {
        if (link.IsImage)
        {
            // 图片不在预览里解码：本地相对路径与远程 URL 都会带来额外的 I/O 与网络副作用
            var label = string.IsNullOrWhiteSpace(link.Label) ? "" : $"：{link.Label}";
            AddRun(target, $"[图片{label}]", "SystemControlForegroundBaseMediumBrush");
            return;
        }

        var span = new Span { Inlines = new InlineCollection() };
        span.Bind(TextElement.ForegroundProperty,
            new DynamicResourceExtension("SystemControlForegroundAccentBrush"));
        span.TextDecorations = TextDecorations.Underline;

        if (link.FirstChild != null)
            AddInlines(span.Inlines, link);
        else
            AddRun(span.Inlines, link.Url ?? "");

        target.Add(span);

        // 链接目标以文本形式跟出，预览里不可点也能复制
        var url = link.Url;
        if (!string.IsNullOrEmpty(url) && !string.Equals(GetInlineText(link), url, StringComparison.Ordinal))
            AddRun(target, $" ({url})", "SystemControlForegroundBaseMediumBrush");
    }

    private static void AddRun(InlineCollection target, string text, string? foregroundResourceKey = null)
    {
        var run = new Run(text);
        if (foregroundResourceKey != null)
            run.Bind(TextElement.ForegroundProperty, new DynamicResourceExtension(foregroundResourceKey));
        target.Add(run);
    }

    private static void ApplyEmphasis(Span span, EmphasisInline emphasis)
    {
        if (emphasis.DelimiterChar == '~')
        {
            if (emphasis.DelimiterCount >= 2)
                span.TextDecorations = TextDecorations.Strikethrough;
            else
                span.FontStyle = FontStyle.Italic;
            return;
        }

        if (emphasis.DelimiterCount >= 2)
            span.FontWeight = FontWeight.Bold;
        if (emphasis.DelimiterCount is 1 or >= 3)
            span.FontStyle = FontStyle.Italic;
    }

    private static TextBlock CreateTextBlock()
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap };
        text.Inlines = new InlineCollection();
        return text;
    }

    private static string GetInlineText(ContainerInline container)
    {
        var sb = new StringBuilder();
        for (var inline = container.FirstChild; inline != null; inline = inline.NextSibling)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    sb.Append(literal.Content.ToString());
                    break;
                case CodeInline code:
                    sb.Append(code.Content);
                    break;
                case ContainerInline nested:
                    sb.Append(GetInlineText(nested));
                    break;
            }
        }
        return sb.ToString();
    }

    private static void ApplyBold(Control control)
    {
        switch (control)
        {
            case TextBlock text:
                text.FontWeight = FontWeight.Bold;
                break;
            case Panel panel:
                foreach (var child in panel.Children)
                    ApplyBold(child);
                break;
            case Border { Child: { } borderChild }:
                ApplyBold(borderChild);
                break;
        }
    }

    private static string ExtractLines(StringLineGroup lines)
    {
        if (lines.Count == 0) return "";

        var sb = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            if (i > 0) sb.Append('\n');
            sb.Append(lines.Lines[i].Slice.ToString());
        }
        return sb.ToString();
    }
}
