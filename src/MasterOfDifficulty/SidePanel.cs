using System;
using System.Collections.Generic;
using System.Linq;
using MasterOfDifficulty.Core;
using Timberborn.CoreUI;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The side column: the original and custom lists (scrolling), the unreadable-files line, and the three buttons.
internal sealed class SidePanel
{
    private readonly DifficultyEditor _editor;
    private readonly Dialogs _dialogs;
    private readonly ITooltipRegistrar _tooltips;
    private readonly Texts _texts;

    private readonly ScrollView _scroll;
    private readonly VisualElement _stockList = Ui.Box("OriginalList");
    private readonly VisualElement _customList = Ui.Box("CustomList");
    private readonly Label _empty;
    private readonly Label _hint;
    private readonly Button _delete;
    private readonly ListDrag _drag;

    // The row elements of the customs, in order, and the clickable part of every row by entry id.
    private readonly List<VisualElement> _customRows = new();
    private readonly Dictionary<string, VisualElement> _items = new();

    // What the rows show now; null makes the next refresh build them again.
    private string? _signature;

    public SidePanel(DifficultyEditor editor, StockInputs inputs, Dialogs dialogs, ITooltipRegistrar tooltips, Texts texts, int unreadableFiles)
    {
        _editor = editor;
        _dialogs = dialogs;
        _tooltips = tooltips;
        _texts = texts;
        _drag = new ListDrag(_customList, _customRows, EntryRow.Gap, editor, Refresh, RefreshAllRows);

        _empty = Ui.Label("CustomEmpty", texts.T("Side.Empty"), 13, Ui.Mute);
        Ui.Padding(_empty, 4, 4);
        _hint = Note("CustomHint", texts.T("Side.Hint"), 6);
        _scroll = BuildScroll(inputs, unreadableFiles);
        _delete = BuildDelete(inputs);

        Root = Ui.Box("SidePanel");
        Root.style.flexGrow = 1;
        Root.style.minHeight = 0;
        Root.Add(BuildFrame(_scroll));
        Root.Add(BuildActions(inputs));
    }

    public VisualElement Root { get; }

    private static VisualElement BuildFrame(ScrollView scroll)
    {
        var frame = Ui.Box("SideListFrame");
        Ui.Fill(frame);
        frame.style.minHeight = 0;
        frame.style.backgroundColor = Ui.Panel;
        Ui.Padding(frame, 8, 8);
        Ui.Border(frame, Ui.Plaque, 4);
        frame.Add(scroll);
        return frame;
    }

    private ScrollView BuildScroll(StockInputs inputs, int unreadableFiles)
    {
        var scroll = inputs.Scroll("SideScroll");
        Ui.Fill(scroll);
        scroll.style.minHeight = 0;
        scroll.Add(Heading("OriginalHeading", _texts.T("Side.Original"), 4));
        scroll.Add(_stockList);
        scroll.Add(Heading("CustomHeading", _texts.T("Side.Custom"), 12));
        scroll.Add(_customList);
        scroll.Add(_empty);
        scroll.Add(_hint);
        if (unreadableFiles > 0)
        {
            scroll.Add(Note("UnreadableFiles", _texts.Plural("Side.Unreadable", unreadableFiles, unreadableFiles), 8));
        }
        return scroll;
    }

    private Button BuildDelete(StockInputs inputs)
    {
        var delete = ActionButton(inputs, "DeleteButton", _texts.T("Side.Delete"), Delete);
        // The danger colour of the mockup, only while Delete works; the game's hover turns the text black, so hand it back while hovered.
        Ui.OnHover(delete, "Delete", () => delete.style.color = StyleKeyword.Null, ShowDeleteColor);
        return delete;
    }

    private VisualElement BuildActions(StockInputs inputs)
    {
        var pair = Ui.Row("SideActionsPair");
        var newCopy = ActionButton(inputs, "NewCopyButton", _texts.T("Side.NewCopy"), NewCopy);
        newCopy.style.marginRight = 6;
        pair.Add(newCopy);
        pair.Add(_delete);

        var io = ActionButton(inputs, "ImportExportButton", _texts.T("Side.ImportExport"), ImportExport);
        // It sits in a column, where the zero basis of the paired buttons would be its height.
        io.style.flexGrow = 0;
        io.style.flexShrink = 0;
        io.style.flexBasis = StyleKeyword.Auto;
        io.style.marginTop = 6;

        var actions = Ui.Box("SideActions");
        actions.style.flexShrink = 0;
        actions.style.marginTop = 12;
        actions.Add(pair);
        actions.Add(io);
        return actions;
    }

    private static Label Heading(string name, string text, float marginTop)
    {
        var heading = Note(name, text, marginTop, 14);
        heading.style.marginBottom = 4;
        return heading;
    }

    private static Label Note(string name, string text, float marginTop, int size = 12)
    {
        var note = Ui.Label(name, text, size, Ui.Mute);
        note.style.marginTop = marginTop;
        note.style.marginLeft = note.style.marginRight = 4;
        return note;
    }

