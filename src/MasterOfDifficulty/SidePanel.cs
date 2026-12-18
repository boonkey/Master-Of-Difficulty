using System;
using System.Collections.Generic;
using System.Text;
using MasterOfDifficulty.Core;
using Timberborn.CoreUI;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The side column: the original and custom lists (scrolling), the unreadable-files line, and the three buttons.
internal sealed class SidePanel
{
    private const float DragThreshold = 6;
    private const float DropLineHeight = 3;
    private const float RowGap = 4;
    private const float IconSize = 18;
    private const string EmptyText = "None yet. Pick any difficulty and press New copy.";
    private const string HintText = "Drag to reorder, or Alt + arrow keys.";

    private static readonly Color StarOff = new(1f, 1f, 1f, 0.38f);

    private readonly DifficultyEditor _editor;
    private readonly Dialogs _dialogs;
    private readonly ITooltipRegistrar _tooltips;

    private readonly ScrollView _scroll;
    private readonly VisualElement _stockList;
    private readonly VisualElement _customList;
    private readonly Label _empty;
    private readonly Label _hint;
    private readonly Button _delete;
    private readonly VisualElement _dropLine;

    // The row elements of the customs, in order, and the clickable part of every row by entry id.
    private readonly List<VisualElement> _customRows = new();
    private readonly Dictionary<string, VisualElement> _items = new();

    private string? _signature;
    private Drag? _drag;
    private bool _staleDuringDrag;
    private bool _suppressClick;

    private sealed class Drag
    {
        public Drag(string id, int pointerId, int button, float startY)
        {
            Id = id;
            PointerId = pointerId;
            Button = button;
            StartY = startY;
        }

        public string Id { get; }
        public int PointerId { get; }
        public int Button { get; }
        public float StartY { get; }
        public bool Active { get; set; }
        public int To { get; set; }
    }

