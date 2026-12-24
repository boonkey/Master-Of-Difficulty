using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MasterOfDifficulty.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Length = UnityEngine.UIElements.Length;

namespace MasterOfDifficulty;

// The "Reading the timeline" and "Tip" dialogs. Their content is built each time one opens, so nothing here
// lives on between openings.
internal sealed class HelpDialogs
{
    private const int TextSize = 14;
    // The dialog box is 900 wide with 45 padding, so content gets 810. All of it must fit a height of 460.
    private const float ContentWidth = 810;
    private const float ContentMaxHeight = 460;
    private const float CycleWidth = 62;
    private const float FromWidth = 115;
    private const float DaysWidth = 60;
    private const float DryFromWidth = 190;
    private const float DryDaysWidth = 75;

    // The colour markers a text can hold. Each becomes a square.
    private static readonly Regex Markers = new(@"(\[temperate\]|\[drought\]|\[badtide\]|\[mix\])");

    private readonly Dialogs _dialogs;
    private readonly StockInputs _inputs;
    private readonly Texts _texts;
    private readonly WeatherTexts _weather;

    public HelpDialogs(Dialogs dialogs, StockInputs inputs, Texts texts, WeatherTexts weather)
    {
        _dialogs = dialogs;
        _inputs = inputs;
        _texts = texts;
        _weather = weather;
    }

    public void ShowHelp(WeatherStats s)
    {
        var scroll = NewScroll("HelpScroll");
        var content = scroll.contentContainer;

        Bullet(content, _texts.T("Help.Cycle"));
        Bullet(content, _texts.T("Help.Colours"));
        Bullet(content, _texts.T("Help.Early"));
        Bullet(content, _texts.T("Help.Lines"));
        Bullet(content, _texts.T("Help.Hover"));

        content.Add(BuildTable(s));
        _dialogs.Show(_texts.T("Help.Title"), scroll);
    }

    public void ShowTip(GameModeValues effective, WeatherStats s)
    {
        var scroll = NewScroll("TipScroll");
        var content = scroll.contentContainer;

        Paragraph(content, "TipIntro", _texts.T("Tip.Intro"));
        Heading(content, _texts.T("Tip.WithThis"));
        foreach (var item in _weather.StreakTips(effective, s))
        {
            Bullet(content, item);
        }
        Heading(content, _texts.T("Tip.EarlyLengths"));
        Paragraph(content, "TipEarlyLengths", _weather.EarlyLengthsTip(effective, s));
        _dialogs.Show(_texts.T("Tip.Title"), scroll);
    }

    // The one scroll view of a dialog: texts and table together, so title and Close stay on screen.
    private ScrollView NewScroll(string name)
    {
        var scroll = _inputs.Scroll(name);
        scroll.style.width = ContentWidth;
        scroll.style.maxHeight = ContentMaxHeight;
        return scroll;
    }