    private static Button ActionButton(StockInputs inputs, string name, string text, Action onClick)
    {
        var button = inputs.Button(name, text, onClick, "menu-button", "menu-button--medium");
        button.style.minWidth = 0;
        button.style.flexGrow = 1;
        button.style.flexBasis = 0;
        return button;
    }

    // Runs on every editor change, also on each typed digit: the rows are rebuilt only when something they show changed.
    public void Refresh()
    {
        _delete.SetEnabled(_editor.CanDelete);
        ShowDeleteColor();
        if (_drag.PutsOffRefresh())
        {
            return;
        }
        var signature = Signature();
        if (signature != _signature)
        {
            _signature = signature;
            RebuildKeepingScroll();
        }
    }

    private void RefreshAllRows()
    {
        _signature = null;
        Refresh();
    }

    private void ShowDeleteColor() =>
        _delete.style.color = _editor.CanDelete ? Ui.ErrorInk : StyleKeyword.Null;

    private string Signature()
    {
        var state = new[] { _editor.Selected.Id, _editor.StarredId, _editor.IsDirty.ToString() };
        return string.Join("\u001f", state.Concat(Shown(_editor.Presets)).Append("|").Concat(Shown(_editor.Customs)));

        static IEnumerable<string> Shown(IEnumerable<Entry> entries) => entries.SelectMany(entry => new[] { entry.Id, entry.Name });
    }

    private void RebuildKeepingScroll()
    {
        _drag.Forget();
        var offset = _scroll.scrollOffset;
        Rebuild();
        // The new rows have no size yet, so the offset is put back again once they have.
        _scroll.scrollOffset = offset;
        _scroll.schedule.Execute(() => ModLog.Guard("Restoring the list scroll", () => _scroll.scrollOffset = offset));
    }

    private void Rebuild()
    {
        _stockList.Clear();
        _customList.Clear();
        _customRows.Clear();
        _items.Clear();
        foreach (var entry in _editor.Presets)
        {
            _stockList.Add(BuildRow(entry).Root);
        }
        foreach (var entry in _editor.Customs)
        {
            var row = BuildRow(entry);
            row.Item.focusable = true;
            row.Item.RegisterCallback(ModLog.On<KeyDownEvent>("Key in a row", e => OnItemKeyDown(entry.Id, e)));
            _customRows.Add(row.Root);
            _customList.Add(row.Root);
        }
        _empty.ToggleDisplayStyle(_editor.Customs.Count == 0);
        _hint.ToggleDisplayStyle(_editor.Customs.Count > 1);
    }

    private EntryRow BuildRow(Entry entry)
    {
        var row = new EntryRow(entry, _editor, _tooltips, _texts);
        row.Item.RegisterCallback(ModLog.On<ClickEvent>("Click on a row", _ => OnItemClicked(entry.Id)));
        _items[entry.Id] = row.Item;
        return row;
    }

    private void OnItemClicked(string id)
    {
        if (_drag.SwallowsClick || id == _editor.Selected.Id)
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

    // Alt+Up and Alt+Down move the row.
    private void OnItemKeyDown(string id, KeyDownEvent e)
    {
        var step = (e.altKey, e.keyCode) switch
        {
            (true, KeyCode.UpArrow) => -1,
            (true, KeyCode.DownArrow) => 1,
            _ => 0,
        };
        if (step != 0)
        {
            e.StopPropagation();
            MoveBy(id, step);
        }
    }

    private void MoveBy(string id, int step)
    {
        var from = _editor.IndexOfCustom(id);
        var to = Mathf.Clamp(from + step, 0, _editor.Customs.Count - 1);
        if (from < 0 || to == from)
        {
            return;
        }
        _editor.Move(id, to);
        // The move rebuilt the rows; the moved one gets the focus back.
        if (_items.TryGetValue(id, out var moved))
        {
            moved.Focus();
            // The new rows have no layout yet; scroll once they have.
            _scroll.schedule.Execute(() => ModLog.Guard("Scrolling to the moved row", () => ScrollToRow(id)));
        }
    }

    // A later rebuild may have removed the row, so it is looked up again.
    private void ScrollToRow(string id)
    {
        if (_items.TryGetValue(id, out var row) && _scroll.contentContainer.Contains(row))
        {
            _scroll.ScrollTo(row);
        }
    }

    private void NewCopy() =>
        _dialogs.AskName(_texts.T("Dialog.NewTitle"), _editor.SuggestCopyName(), name => _editor.NameError(name, false),
            name => _editor.NewCopy(name));

    private void Delete()
    {
        if (_editor.CanDelete)
        {
            _dialogs.Ask(_texts.T("Dialog.DeleteTitle"),
                _texts.T("Dialog.DeleteQuestion", _editor.Selected.Name), _texts.T("Side.Delete"),
                () => _editor.Delete());
        }
    }

    private void ImportExport() =>
        _dialogs.ImportExport(_editor.Export(), json => _editor.Import(json),
            () => _editor.IsDirty ? _editor.Selected.Name : null);
}