    public SidePanel(DifficultyEditor e, StockInputs i, Dialogs d, ITooltipRegistrar t, int unreadableFiles)
    {
        _editor = e;
        _dialogs = d;
        _tooltips = t;

        Root = Ui.Box("SidePanel");
        Root.style.flexGrow = 1;
        Root.style.minHeight = 0;

        var frame = Ui.Box("SideListFrame");
        frame.style.flexGrow = 1;
        frame.style.flexShrink = 1;
        frame.style.minHeight = 0;
        frame.style.backgroundColor = Ui.Panel;
        frame.style.paddingTop = frame.style.paddingBottom = frame.style.paddingLeft = frame.style.paddingRight = 8;
        frame.style.borderTopWidth = frame.style.borderBottomWidth = frame.style.borderLeftWidth = frame.style.borderRightWidth = 4;
        frame.style.borderTopColor = frame.style.borderBottomColor = frame.style.borderLeftColor = frame.style.borderRightColor = Ui.Plaque;
        Root.Add(frame);

        _scroll = i.Scroll("SideScroll");
        _scroll.style.flexGrow = 1;
        _scroll.style.flexShrink = 1;
        _scroll.style.minHeight = 0;
        frame.Add(_scroll);

        _scroll.Add(Heading("OriginalHeading", "Original", 4));
        _stockList = Ui.Box("OriginalList");
        _scroll.Add(_stockList);
        _scroll.Add(Heading("CustomHeading", "Custom", 12));
        _customList = Ui.Box("CustomList");
        _customList.RegisterCallback(ModLog.On<PointerDownEvent>("Pointer down in the list", e => DragSafe("Pointer down", () => OnPointerDown(e))));
        _customList.RegisterCallback(ModLog.On<PointerMoveEvent>("Pointer move in the list", e => DragSafe("Pointer move", () => OnPointerMove(e))));
        _customList.RegisterCallback(ModLog.On<PointerUpEvent>("Pointer up in the list", e => DragSafe("Pointer up", () =>
        {
            if (IsDragButton(e.pointerId, e.button))
            {
                EndDrag(commit: true);
            }
        })));
        _customList.RegisterCallback(ModLog.On<PointerCancelEvent>("Pointer cancel in the list", e => DragSafe("Pointer cancel", () =>
        {
            if (IsDragPointer(e.pointerId))
            {
                EndDrag(commit: false);
            }
        })));
        _customList.RegisterCallback(ModLog.On<PointerCaptureOutEvent>("Pointer capture lost in the list", e => DragSafe("Pointer capture lost", () =>
        {
            if (IsDragPointer(e.pointerId))
            {
                EndDrag(commit: false);
            }
        })));
        _scroll.Add(_customList);

        _empty = Ui.Label("CustomEmpty", EmptyText, 13, Ui.Mute);
        _empty.style.paddingTop = _empty.style.paddingBottom = _empty.style.paddingLeft = _empty.style.paddingRight = 4;
        _scroll.Add(_empty);
        _hint = Ui.Label("CustomHint", HintText, 12, Ui.Mute);
        _hint.style.marginTop = 6;
        _hint.style.marginLeft = _hint.style.marginRight = 4;
        _scroll.Add(_hint);

        if (unreadableFiles > 0)
        {
            var unreadable = Ui.Label("UnreadableFiles", unreadableFiles == 1
                ? "1 file could not be read. See Player.log."
                : $"{unreadableFiles} files could not be read. See Player.log.", 12, Ui.Mute);
            unreadable.style.marginTop = 8;
            unreadable.style.marginLeft = unreadable.style.marginRight = 4;
            _scroll.Add(unreadable);
        }

        _dropLine = Ui.Box("DropLine");
        _dropLine.pickingMode = PickingMode.Ignore;
        _dropLine.style.position = Position.Absolute;
        _dropLine.style.left = 0;
        _dropLine.style.right = 0;
        _dropLine.style.height = DropLineHeight;
        _dropLine.style.backgroundColor = Ui.Gold;

        var actions = Ui.Box("SideActions");
        actions.style.flexShrink = 0;
        actions.style.marginTop = 12;
        var pair = Ui.Row("SideActionsPair");
        var newCopy = ActionButton(i, "NewCopyButton", "New copy", NewCopy);
        newCopy.style.marginRight = 6;
        _delete = ActionButton(i, "DeleteButton", "Delete", Delete);
        // The danger colour of the mockup, only while Delete works; the game's hover turns the text black, so hand it back while hovered.
        _delete.RegisterCallback(ModLog.On<PointerEnterEvent>("Delete hover", _ => _delete.style.color = StyleKeyword.Null));
        _delete.RegisterCallback(ModLog.On<PointerLeaveEvent>("Delete leave", _ => ShowDeleteColor()));
        pair.Add(newCopy);
        pair.Add(_delete);
        actions.Add(pair);
        var io = ActionButton(i, "ImportExportButton", "Import / export", ImportExport);
        // It sits in a column, where the zero basis of the paired buttons would be its height.
        io.style.flexGrow = 0;
        io.style.flexShrink = 0;
        io.style.flexBasis = StyleKeyword.Auto;
        io.style.marginTop = 6;
        actions.Add(io);
        Root.Add(actions);
    }

    public VisualElement Root { get; }

    // Runs on every editor change, also on each typed digit: the rows are rebuilt only when something they show changed.
    public void Refresh()
    {
        _delete.SetEnabled(_editor.CanDelete);
        ShowDeleteColor();
        if (_drag is { Active: true })
        {
            _staleDuringDrag = true;
            return;
        }
        var signature = Signature();
        if (signature == _signature)
        {
            return;
        }
        _signature = signature;
        _drag = null;
        var offset = _scroll.scrollOffset;
        Rebuild();
        // The new rows have no size yet, so the offset is put back again once they have.
        _scroll.scrollOffset = offset;
        _scroll.schedule.Execute(() => ModLog.Guard("Restoring the list scroll", () => _scroll.scrollOffset = offset));
    }

    private void ShowDeleteColor() =>
        _delete.style.color = _editor.CanDelete ? Tints.ErrorInk : StyleKeyword.Null;

    private string Signature()
    {
        const char Sep = '\u001f';
        var text = new StringBuilder();
        text.Append(_editor.Selected.Id).Append(Sep).Append(_editor.StarredId).Append(Sep).Append(_editor.IsDirty);
        foreach (var entry in _editor.Presets)
        {
            text.Append(Sep).Append(entry.Id).Append(Sep).Append(entry.Name);
        }
        text.Append(Sep).Append('|');
        foreach (var entry in _editor.Customs)
        {
            text.Append(Sep).Append(entry.Id).Append(Sep).Append(entry.Name);
        }
        return text.ToString();
    }

