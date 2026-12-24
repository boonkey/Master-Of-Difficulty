using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// One difficulty in the side column: a grip (customs only), the clickable part with the name, and the star.
// It shows the state it was built with; a change builds new rows.
internal sealed class EntryRow
{
    public const float Gap = 4;
    private const float IconSize = 18;
    private static readonly Color StarOff = new(1f, 1f, 1f, 0.38f);

    private readonly Entry _entry;
    private readonly DifficultyEditor _editor;
    private readonly ITooltipRegistrar _tooltips;
    private readonly Texts _texts;

    public EntryRow(Entry entry, DifficultyEditor editor, ITooltipRegistrar tooltips, Texts texts)
    {
        _entry = entry;
        _editor = editor;
        _tooltips = tooltips;
        _texts = texts;

        Root = Ui.Row("Row_" + entry.Id);
        Root.style.alignItems = Align.Center;
        Root.style.marginBottom = Gap;
        Root.style.flexShrink = 0;
        if (!entry.IsPreset)
        {
            Root.Add(Ui.IconBox("Grip_" + entry.Id, Sized(Icons.Grip(), 10, 16), Ui.Mute, 22, 40));
        }
        Item = BuildItem(selected: entry.Id == editor.Selected.Id);
        Root.Add(Item);
        Root.Add(BuildStar(filled: entry.Id == editor.StarredId));
    }

    public VisualElement Root { get; }

    // The clickable part.
    public VisualElement Item { get; }

    private VisualElement BuildItem(bool selected)
    {
        var item = Ui.Row("Entry_" + _entry.Id);
        Ui.Fill(item);
        item.style.minWidth = 0;
        item.style.alignItems = Align.Center;
        Ui.Padding(item, 7, 10);
        Ui.Border(item, selected ? Ui.Frame : Color.clear, 2, 4);
        item.style.backgroundColor = selected ? Ui.Green : Color.clear;
        if (!selected)
        {
            Ui.OnHover(item, "Row", () => item.style.backgroundColor = Ui.Panel2, () => item.style.backgroundColor = Color.clear);
        }
        item.Add(BuildName());
        if (_entry.IsPreset)
        {
            item.Add(BuildLockedTag());
        }
        if (selected && _editor.IsDirty)
        {
            item.Add(BuildUnsavedDot());
        }
        return item;
    }

    private Label BuildName()
    {
        var name = Ui.PlainText("Name_" + _entry.Id, _entry.Name, 14);
        Ui.Fill(name);
        Ui.OneLine(name);
        name.style.minWidth = 0;
        name.pickingMode = PickingMode.Ignore;
        return name;
    }

    private Label BuildLockedTag()
    {
        var tag = Ui.Label("Locked_" + _entry.Id, _texts.T("Side.Locked"), 11, Ui.Mute);
        tag.style.marginLeft = 8;
        tag.style.flexShrink = 0;
        tag.style.paddingLeft = tag.style.paddingRight = 5;
        Ui.Border(tag, Ui.Line, 1, 4);
        tag.pickingMode = PickingMode.Ignore;
        return tag;
    }

    private VisualElement BuildUnsavedDot()
    {
        var dot = Ui.Swatch("Unsaved_" + _entry.Id, 8, Ui.Gold);
        dot.style.marginLeft = 8;
        Ui.Corners(dot, 4);
        _tooltips.Register(dot, _texts.T("Head.Unsaved"));
        return dot;
    }

    private VisualElement BuildStar(bool filled)
    {
        var star = Ui.IconBox("Star_" + _entry.Id, Sized(Icons.Star(filled), IconSize, IconSize), filled ? Ui.Gold : StarOff, 36, 36);
        if (!filled)
        {
            Ui.OnHover(star, "Star", () => star.style.color = Ui.Mute, () => star.style.color = StarOff);
        }
        // A press on the star is not the start of a drag; the click is the star's own and does not reach the row.
        star.RegisterCallback(ModLog.On<PointerDownEvent>("Press on a star", e => e.StopPropagation()));
        star.RegisterCallback(ModLog.On<ClickEvent>("Click on a star", e =>
        {
            e.StopPropagation();
            _editor.ToggleStar(_entry.Id);
        }));
        _tooltips.Register(star, filled ? _texts.T("Side.StarOn") : _texts.T("Side.StarOff"));
        return star;
    }

    private static VisualElement Sized(VisualElement icon, float width, float height)
    {
        Ui.Size(icon, width, height);
        return icon;
    }
}
