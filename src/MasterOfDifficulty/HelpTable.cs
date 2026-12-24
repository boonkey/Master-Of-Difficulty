using System.Collections.Generic;
using System.Linq;
using MasterOfDifficulty.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The table under "Reading the timeline": one row per cycle.
internal static class HelpTable
{
    // The five columns of fixed width; the hazards take the rest. Text wraps inside its cell.
    private static readonly (string Name, string Heading, float Width, bool Right)[] Columns =
    {
        ("Cycle", "Table.Cycle", 62, false),
        ("From", "Table.TemperateFrom", 115, true),
        ("Days", "Table.Days", 60, true),
        ("DryFrom", "Table.DryFrom", 190, true),
        ("DryDays", "Table.AvgDays", 75, true),
    };

    public static VisualElement Build(IReadOnlyList<HelpRow> rows, Texts texts)
    {
        var table = Ui.Box("HelpTable");
        table.style.marginTop = 8;
        table.style.backgroundColor = Ui.Panel;
        Ui.Border(table, Ui.Frame, 2, 4);
        table.Add(Header(texts));
        for (var i = 0; i < rows.Count; i++)
        {
            table.Add(CycleRow("HelpTableRow" + i, rows[i]));
        }
        return table;
    }

    private static VisualElement Header(Texts texts)
    {
        var header = Row("HelpTableHeader", Columns.Select(column => texts.T(column.Heading)).ToArray(),
            Cell("HelpTableHeaderHazards", texts.T("Table.Hazards"), 0, false));
        header.style.backgroundColor = Ui.Hex(0x62, 0x53, 0x42);
        foreach (var cell in header.Children())
        {
            cell.style.unityFontStyleAndWeight = FontStyle.Bold;
        }
        return header;
    }

    private static VisualElement CycleRow(string name, HelpRow cycle)
    {
        var row = Row(name, new[] { cycle.Cycle, cycle.From, cycle.Days, cycle.DryFrom, cycle.DryDays },
            HazardLines(name, cycle.Hazards));
        row.style.borderBottomWidth = 1;
        row.style.borderBottomColor = Ui.Alpha(Color.white, 0.08f);
        // Without a dry season its first cell holds a sentence, not a number.
        if (cycle.DryDays.Length == 0)
        {
            row.Q(name + "DryFrom").style.unityTextAlign = TextAnchor.UpperLeft;
        }
        return row;
    }

    private static VisualElement Row(string name, string[] cells, VisualElement last)
    {
        var row = Ui.Row(name);
        foreach (var (column, text) in Columns.Zip(cells, (column, text) => (column, text)))
        {
            row.Add(Cell(name + column.Name, text, column.Width, column.Right));
        }
        Ui.Fill(last);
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
            lines.Add(HazardLine(name, i, hazards[i]));
        }
        return lines;
    }

    private static VisualElement HazardLine(string name, int index, HazardText hazard)
    {
        var line = Ui.Row(name + "Hazard" + index);
        var square = Ui.Swatch(name + "HazardSquare" + index, 12, Ui.HazardColor(hazard.Hazard));
        square.style.marginTop = 10;
        square.style.marginLeft = 8;
        line.Add(square);
        var text = Cell(name + "HazardText" + index, hazard.Text, 0, false);
        text.style.flexShrink = 1;
        text.style.paddingLeft = 4;
        line.Add(text);
        return line;
    }

    // A width of 0 leaves it to the text.
    private static Label Cell(string name, string text, float width, bool right)
    {
        var cell = Ui.PlainText(name, text, 13);
        if (width > 0)
        {
            cell.style.width = width;
            cell.style.flexShrink = 0;
        }
        cell.style.unityTextAlign = right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        Ui.Padding(cell, 6, 8);
        return cell;
    }
}