    private void Rebuild()
    {
        _stockList.Clear();
        _customList.Clear();
        _customRows.Clear();
        _items.Clear();
        foreach (var entry in _editor.Presets)
        {
            _stockList.Add(BuildRow(entry, custom: false));
        }
        foreach (var entry in _editor.Customs)
        {
            var row = BuildRow(entry, custom: true);
            _customRows.Add(row);
            _customList.Add(row);
        }
        _empty.ToggleDisplayStyle(_editor.Customs.Count == 0);
        _hint.ToggleDisplayStyle(_editor.Customs.Count > 1);
    }

    private VisualElement BuildRow(Entry entry, bool custom)
    {
        var selected = entry.Id == _editor.Selected.Id;
        var row = Ui.Row("Row_" + entry.Id);
        row.style.alignItems = Align.Center;
        row.style.marginBottom = RowGap;
        row.style.flexShrink = 0;

        if (custom)
        {
            row.Add(BuildGrip(entry.Id));
        }

        var item = Ui.Row("Entry_" + entry.Id);
        item.style.flexGrow = 1;
        item.style.flexShrink = 1;
        item.style.minWidth = 0;
        item.style.alignItems = Align.Center;
        item.style.paddingTop = item.style.paddingBottom = 7;
        item.style.paddingLeft = item.style.paddingRight = 10;
        item.style.borderTopWidth = item.style.borderBottomWidth = item.style.borderLeftWidth = item.style.borderRightWidth = 2;
        item.style.borderTopColor = item.style.borderBottomColor = item.style.borderLeftColor = item.style.borderRightColor =
            selected ? Ui.Frame : Color.clear;
        Round(item, 4);
        item.style.backgroundColor = selected ? Tints.Green : Color.clear;
        if (!selected)
        {
            item.RegisterCallback(ModLog.On<PointerEnterEvent>("Row hover", _ => item.style.backgroundColor = Ui.Panel2));
            item.RegisterCallback(ModLog.On<PointerLeaveEvent>("Row leave", _ => item.style.backgroundColor = Color.clear));
        }
        item.RegisterCallback(ModLog.On<ClickEvent>("Click on a row", _ => OnItemClicked(entry.Id)));

        var name = Ui.Label("Name_" + entry.Id, entry.Name, 14);
        name.enableRichText = false;
        name.style.flexGrow = 1;
        name.style.flexShrink = 1;
        name.style.minWidth = 0;
        name.style.whiteSpace = WhiteSpace.NoWrap;
        name.style.overflow = Overflow.Hidden;
        name.style.textOverflow = TextOverflow.Ellipsis;
        name.pickingMode = PickingMode.Ignore;
        item.Add(name);

        if (entry.IsPreset)
        {
            var tag = Ui.Label("Locked_" + entry.Id, "locked", 11, Ui.Mute);
            tag.style.marginLeft = 8;
            tag.style.flexShrink = 0;
            tag.style.paddingLeft = tag.style.paddingRight = 5;
            tag.style.borderTopWidth = tag.style.borderBottomWidth = tag.style.borderLeftWidth = tag.style.borderRightWidth = 1;
            tag.style.borderTopColor = tag.style.borderBottomColor = tag.style.borderLeftColor = tag.style.borderRightColor = Ui.Line;
            Round(tag, 4);
            tag.pickingMode = PickingMode.Ignore;
            item.Add(tag);
        }
        if (selected && _editor.IsDirty)
        {
            var dot = Ui.Box("Unsaved_" + entry.Id);
            dot.style.width = dot.style.height = 8;
            dot.style.flexShrink = 0;
            dot.style.marginLeft = 8;
            dot.style.backgroundColor = Ui.Gold;
            Round(dot, 4);
            _tooltips.Register(dot, "Unsaved changes");
            item.Add(dot);
        }

        if (custom)
        {
            item.focusable = true;
            item.RegisterCallback(ModLog.On<KeyDownEvent>("Key in a row", e => OnItemKeyDown(entry.Id, e)));
        }
        _items[entry.Id] = item;
        row.Add(item);
        row.Add(BuildStar(entry));
        return row;
    }

    private static VisualElement BuildGrip(string id)
    {
        var grip = Ui.Box("Grip_" + id);
        grip.style.width = 22;
        grip.style.height = 40;
        grip.style.flexShrink = 0;
        grip.style.alignItems = Align.Center;
        grip.style.justifyContent = Justify.Center;
        grip.style.color = Ui.Mute;
        var icon = Icons.Grip();
        icon.pickingMode = PickingMode.Ignore;
        icon.style.width = 10;
        icon.style.height = 16;
        grip.Add(icon);
        return grip;
    }

