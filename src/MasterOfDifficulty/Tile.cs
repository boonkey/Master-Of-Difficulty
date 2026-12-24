using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The parts the tiles above the timeline share.
internal static class Tile
{
    public static VisualElement Frame(string name, float basis, float grow)
    {
        var tile = Ui.Box(name);
        tile.style.flexGrow = grow;
        tile.style.flexShrink = 1;
        tile.style.flexBasis = basis;
        tile.style.minWidth = 0;
        tile.style.marginRight = 12;
        tile.style.marginBottom = 12;
        tile.style.backgroundColor = Ui.Panel2;
        tile.style.overflow = Overflow.Hidden;
        Ui.Border(tile, Ui.Frame, 2, 4);
        Ui.Padding(tile, 8, 12);
        return tile;
    }

    public static Label AddNote(VisualElement parent, string name, string text = "")
    {
        var note = Ui.PlainText(name, text, 12, Ui.Mute);
        parent.Add(note);
        return note;
    }

    // The last line: how it compares with the saved difficulty.
    public static Label AddComparison(VisualElement parent, string name)
    {
        var comparison = AddNote(parent, name);
        comparison.style.marginTop = 2;
        return comparison;
    }
}

// The large number of a tile with its unit.
internal sealed class TileValue
{
    private readonly Label _number;
    private readonly Label _unit;

    public TileValue(VisualElement parent, string name)
    {
        var row = Ui.Row(name + "Row");
        row.style.alignItems = Align.FlexEnd;
        _number = Ui.PlainText(name, "", 22);
        _number.style.flexShrink = 1;
        _unit = Ui.PlainText(name + "Unit", "", 13, Ui.Mute);
        _unit.style.marginLeft = 4;
        _unit.style.marginBottom = 3;
        _unit.style.flexShrink = 0;
        row.Add(_number);
        row.Add(_unit);
        parent.Add(row);
    }

    public void Show(string number, string unit)
    {
        _number.text = number;
        _unit.text = unit;
        Ui.Show(_unit, unit.Length > 0);
    }
}

// A heading, a value, what it means, and how it compares.
internal sealed class TileFigure
{
    private readonly TileValue _value;
    private readonly Label _detail;
    private readonly Label _comparison;

    public TileFigure(VisualElement parent, string name, string heading)
    {
        Tile.AddNote(parent, name + "Label", heading);
        _value = new TileValue(parent, name + "Value");
        _detail = Tile.AddNote(parent, name + "Sub");
        _comparison = Tile.AddComparison(parent, name + "Compare");
    }

    public void Show(string number, string unit, string detail, string comparison)
    {
        _value.Show(number, unit);
        _detail.text = detail;
        Ui.Show(_detail, detail.Length > 0);
        _comparison.text = comparison;
    }
}
