using System.Linq;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ClassIsland.Views.SettingPages;

public partial class AboutSettingsPage
{
    private const double WideTilesWidth = 760;
    private const double SingleColumnTilesWidth = 340;
    private const double CompactCreditsWidth = 520;
    private const double NarrowHeroWidth = 600;
    private const int PairedCreditCellCount = 6;

    private int _tileColumns = -1;
    private bool? _heroNarrow;
    private bool? _creditsTwoColumns;

    // 寄语拆成最多两段，每段再拆成“逗号前 / 逗号后”两个分句
    private readonly (string First, string? Second, string Joiner)[] _dedicationParagraphs;

    /// <summary>
    /// 按内容区宽度调整排版：链接卡列数、鸣谢网格列数、头像叠放显隐、头部形态。
    /// 阈值与设计稿一致（760 / 340 / 520 / 600），Avalonia 没有容器查询，所以在这里手动切换。
    /// </summary>
    private void UpdateResponsiveLayout(double width)
    {
        var columns = ResolveTileColumns(width);
        if (columns != _tileColumns)
        {
            _tileColumns = columns;
            TilesGrid.Columns = columns;
        }

        var useTwoColumnCredits = width >= CompactCreditsWidth;
        ContributorStack.IsVisible = useTwoColumnCredits;
        UpdateCreditsLayout(useTwoColumnCredits);

        UpdateHeroLayout(width < NarrowHeroWidth);
        UpdateDedicationLayout(width);
    }

    private static int ResolveTileColumns(double width)
    {
        if (width >= WideTilesWidth)
        {
            return 4;
        }

        return width >= SingleColumnTilesWidth ? 2 : 1;
    }

    private static (string First, string? Second, string Joiner)[] SplitDedication(string text)
    {
        var sentences = Regex.Split(text.Trim(), @"(?<=[。！？.!?])\s*")
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToArray();
        if (sentences.Length > 2)
        {
            sentences = [sentences[0], string.Join("", sentences.Skip(1))];
        }

        return sentences.Select(SplitSentenceClauses).ToArray();
    }

    private static (string First, string? Second, string Joiner) SplitSentenceClauses(string sentence)
    {
        var index = sentence.IndexOfAny(['，', ',']);
        if (index < 0 || index >= sentence.Length - 1)
        {
            return (sentence, null, "");
        }

        var first = sentence[..(index + 1)];
        var second = sentence[(index + 1)..].TrimStart();
        var joiner = char.IsAscii(sentence[index]) ? " " : "";
        return (first, second, joiner);
    }

    /// <summary>
    /// 一行放得下就一行；放不下就在逗号处断成两行，而不是在分句中间断开。
    /// </summary>
    private void UpdateDedicationLayout(double width)
    {
        TextBlock[] blocks = [DedicationLine1, DedicationLine2];
        for (var i = 0; i < blocks.Length; i++)
        {
            var block = blocks[i];
            if (i >= _dedicationParagraphs.Length)
            {
                block.IsVisible = false;
                continue;
            }

            block.IsVisible = true;
            ApplyDedicationLine(block, _dedicationParagraphs[i], width);
        }
    }

    private static void ApplyDedicationLine(TextBlock block, (string First, string? Second, string Joiner) paragraph, double width)
    {
        if (paragraph.Second == null)
        {
            block.TextWrapping = TextWrapping.Wrap;
            block.Text = paragraph.First;
            return;
        }

        block.TextWrapping = TextWrapping.NoWrap;
        block.Text = paragraph.First + paragraph.Joiner + paragraph.Second;
        block.Measure(Size.Infinity);
        if (block.DesiredSize.Width > width)
        {
            block.Text = paragraph.First + "\n" + paragraph.Second;
            block.TextWrapping = TextWrapping.Wrap;
        }
    }

    private void UpdateCreditsLayout(bool twoColumns)
    {
        if (_creditsTwoColumns == twoColumns)
        {
            return;
        }

        _creditsTwoColumns = twoColumns;
        Border[] cells = [CreditInspired, CreditTheme, CreditFont, CreditWeather, CreditServer, CreditServices, CreditSpecial, CreditTesting];
        if (twoColumns)
        {
            ApplyTwoColumnCreditsLayout(cells);
        }
        else
        {
            ApplySingleColumnCreditsLayout(cells);
        }
    }

    private void ApplyTwoColumnCreditsLayout(Border[] cells)
    {
        CreditsGrid.ColumnDefinitions = new ColumnDefinitions("*,*");
        CreditsGrid.RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto");

        for (var i = 0; i < PairedCreditCellCount; i++)
        {
            var col = i % 2;
            PlaceCreditCell(cells[i], row: i / 2, column: col, columnSpan: 1, rightDivider: col == 0, bottomDivider: true);
        }

        PlaceCreditCell(cells[6], row: 3, column: 0, columnSpan: 2, rightDivider: false, bottomDivider: true);
        PlaceCreditCell(cells[7], row: 4, column: 0, columnSpan: 2, rightDivider: false, bottomDivider: false);
    }

    private void ApplySingleColumnCreditsLayout(Border[] cells)
    {
        CreditsGrid.ColumnDefinitions = new ColumnDefinitions("*");
        CreditsGrid.RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,Auto,Auto");

        var lastRow = cells.Length - 1;
        for (var i = 0; i < cells.Length; i++)
        {
            PlaceCreditCell(cells[i], row: i, column: 0, columnSpan: 1, rightDivider: false, bottomDivider: i < lastRow);
        }
    }

    private static void PlaceCreditCell(Border cell, int row, int column, int columnSpan, bool rightDivider, bool bottomDivider)
    {
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        Grid.SetColumnSpan(cell, columnSpan);
        // 分隔线画在格子自己的边框上：左列格子右侧一条，除最后一行外下方一条
        cell.BorderThickness = new Thickness(0, 0, rightDivider ? 1 : 0, bottomDivider ? 1 : 0);
    }

    /// <summary>窄于 600 时头部缩小图标与字号，版本按钮换到第二行。</summary>
    private void UpdateHeroLayout(bool narrow)
    {
        if (_heroNarrow == narrow)
        {
            return;
        }

        _heroNarrow = narrow;
        if (narrow)
        {
            ApplyHeroLayout(logoSize: 56, logoRightMargin: 14, wordFontSize: 24, wordLineHeight: 30,
                versionRow: 1, versionColumn: 0, versionColumnSpan: 3, versionMargin: new Thickness(0, 16, 0, 0));
        }
        else
        {
            ApplyHeroLayout(logoSize: 72, logoRightMargin: 20, wordFontSize: 28, wordLineHeight: 36,
                versionRow: 0, versionColumn: 2, versionColumnSpan: 1, versionMargin: new Thickness(16, 0, 0, 0));
        }
    }

    private void ApplyHeroLayout(double logoSize, double logoRightMargin, double wordFontSize, double wordLineHeight,
        int versionRow, int versionColumn, int versionColumnSpan, Thickness versionMargin)
    {
        LogoBorder.Width = logoSize;
        LogoBorder.Height = logoSize;
        LogoBorder.Margin = new Thickness(0, 0, logoRightMargin, 0);
        WordText.FontSize = wordFontSize;
        WordText.LineHeight = wordLineHeight;
        Grid.SetRow(VersionButton, versionRow);
        Grid.SetColumn(VersionButton, versionColumn);
        Grid.SetColumnSpan(VersionButton, versionColumnSpan);
        VersionButton.Margin = versionMargin;
    }
}