    private VisualElement BuildStar(Entry entry)
    {
        var filled = entry.Id == _editor.StarredId;
        var star = Ui.Box("Star_" + entry.Id);
        star.style.width = star.style.height = 36;
        star.style.flexShrink = 0;
        star.style.alignItems = Align.Center;
        star.style.justifyContent = Justify.Center;
        star.style.color = filled ? Ui.Gold : StarOff;
        var icon = Icons.Star(filled);
        icon.pickingMode = PickingMode.Ignore;
        icon.style.width = icon.style.height = IconSize;
        star.Add(icon);
        if (!filled)
        {
            star.RegisterCallback(ModLog.On<PointerEnterEvent>("Star hover", _ => star.style.color = Ui.Mute));
            star.RegisterCallback(ModLog.On<PointerLeaveEvent>("Star leave", _ => star.style.color = StarOff));
        }
        // A press on the star is not the start of a drag; the click is the star's own and does not reach the row.
        star.RegisterCallback(ModLog.On<PointerDownEvent>("Press on a star", e => e.StopPropagation()));
        star.RegisterCallback(ModLog.On<ClickEvent>("Click on a star", e =>
        {
            e.StopPropagation();
            _editor.ToggleStar(entry.Id);
        }));
        _tooltips.Register(star, filled
            ? "Selected when this screen opens. Click to clear."
            : "Select this when the screen opens");
        return star;
    }

    private void OnItemClicked(string id)
    {
        if (_suppressClick || id == _editor.Selected.Id)
        {
            return;
        }
        if (_editor.IsDirty)
        {
            _dialogs.AskDiscard(_editor.Selected.Name, () => _editor.Select(id));
        }
        else
        {
            _editor.Select(id);
        }
    }

    private void OnItemKeyDown(string id, KeyDownEvent e)
    {
        if (!e.altKey || (e.keyCode != KeyCode.UpArrow && e.keyCode != KeyCode.DownArrow))
        {
            return;
        }
        e.StopPropagation();
        var customs = _editor.Customs;
        var from = IndexOf(id);
        if (from < 0)
        {
            return;
        }
        var to = Mathf.Clamp(from + (e.keyCode == KeyCode.UpArrow ? -1 : 1), 0, customs.Count - 1);
        if (to == from)
        {
            return;
        }
        _editor.Move(id, to);
        // The move rebuilt the rows; the moved one gets the focus back.
        if (_items.TryGetValue(id, out var moved))
        {
            moved.Focus();
            // The new rows have no layout yet; scroll once they have.
            var rowId = id;
            _scroll.schedule.Execute(() => ModLog.Guard("Scrolling to the moved row", () =>
            {
                // A later rebuild may have removed the row; look it up again and scroll only to one that is still in the list.
                if (_items.TryGetValue(rowId, out var current) && _scroll.contentContainer.Contains(current))
                {
                    _scroll.ScrollTo(current);
                }
            }));
        }
    }

    private int IndexOf(string id)
    {
        for (var index = 0; index < _editor.Customs.Count; index++)
        {
            if (_editor.Customs[index].Id == id)
            {
                return index;
            }
        }
        return -1;
    }

    private void OnPointerDown(PointerDownEvent e)
    {
        if (e.button != 0 || _drag is { Active: true })
        {
            return;
        }
        var row = e.target as VisualElement;
        while (row != null && row.parent != _customList)
        {
            row = row.parent;
        }
        var index = row == null ? -1 : _customRows.IndexOf(row);
        if (index >= 0)
        {
            _drag = new Drag(_editor.Customs[index].Id, e.pointerId, e.button, e.position.y);
        }
    }

    private bool IsDragPointer(int pointerId) => _drag != null && _drag.PointerId == pointerId;

    private bool IsDragButton(int pointerId, int button) => IsDragPointer(pointerId) && _drag!.Button == button;

    private void OnPointerMove(PointerMoveEvent e)
    {
        // The button was released outside the list before the drag had started: nothing is left to commit.
        if ((e.pressedButtons & 1) == 0)
        {
            EndDrag(commit: false);
            return;
        }
        if (_drag == null || e.pointerId != _drag.PointerId)
        {
            return;
        }
        if (!_drag.Active)
        {
            if (Mathf.Abs(e.position.y - _drag.StartY) < DragThreshold)
            {
                return;
            }
            _drag.Active = true;
            _customList.CapturePointer(_drag.PointerId);
            _customList.Add(_dropLine);
            var index = IndexOf(_drag.Id);
            if (index >= 0 && index < _customRows.Count)
            {
                _customRows[index].style.opacity = 0.55f;
            }
        }
        _drag.To = DropIndex(e.position.y);
        PlaceDropLine(_drag.To);
    }