    private VisualElement BuildTable(WeatherStats s)
    {
        var table = Ui.Box("HelpTable");
        table.style.marginTop = 8;
        table.style.backgroundColor = Ui.Panel;
        Ui.Border(table, Ui.Frame, 2, 4);

        var header = Row("HelpTableHeader", _texts.T("Table.Cycle"), _texts.T("Table.TemperateFrom"), _texts.T("Table.Days"),
            _texts.T("Table.DryFrom"), _texts.T("Table.AvgDays"),
            Cell("HelpTableHeaderHazards", _texts.T("Table.Hazards"), 0, false));
        header.style.backgroundColor = Ui.Hex(0x62, 0x53, 0x42);
        foreach (var cell in header.Children().OfType<Label>())
        {
            cell.style.unityFontStyleAndWeight = FontStyle.Bold;
        }
        table.Add(header);

        var rows = _weather.HelpRows(s);
        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var row = Row("HelpTableRow" + i, r.Cycle, r.From, r.Days, r.DryFrom, r.DryDays, HazardLines("HelpTableRow" + i, r.Hazards));
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = Ui.Alpha(Color.white, 0.08f);
            if (r.DryDays.Length == 0)
            {
                ((Label)row.ElementAt(3)).style.unityTextAlign = TextAnchor.UpperLeft;
            }
            table.Add(row);
        }
        return table;
    }

    // Six cells: the first five have fixed widths (the middle four right-aligned); the last takes the rest.
    // Text wraps inside its cell.
    private static VisualElement Row(string name, string cycle, string from, string days, string dryFrom, string dryDays,
        VisualElement last)
    {
        var row = Ui.Row(name);
        row.Add(Cell(name + "Cycle", cycle, CycleWidth, false));
        row.Add(Cell(name + "From", from, FromWidth, true));
        row.Add(Cell(name + "Days", days, DaysWidth, true));
        row.Add(Cell(name + "DryFrom", dryFrom, DryFromWidth, true));
        row.Add(Cell(name + "DryDays", dryDays, DryDaysWidth, true));
        last.style.flexGrow = 1;
        last.style.flexShrink = 1;
        last.style.flexBasis = 0;
        row.Add(last);
        return row;
    }

    // One line per hazard, a colour square in front.
    private static VisualElement HazardLines(string name, IReadOnlyList<HazardText> hazards)
    {
        var lines = Ui.Box(name + "Hazards");
        for (var i = 0; i < hazards.Count; i++)
        {
            var line = Ui.Row(name + "Hazard" + i);
            var square = Ui.Swatch(name + "HazardSquare" + i, 12, hazards[i].Hazard == Hazard.Drought ? Ui.Drought : Ui.Badtide);
            square.style.marginTop = 10;
            square.style.marginLeft = 8;
            line.Add(square);
            var text = Cell(name + "HazardText" + i, hazards[i].Text, 0, false);
            text.style.flexShrink = 1;
            text.style.paddingLeft = 4;
            line.Add(text);
            lines.Add(line);
        }
        return lines;
    }

    private static Label Cell(string name, string text, float width, bool right)
    {
        var cell = Ui.PlainText(name, text, 13);
        if (width > 0)
        {
            cell.style.width = width;
            cell.style.flexShrink = 0;
        }
        cell.style.whiteSpace = WhiteSpace.Normal;
        cell.style.unityTextAlign = right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        Ui.Padding(cell, 6, 8);
        return cell;
    }

    private static void Heading(VisualElement parent, string text)
    {
        var heading = Ui.PlainText("HelpHeading" + parent.childCount, text, TextSize, Ui.Gold);
        heading.style.marginTop = 14;
        heading.style.marginBottom = 4;
        parent.Add(heading);
    }

    private static void Paragraph(VisualElement parent, string name, string text)
    {
        var paragraph = Ui.PlainText(name, text, TextSize);
        paragraph.style.marginBottom = 8;
        parent.Add(paragraph);
    }

    // A list item: a small dot, then text. A colour marker such as [drought] becomes a square in front of the word
    // after it. Only our own texts come here, so a name the player typed is never read for markers.
    private static void Bullet(VisualElement parent, string text)
    {
        var index = parent.childCount;
        var item = Ui.Row("HelpBullet" + index);
        item.style.marginTop = item.style.marginBottom = 4;
        var dot = Ui.Box("HelpBulletDot" + parent.childCount);
        dot.style.width = dot.style.height = 4;
        dot.style.flexShrink = 0;
        dot.style.marginTop = 8;
        dot.style.marginLeft = 6;
        dot.style.marginRight = 10;
        dot.style.backgroundColor = Color.white;
        Ui.Corners(dot, 2);
        item.Add(dot);

        // Text at the even places, markers at the odd ones.
        var parts = Markers.Split(text);
        if (parts.Length == 1)
        {
            var label = Ui.PlainText("HelpBulletText" + parent.childCount, text, TextSize);
            label.style.flexShrink = 1;
            label.style.flexGrow = 1;
            item.Add(label);
        }
        else
        {
            // Text and squares in one wrapping row: each word is its own label so the line can break anywhere.
            // A square and the word after it form one group, so no line ends with a lone square.
            var flow = Ui.Row("HelpBulletFlow" + index);
            flow.style.flexWrap = Wrap.Wrap;
            flow.style.flexShrink = 1;
            flow.style.flexGrow = 1;
            VisualElement? pending = null;
            var n = 0;
            for (var p = 0; p < parts.Length; p++)
            {
                if (p % 2 == 1)
                {
                    pending = Square("HelpSwatch" + index + "_" + n++, parts[p]);
                    continue;
                }
                foreach (var word in parts[p].Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
                {
                    var label = Ui.PlainText("HelpWord" + index + "_" + n++, word, TextSize);
                    label.style.marginRight = 4;
                    Fit(label);
                    if (pending is not null)
                    {
                        var group = Ui.Row("HelpGroup" + index + "_" + n);
                        Fit(group);
                        group.Add(pending);
                        group.Add(label);
                        flow.Add(group);
                        pending = null;
                    }
                    else
                    {
                        flow.Add(label);
                    }
                }
            }
            if (pending is not null)
            {
                flow.Add(pending);
            }
            item.Add(flow);
        }
        parent.Add(item);
    }

    // Some languages have no spaces: a long run then wraps inside its own label instead of leaving the dialog.
    private static void Fit(VisualElement e)
    {
        e.style.maxWidth = new StyleLength(Length.Percent(100));
        e.style.flexShrink = 1;
    }

    private static VisualElement Square(string name, string marker)
    {
        var color = marker == "[temperate]" ? Ui.Temperate : marker == "[badtide]" ? Ui.Badtide : Ui.Drought;
        var square = Ui.Swatch(name, 12, color);
        if (marker == "[mix]")
        {
            Ui.PaintDry(square, true, true);
        }
        square.style.marginTop = 4;
        square.style.marginRight = 4;
        return square;
    }
}
