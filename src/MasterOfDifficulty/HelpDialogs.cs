using System.Linq;
using MasterOfDifficulty.Core;
using UnityEngine;
using UnityEngine.UIElements;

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

    private readonly Dialogs _dialogs;
    private readonly StockInputs _inputs;

    public HelpDialogs(Dialogs d, StockInputs i)
    {
        _dialogs = d;
        _inputs = i;
    }

    public void ShowHelp(WeatherStats s)
    {
        var scroll = NewScroll("HelpScroll");
        var content = scroll.contentContainer;

        // Parts are plain text or a colour square placed in front of the next word.
        Bullet(content, "Each cycle is a ", Ui.Temperate,
            "temperate season followed by a dry season. Blocks are drawn at their average length, so the edges are the expected change-over days.");
        Bullet(content, "A dry season is ", Ui.Drought, "orange when it can only be a drought, ", Ui.Badtide,
            "red when it can only be a badtide, and ", MixMarker,
            "striped when it could be either. Hover it for the chance of each. The chance is the real one for that cycle, after the game's streak rule (see Tip).");
        Bullet(content, "Early droughts and badtides are shorter. Each hazard counts its own: “3rd drought” is the third drought of the game, however many badtides came between. Once badtides start, droughts reach full length later than the cycle number suggests.");
        Bullet(content, "The thin lines under the bar run from the earliest to the latest day that season could start. They widen as the random lengths add up.");
        Bullet(content, "Hover a block for its numbers, or see every cycle below. Days are game days, starting at day 1. Lengths and “which drought” are what most games see in that cycle.");

        content.Add(BuildTable(s));
        _dialogs.Show("Reading the timeline", scroll);
    }

    public void ShowTip(GameModeValues effective, WeatherStats s)
    {
        var scroll = NewScroll("TipScroll");
        var content = scroll.contentContainer;

        Paragraph(content, "TipIntro",
            "“Chance of badtide” is only the starting point. Before each dry season the game looks at how many of the same hazard came in a row. If one more would make that run less than 5% likely, it halves the chance of another. Under 2.5%, it rules another out. Droughts from before badtides can start count toward the run.");
        Heading(content, "With this difficulty");
        foreach (var item in WeatherTexts.StreakTips(effective, s))
        {
            Bullet(content, item);
        }
        Heading(content, "Early lengths count each hazard on its own");
        Paragraph(content, "TipEarlyLengths", WeatherTexts.EarlyLengthsTip(effective, s));
        _dialogs.Show("Tip: the game breaks up long streaks", scroll);
    }

    // The one scroll view of a dialog: texts and table together, so title and Close stay on screen.
    private ScrollView NewScroll(string name)
    {
        var scroll = _inputs.Scroll(name);
        scroll.style.width = ContentWidth;
        scroll.style.maxHeight = ContentMaxHeight;
        return scroll;
    }

    // Marks the striped swatch in the part lists.
    private static readonly object MixMarker = new();

    private static VisualElement BuildTable(WeatherStats s)
    {
        var table = Ui.Box("HelpTable");
        table.style.marginTop = 8;
        table.style.backgroundColor = Ui.Panel;
        Vis.Border(table, Ui.Frame, 2, 4);

        var header = Row("HelpTableHeader", "Cycle", "Temperate from", "Days", "Dry season from (range)", "Avg days", "Drought / badtide", false);
        header.style.backgroundColor = new Color(0x62 / 255f, 0x53 / 255f, 0x42 / 255f, 1f);
        foreach (var cell in header.Children().OfType<Label>())
        {
            cell.style.unityFontStyleAndWeight = FontStyle.Bold;
        }
        table.Add(header);

        var rows = WeatherTexts.HelpRows(s);
        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var row = Row("HelpTableRow" + i, r.Cycle, r.From, r.Days, r.DryFrom, r.DryDays, r.Hazards, true);
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = Vis.Alpha(Color.white, 0.08f);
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
        string hazards, bool colored)
    {
        var row = Ui.Row(name);
        row.Add(Cell(name + "Cycle", cycle, CycleWidth, false));
        row.Add(Cell(name + "From", from, FromWidth, true));
        row.Add(Cell(name + "Days", days, DaysWidth, true));
        row.Add(Cell(name + "DryFrom", dryFrom, DryFromWidth, true));
        row.Add(Cell(name + "DryDays", dryDays, DryDaysWidth, true));
        VisualElement last;
        if (colored)
        {
            // One line per hazard, a colour square in front: the hazards are separated by two non-breaking spaces.
            last = Ui.Box(name + "Hazards");
            var parts = hazards.Split(new[] { "\u00a0\u00a0" }, System.StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < parts.Length; i++)
            {
                var line = Ui.Row(name + "Hazard" + i);
                var color = parts[i].EndsWith("drought)", System.StringComparison.Ordinal) ? Ui.Drought : parts[i].EndsWith("badtide)", System.StringComparison.Ordinal) ? Ui.Badtide : (Color?)null;
                if (color is { } c)
                {
                    var square = Vis.Swatch(name + "HazardSquare" + i, 12, c);
                    square.style.marginTop = 10;
                    square.style.marginLeft = 8;
                    line.Add(square);
                }
                var text = Cell(name + "HazardText" + i, parts[i], 0, false);
                text.style.flexShrink = 1;
                text.style.paddingLeft = 4;
                line.Add(text);
                last.Add(line);
            }
        }
        else
        {
            last = Cell(name + "Hazards", hazards, 0, false);
        }
        last.style.flexGrow = 1;
        last.style.flexShrink = 1;
        last.style.flexBasis = 0;
        row.Add(last);
        return row;
    }

    private static Label Cell(string name, string text, float width, bool right)
    {
        var cell = Vis.Text(name, text, 13);
        if (width > 0)
        {
            cell.style.width = width;
            cell.style.flexShrink = 0;
        }
        cell.style.whiteSpace = WhiteSpace.Normal;
        cell.style.unityTextAlign = right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        Vis.Padding(cell, 6, 8);
        return cell;
    }

    private static void Heading(VisualElement parent, string text)
    {
        var heading = Vis.Text("HelpHeading" + parent.childCount, text, TextSize, Ui.Gold);
        heading.style.marginTop = 14;
        heading.style.marginBottom = 4;
        parent.Add(heading);
    }

    private static void Paragraph(VisualElement parent, string name, string text)
    {
        var paragraph = Vis.Text(name, text, TextSize);
        paragraph.style.marginBottom = 8;
        parent.Add(paragraph);
    }

    // A list item: a small dot, then text. Colour squares (Color) and the striped one go in front of the following word.
    private static void Bullet(VisualElement parent, params object[] parts)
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
        dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius =
            dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 2;
        item.Add(dot);

        if (parts.Length == 1 && parts[0] is string only)
        {
            var text = Vis.Text("HelpBulletText" + parent.childCount, only, TextSize);
            text.style.flexShrink = 1;
            text.style.flexGrow = 1;
            item.Add(text);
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
            foreach (var part in parts)
            {
                if (part is string words)
                {
                    foreach (var word in words.Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
                    {
                        var label = Vis.Text("HelpWord" + index + "_" + n++, word, TextSize);
                        label.style.marginRight = 4;
                        if (pending is not null)
                        {
                            var group = Ui.Row("HelpGroup" + index + "_" + n);
                            group.style.flexShrink = 0;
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
                else
                {
                    var swatch = Vis.Swatch("HelpSwatch" + index + "_" + n++, 12, part is Color color ? color : Ui.Drought);
                    if (part == MixMarker)
                    {
                        Vis.PaintDry(swatch, true, true);
                    }
                    swatch.style.marginTop = 4;
                    swatch.style.marginRight = 4;
                    pending = swatch;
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
}