    // The place before the first row whose middle is below the pointer; after the last row when there is none.
    private int DropIndex(float y)
    {
        for (var index = 0; index < _customRows.Count; index++)
        {
            if (y < _customRows[index].worldBound.center.y)
            {
                return index;
            }
        }
        return _customRows.Count;
    }

    private void PlaceDropLine(int to)
    {
        if (_customRows.Count == 0)
        {
            return;
        }
        var top = to < _customRows.Count
            ? _customRows[to].layout.yMin - (RowGap + DropLineHeight) / 2
            : _customRows[_customRows.Count - 1].layout.yMax + (RowGap - DropLineHeight) / 2;
        _dropLine.style.top = top;
    }

    // Runs a drag handler; a failure ends the drag cleanly: pointer released, drop line and fade gone, rows current.
    private void DragSafe(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            ModLog.Error(what + " failed: " + e);
            AbortDrag();
        }
    }

    private void AbortDrag()
    {
        var drag = _drag;
        _drag = null;
        _staleDuringDrag = false;
        _suppressClick = false;
        ModLog.Guard("Releasing the pointer", () =>
        {
            if (drag != null && _customList.HasPointerCapture(drag.PointerId))
            {
                _customList.ReleasePointer(drag.PointerId);
            }
        });
        ModLog.Guard("Clearing the drag marks", () =>
        {
            _dropLine.RemoveFromHierarchy();
            foreach (var row in _customRows)
            {
                row.style.opacity = 1f;
            }
        });
        _signature = null;
        ModLog.Guard("Refreshing after a failed drag", Refresh);
    }

    // Ends a drag however it ended: release, cancel, or the capture being taken away. Only a release moves anything.
    private void EndDrag(bool commit)
    {
        var drag = _drag;
        if (drag == null)
        {
            return;
        }
        _drag = null;
        if (!drag.Active)
        {
            return;
        }
        if (_customList.HasPointerCapture(drag.PointerId))
        {
            _customList.ReleasePointer(drag.PointerId);
        }
        _dropLine.RemoveFromHierarchy();
        foreach (var row in _customRows)
        {
            row.style.opacity = 1f;
        }
        // The click that follows the release belongs to the drag, not to the row under the pointer.
        _suppressClick = true;
        _customList.schedule.Execute(() => ModLog.Guard("Re-enabling row clicks", () => _suppressClick = false));

        var from = IndexOf(drag.Id);
        if (commit && from >= 0)
        {
            // The drop place counts the dragged row itself, which leaves its old place first.
            _editor.Move(drag.Id, drag.To > from ? drag.To - 1 : drag.To);
        }
        if (_staleDuringDrag)
        {
            _staleDuringDrag = false;
            Refresh();
        }
    }

    private void NewCopy() =>
        _dialogs.AskName("New difficulty", _editor.SuggestCopyName(), name => _editor.NameError(name, false),
            name => _editor.NewCopy(name));

    private void Delete()
    {
        if (!_editor.CanDelete)
        {
            return;
        }
        _dialogs.Ask("Delete difficulty",
            $"Delete “{_editor.Selected.Name}”? This removes its file and can’t be undone.", "Delete",
            () => _editor.Delete());
    }

    private void ImportExport() =>
        _dialogs.ImportExport(_editor.Export(), json => _editor.Import(json),
            () => _editor.IsDirty ? _editor.Selected.Name : null);

    private static Label Heading(string name, string text, float marginTop)
    {
        var heading = Ui.Label(name, text, 14, Ui.Mute);
        heading.style.marginTop = marginTop;
        heading.style.marginBottom = 4;
        heading.style.marginLeft = heading.style.marginRight = 4;
        return heading;
    }

    private static Button ActionButton(StockInputs inputs, string name, string text, Action onClick)
    {
        var button = inputs.Button(name, text, onClick, "menu-button", "menu-button--medium");
        button.style.minWidth = 0;
        button.style.flexGrow = 1;
        button.style.flexBasis = 0;
        return button;
    }

    private static void Round(VisualElement e, float radius)
    {
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = radius;
        e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;
    }
}
