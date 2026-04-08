#nullable enable
using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Community.PowerToys.Run.Plugin.QuickAI
{
    public partial class ResultsWindow : Window
    {
        private readonly StringBuilder _fullText = new();
        private string _currentTheme = "dark";
        private bool _wordWrapEnabled = true;

        // Theme colors
        private static readonly Color DarkBackground = Color.FromRgb(0x1E, 0x1E, 0x1E);
        private static readonly Color DarkSurface = Color.FromRgb(0x25, 0x25, 0x26);
        private static readonly Color DarkBorder = Color.FromRgb(0x3C, 0x3C, 0x3C);
        private static readonly Color DarkText = Color.FromRgb(0xE4, 0xE4, 0xE4);
        private static readonly Color DarkTextSecondary = Color.FromRgb(0xA0, 0xA0, 0xA0);
        private static readonly Color DarkCodeBg = Color.FromRgb(0x0D, 0x0D, 0x0D);
        private static readonly Color DarkCodeText = Color.FromRgb(0xCE, 0x91, 0x78);
        private static readonly Color DarkAccent = Color.FromRgb(0x00, 0x78, 0xD4);

        private static readonly Color LightBackground = Color.FromRgb(0xFA, 0xFA, 0xFA);
        private static readonly Color LightSurface = Color.FromRgb(0xFF, 0xFF, 0xFF);
        private static readonly Color LightBorder = Color.FromRgb(0xE0, 0xE0, 0xE0);
        private static readonly Color LightText = Color.FromRgb(0x1E, 0x1E, 0x1E);
        private static readonly Color LightTextSecondary = Color.FromRgb(0x66, 0x66, 0x66);
        private static readonly Color LightCodeBg = Color.FromRgb(0xF0, 0xF0, 0xF0);
        private static readonly Color LightCodeText = Color.FromRgb(0xA3, 0x1F, 0x34);
        private static readonly Color LightAccent = Color.FromRgb(0x00, 0x78, 0xD4);

        public ResultsWindow()
        {
            InitializeComponent();
            ApplyTheme("dark");
        }

        public void AppendText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            Dispatcher.BeginInvoke(() =>
            {
                _fullText.Append(text);
                StatusText.Visibility = Visibility.Visible;
                
                // Re-render the entire document with markdown
                RenderMarkdown(_fullText.ToString());
                UpdateCharCount();
                ScrollToEnd();
            });
        }

        public void SetFullText(string text)
        {
            Dispatcher.Invoke(() =>
            {
                _fullText.Clear();
                _fullText.Append(text ?? string.Empty);
                StatusText.Visibility = Visibility.Collapsed;
                
                RenderMarkdown(_fullText.ToString());
                UpdateCharCount();
            });
        }

        public void SetStreamingComplete()
        {
            Dispatcher.Invoke(() =>
            {
                StatusText.Visibility = Visibility.Collapsed;
            });
        }

        public void ApplyTheme(string theme)
        {
            if (theme != "dark" && theme != "light") return;
            _currentTheme = theme;

            Dispatcher.Invoke(() =>
            {
                try
                {
                    var isDark = theme == "dark";
                    
                    // Window background
                    Background = new SolidColorBrush(isDark ? DarkBackground : LightBackground);
                    Foreground = new SolidColorBrush(isDark ? DarkText : LightText);

                    // Header
                    HeaderBorder.Background = new SolidColorBrush(isDark ? DarkSurface : LightSurface);
                    HeaderBorder.BorderBrush = new SolidColorBrush(isDark ? DarkBorder : LightBorder);
                    TitleText.Foreground = new SolidColorBrush(isDark ? DarkText : LightText);

                    // Content area
                    ContentBorder.Background = new SolidColorBrush(isDark ? DarkBackground : LightBackground);
                    if (OutputDocument != null)
                    {
                        OutputDocument.Foreground = new SolidColorBrush(isDark ? DarkText : LightText);
                        OutputDocument.Background = Brushes.Transparent;
                    }

                    // Footer
                    FooterBorder.Background = new SolidColorBrush(isDark ? DarkSurface : LightSurface);
                    FooterBorder.BorderBrush = new SolidColorBrush(isDark ? DarkBorder : LightBorder);
                    CharCountText.Foreground = new SolidColorBrush(isDark ? DarkTextSecondary : LightTextSecondary);

                    // Re-render markdown with new theme colors
                    if (_fullText.Length > 0)
                    {
                        RenderMarkdown(_fullText.ToString());
                    }
                }
                catch
                {
                    // Best-effort theme application
                }
            });
        }

        private void RenderMarkdown(string text)
        {
            OutputDocument.Blocks.Clear();

            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            var isDark = _currentTheme == "dark";
            var textColor = isDark ? DarkText : LightText;
            var codeTextColor = isDark ? DarkCodeText : LightCodeText;
            var codeBgColor = isDark ? DarkCodeBg : LightCodeBg;
            var borderColor = isDark ? DarkBorder : LightBorder;

            var normalizedText = text.Replace("\r\n", "\n");
            var lines = normalizedText.Split('\n');
            var paragraphLines = new System.Collections.Generic.List<string>();
            var codeLines = new System.Collections.Generic.List<string>();
            var tableLines = new System.Collections.Generic.List<string>();
            var inCodeBlock = false;
            string? codeLanguage = null;

            void FlushParagraph()
            {
                if (paragraphLines.Count == 0)
                {
                    return;
                }

                var paragraphText = string.Join("\n", paragraphLines);
                var paragraph = CreateParagraphBlock(paragraphText, textColor, codeTextColor, codeBgColor);
                OutputDocument.Blocks.Add(paragraph);
                paragraphLines.Clear();
            }

            void FlushCodeBlock()
            {
                if (codeLines.Count == 0)
                {
                    return;
                }

                var codeBlock = CreateCodeBlock(string.Join("\n", codeLines), codeLanguage ?? string.Empty, codeBgColor, codeTextColor, textColor);
                OutputDocument.Blocks.Add(codeBlock);
                codeLines.Clear();
                codeLanguage = null;
            }

            void FlushTable()
            {
                if (tableLines.Count == 0)
                {
                    return;
                }

                var tableBlock = CreateTableBlock(tableLines, textColor, codeBgColor, borderColor, isDark);
                if (tableBlock != null)
                {
                    OutputDocument.Blocks.Add(tableBlock);
                }
                else
                {
                    var fallbackParagraph = CreateParagraphBlock(string.Join("\n", tableLines), textColor, codeTextColor, codeBgColor);
                    OutputDocument.Blocks.Add(fallbackParagraph);
                }

                tableLines.Clear();
            }

            foreach (var rawLine in lines)
            {
                var line = rawLine;
                var trimmed = line.Trim();

                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    FlushTable();

                    if (inCodeBlock)
                    {
                        FlushCodeBlock();
                        inCodeBlock = false;
                    }
                    else
                    {
                        FlushParagraph();
                        inCodeBlock = true;
                        codeLanguage = trimmed.Length > 3 ? trimmed.Substring(3).Trim() : string.Empty;
                    }

                    continue;
                }

                if (inCodeBlock)
                {
                    codeLines.Add(line);
                    continue;
                }

                if (IsTableRow(line))
                {
                    FlushParagraph();
                    tableLines.Add(line);
                    continue;
                }

                if (tableLines.Count > 0)
                {
                    FlushTable();
                }

                paragraphLines.Add(line);
            }

            if (tableLines.Count > 0)
            {
                FlushTable();
            }

            if (inCodeBlock)
            {
                FlushCodeBlock();
            }

            if (paragraphLines.Count > 0)
            {
                FlushParagraph();
            }

            if (OutputDocument.Blocks.Count == 0)
            {
                OutputDocument.Blocks.Add(new Paragraph());
            }
        }

        private Paragraph CreateParagraphBlock(string text, Color textColor, Color codeTextColor, Color codeBgColor)
        {
            var paragraph = new Paragraph
            {
                Margin = new Thickness(0, 0, 0, 12)
            };

            var inlines = ParseInlineMarkdown(text, textColor, codeTextColor, codeBgColor);
            foreach (var inline in inlines)
            {
                paragraph.Inlines.Add(inline);
            }

            return paragraph;
        }

        private static bool IsTableRow(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return false;
            }

            var trimmed = line.Trim();
            return trimmed.Contains('|') && trimmed.Count(c => c == '|') >= 2;
        }

        private static bool IsSeparatorCell(string cell)
        {
            var trimmed = cell.Trim();
            if (trimmed.Length == 0)
            {
                return false;
            }

            if (trimmed.StartsWith(":"))
            {
                trimmed = trimmed.Substring(1);
            }

            if (trimmed.EndsWith(":"))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 1);
            }

            return trimmed.Length > 0 && trimmed.All(c => c == '-');
        }

        private Table? CreateTableBlock(System.Collections.Generic.List<string> rawLines, Color textColor, Color codeBgColor, Color borderColor, bool isDark)
        {
            if (rawLines.Count < 2)
            {
                return null;
            }

            var rows = rawLines
                .Select(ParseTableCells)
                .Where(cells => cells.Count > 0)
                .ToList();

            if (rows.Count < 2)
            {
                return null;
            }

            var separatorRowIndex = rows.FindIndex(row => row.All(IsSeparatorCell));
            if (separatorRowIndex != 1)
            {
                return null;
            }

            var columnCount = rows.Max(r => r.Count);
            if (columnCount == 0)
            {
                return null;
            }

            var table = new Table
            {
                CellSpacing = 0,
                Background = Brushes.Transparent
            };

            for (var i = 0; i < columnCount; i++)
            {
                table.Columns.Add(new TableColumn());
            }

            var headerGroup = new TableRowGroup();
            headerGroup.Rows.Add(CreateTableRow(rows[0], columnCount, textColor, new SolidColorBrush(codeBgColor), borderColor, true));
            table.RowGroups.Add(headerGroup);

            var bodyGroup = new TableRowGroup();
            for (var i = 2; i < rows.Count; i++)
            {
                var rowBackground = (i % 2 == 0)
                    ? new SolidColorBrush(isDark ? Color.FromRgb(0x22, 0x22, 0x22) : Color.FromRgb(0xFB, 0xFB, 0xFB))
                    : Brushes.Transparent;
                bodyGroup.Rows.Add(CreateTableRow(rows[i], columnCount, textColor, rowBackground, borderColor, false));
            }
            table.RowGroups.Add(bodyGroup);

            return table;
        }

        private TableRow CreateTableRow(System.Collections.Generic.IReadOnlyList<string> cells, int columnCount, Color textColor, Brush background, Color borderColor, bool isHeader)
        {
            var row = new TableRow();

            for (var i = 0; i < columnCount; i++)
            {
                var cellText = i < cells.Count ? cells[i] : string.Empty;
                var paragraph = new Paragraph
                {
                    Margin = new Thickness(0),
                    LineHeight = 20
                };

                foreach (var inline in ParseInlineMarkdown(cellText, textColor, _currentTheme == "dark" ? DarkCodeText : LightCodeText, _currentTheme == "dark" ? DarkCodeBg : LightCodeBg))
                {
                    if (isHeader && inline is System.Windows.Documents.Run headerRun)
                    {
                        paragraph.Inlines.Add(new Bold(new System.Windows.Documents.Run(headerRun.Text)) { Foreground = headerRun.Foreground });
                    }
                    else
                    {
                        paragraph.Inlines.Add(inline);
                    }
                }

                if (paragraph.Inlines.Count == 0)
                {
                    paragraph.Inlines.Add(new System.Windows.Documents.Run(string.Empty));
                }

                var cell = new TableCell(paragraph)
                {
                    Padding = new Thickness(10, 6, 10, 6),
                    BorderBrush = new SolidColorBrush(borderColor),
                    BorderThickness = new Thickness(0.5),
                    Background = background
                };

                row.Cells.Add(cell);
            }

            return row;
        }

        private static System.Collections.Generic.List<string> ParseTableCells(string line)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("|", StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(1);
            }
            if (trimmed.EndsWith("|", StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 1);
            }

            return trimmed.Split('|').Select(cell => cell.Trim()).ToList();
        }

        private Section CreateCodeBlock(string code, string language, Color bgColor, Color codeColor, Color textColor)
        {
            var section = new Section
            {
                Margin = new Thickness(0, 8, 0, 8),
                Padding = new Thickness(0),
            };

            // Language label if present
            if (!string.IsNullOrWhiteSpace(language))
            {
                var langPara = new Paragraph(new System.Windows.Documents.Run(language))
                {
                    FontFamily = new FontFamily("Inter, Segoe UI Variable, Segoe UI"),
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x80, 0x80, 0x80)),
                    Margin = new Thickness(0, 0, 0, 4),
                    Padding = new Thickness(12, 4, 12, 0),
                    Background = new SolidColorBrush(bgColor),
                };
                section.Blocks.Add(langPara);
            }

            var codePara = new Paragraph
            {
                FontFamily = new FontFamily("JetBrains Mono, Cascadia Code, Consolas, Courier New"),
                FontSize = 13,
                Background = new SolidColorBrush(bgColor),
                Foreground = new SolidColorBrush(codeColor),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0),
                LineHeight = 20,
            };

            codePara.Inlines.Add(new System.Windows.Documents.Run(code.TrimEnd()));
            section.Blocks.Add(codePara);

            return section;
        }

        private Inline[] ParseInlineMarkdown(string text, Color textColor, Color codeTextColor, Color codeBgColor)
        {
            var inlines = new System.Collections.Generic.List<Inline>();

            // Pattern matches: **bold**, *italic*, `code`, __bold__, _italic_
            var pattern = @"(\*\*(.+?)\*\*)|(__(.+?)__)|(\*(.+?)\*)|(_([^_]+)_)|(`([^`]+)`)";
            var lastIndex = 0;

            foreach (Match match in Regex.Matches(text, pattern))
            {
                // Add text before match
                if (match.Index > lastIndex)
                {
                    var before = text.Substring(lastIndex, match.Index - lastIndex);
                    inlines.AddRange(ParseNewlines(before, textColor));
                }

                // Determine match type and create inline
                if (match.Groups[2].Success) // **bold**
                {
                    inlines.Add(new Bold(new System.Windows.Documents.Run(match.Groups[2].Value))
                    {
                        Foreground = new SolidColorBrush(textColor)
                    });
                }
                else if (match.Groups[4].Success) // __bold__
                {
                    inlines.Add(new Bold(new System.Windows.Documents.Run(match.Groups[4].Value))
                    {
                        Foreground = new SolidColorBrush(textColor)
                    });
                }
                else if (match.Groups[6].Success) // *italic*
                {
                    inlines.Add(new Italic(new System.Windows.Documents.Run(match.Groups[6].Value))
                    {
                        Foreground = new SolidColorBrush(textColor)
                    });
                }
                else if (match.Groups[8].Success) // _italic_
                {
                    inlines.Add(new Italic(new System.Windows.Documents.Run(match.Groups[8].Value))
                    {
                        Foreground = new SolidColorBrush(textColor)
                    });
                }
                else if (match.Groups[10].Success) // `code`
                {
                    var codeRun = new System.Windows.Documents.Run(match.Groups[10].Value)
                    {
                        FontFamily = new FontFamily("JetBrains Mono, Cascadia Code, Consolas, Courier New"),
                        Foreground = new SolidColorBrush(codeTextColor),
                        Background = new SolidColorBrush(codeBgColor),
                    };
                    inlines.Add(codeRun);
                }

                lastIndex = match.Index + match.Length;
            }

            // Add remaining text
            if (lastIndex < text.Length)
            {
                var remaining = text.Substring(lastIndex);
                inlines.AddRange(ParseNewlines(remaining, textColor));
            }

            return inlines.ToArray();
        }

        private Inline[] ParseNewlines(string text, Color textColor)
        {
            var inlines = new System.Collections.Generic.List<Inline>();
            var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    inlines.Add(new LineBreak());
                }
                if (!string.IsNullOrEmpty(lines[i]))
                {
                    inlines.Add(new System.Windows.Documents.Run(lines[i]) { Foreground = new SolidColorBrush(textColor) });
                }
            }

            return inlines.ToArray();
        }

        private void UpdateCharCount()
        {
            CharCountText.Text = $"{_fullText.Length:N0} characters";
        }

        private void ScrollToEnd()
        {
            try
            {
                var last = OutputViewer.Document?.Blocks.LastBlock;
                last?.BringIntoView();
            }
            catch
            {
                // Ignore scroll errors
            }
        }

        private void CopyButton_Click(object sender, RoutedEventArgs e)
        {
            CopyToClipboard();
        }

        private void WrapButton_Click(object sender, RoutedEventArgs e)
        {
            _wordWrapEnabled = !_wordWrapEnabled;
            OutputViewer.HorizontalScrollBarVisibility = _wordWrapEnabled 
                ? ScrollBarVisibility.Disabled 
                : ScrollBarVisibility.Auto;
        }

        private void Copy_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            CopyToClipboard();
        }

        private void Close_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            Close();
        }

        private void CopyToClipboard()
        {
            try
            {
                var text = _fullText.ToString();
                if (!string.IsNullOrEmpty(text))
                {
                    Clipboard.SetText(text);
                    
                    // Brief visual feedback
                    var originalText = CharCountText.Text;
                    CharCountText.Text = "✓ Copied to clipboard";
                    var timer = new System.Windows.Threading.DispatcherTimer
                    {
                        Interval = TimeSpan.FromSeconds(1.5)
                    };
                    timer.Tick += (s, e) =>
                    {
                        CharCountText.Text = originalText;
                        timer.Stop();
                    };
                    timer.Start();
                }
            }
            catch
            {
                // Clipboard operation failed
            }
        }
    }
}
