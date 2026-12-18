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
    private const float TableMaxHeight = 330;
    private const float ScrollBarWidth = 20;
    private const float CycleWidth = 50;
    private const float FromWidth = 100;
    private const float DaysWidth = 55;
    private const float DryFromWidth = 160;
    private const float DryDaysWidth = 70;

    private readonly Dialogs _dialogs;
    private readonly StockInputs _inputs;

    public HelpDialogs(Dialogs d, StockInputs i)
    {
        _dialogs = d;
        _inputs = i;
    }

    public void ShowHelp(WeatherStats s)
    {
        var content = Ui.Box("HelpContent");
        content.style.width = 660;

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
        _dialogs.Show("Reading the timeline", content);
    }

    public void ShowTip(GameModeValues effective, WeatherStats s)
    {
        var content = Ui.Box("TipContent");
        content.style.width = 520;

        Paragraph(content, "TipIntro",
            "“Chance of badtide” is only the starting point. Before each dry season the game looks at how many of the same hazard came in a row. If one more would make that run less than 5% likely, it halves the chance of another. Under 2.5%, it rules another out. Droughts from before badtides can start count toward the run.");
        Heading(content, "With this difficulty");
        foreach (var item in WeatherTexts.StreakTips(effective, s))
        {
            Bullet(content, item);
        }
        Heading(content, "Early lengths count each hazard on its own");
        Paragraph(content, "TipEarlyLengths", WeatherTexts.EarlyLengthsTip(effective, s));
        _dialogs.Show("Tip: the game breaks up long streaks", content);
    }

    // Marks the striped swatch in the part lists.
    private static readonly object MixMarker = new();

    private VisualElement BuildTable(WeatherStats s)
    {
        var table = Ui.Box("HelpTable");
        table.style.marginTop = 8;
        table.style.backgroundColor = Ui.Panel;
        Vis.Border(table, Ui.Frame, 2, 4);

        var header = Row("HelpTableHeader", "Cycle", "Temperate from", "Days", "Dry season from (range)", "Avg days", "Drought / badtide");
        header.style.backgroundColor = new Color(0x62 / 255f, 0x53 / 255f, 0x42 / 255f, 1f);
        header.style.paddingRight = ScrollBarWidth;
        foreach (var cell in header.Children().OfType<Label>())
        {
            cell.style.unityFontStyleAndWeight = FontStyle.Bold;
        }
        table.Add(header);

        var scroll = _inputs.Scroll("HelpTableScroll");
        scroll.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
        scroll.style.maxHeight = TableMaxHeight;
        var rows = WeatherTexts.HelpRows(s);
        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var row = Row("HelpTableRow" + i, r.Cycle, r.From, r.Days, r.DryFrom, r.DryDays, r.Hazards);
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = Vis.Alpha(Color.white, 0.08f);
            if (r.DryDays.Length == 0)
            {
                // The sentence "No dry season this cycle" replaces the last three cells.
                var sentence = (Label)row.ElementAt(3);
                sentence.style.unityTextAlign = TextAnchor.UpperLeft;
                sentence.style.whiteSpace = WhiteSpace.NoWrap;
            }
            scroll.Add(row);
        }
        table.Add(scroll);
        return table;
    }

    // Six cells: the first five have fixed widths and the right four are right-aligned; the last takes the rest.
    private static VisualElement Row(string name, string cycle, string from, string days, string dryFrom, string dryDays, string hazards)
    {
        var row = Ui.Row(name);
        row.Add(Cell(name + "Cycle", cycle, CycleWidth, false));
        row.Add(Cell(name + "From", from, FromWidth, true));
        row.Add(Cell(name + "Days", days, DaysWidth, true));
        row.Add(Cell(name + "DryFrom", dryFrom, DryFromWidth, true));
        row.Add(Cell(name + "DryDays", dryDays, DryDaysWidth, true));
        var last = Cell(name + "Hazards", hazards, 0, false);
        last.style.flexGrow = 1;
        last.style.flexBasis = 0;
        last.style.whiteSpace = WhiteSpace.Normal;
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
        cell.style.whiteSpace = WhiteSpace.NoWrap;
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
        var item = Ui.Row("HelpBullet" + parent.childCount);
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
            var flow = Ui.Row("HelpBulletFlow" + parent.childCount);
            flow.style.flexWrap = Wrap.Wrap;
            flow.style.flexShrink = 1;
            flow.style.flexGrow = 1;
            foreach (var part in parts)
            {
                if (part is string words)
                {
                    foreach (var word in words.Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
                    {
                        var label = Vis.Text("HelpWord" + flow.childCount, word, TextSize);
                        label.style.marginRight = 4;
                        flow.Add(label);
                    }
                }
                else
                {
                    var swatch = Vis.Swatch("HelpSwatch" + flow.childCount, 12, part is Color color ? color : Ui.Drought);
                    if (part == MixMarker)
                    {
                        Vis.PaintDry(swatch, true, true);
                    }
                    swatch.style.marginTop = 4;
                    swatch.style.marginRight = 4;
                    flow.Add(swatch);
                }
            }
            item.Add(flow);
        }
        parent.Add(item);
    }
}
