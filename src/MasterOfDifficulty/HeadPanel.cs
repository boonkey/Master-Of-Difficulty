using System;
using System.Linq;
using MasterOfDifficulty.Core;
using Timberborn.CoreUI;
using Timberborn.InputSystem;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;
using UiLength = UnityEngine.UIElements.Length;

namespace MasterOfDifficulty;

// The name line above the figures: name (renamed in place), state, Revert, Save, and the errors under them.
internal sealed class HeadPanel
{
    private const int NameLimit = 40;
    private const float IconSize = 18;

    private readonly DifficultyEditor _editor;
    private readonly Dialogs _dialogs;
    private readonly InputService _input;

    private readonly Label _title;
    private readonly VisualElement _pencil;
    private readonly TextField _renameInput;
    private readonly Label _note;
    private readonly Button _revert;
    private readonly Button _save;
    private readonly Label _errors;

    // True while the rename box is open. _renameId is the entry being renamed.
    private bool _open;
    private string _renameId = "";
    private string? _renameError;
    // Set on FocusIn and cleared on FocusOut of the inner text element (the composite field is never the focused one).
    private bool _hasFocus;

    public HeadPanel(DifficultyEditor e, StockInputs i, Dialogs d, InputService input, ITooltipRegistrar tooltips)
    {
        _editor = e;
        _dialogs = d;
        _input = input;

        Root = Ui.Box("HeadPanel");
        Root.style.backgroundColor = Ui.Panel;
        Root.style.paddingTop = Root.style.paddingBottom = Root.style.paddingLeft = Root.style.paddingRight = 14;
        Root.style.borderTopWidth = Root.style.borderBottomWidth = Root.style.borderLeftWidth = Root.style.borderRightWidth = 4;
        Root.style.borderTopColor = Root.style.borderBottomColor = Root.style.borderLeftColor = Root.style.borderRightColor = Ui.Plaque;

        var row = Ui.Row("HeadRow");
        row.style.alignItems = Align.Center;
        row.style.flexWrap = Wrap.Wrap;
        Root.Add(row);

        var nameBox = Ui.Row("HeadNameBox");
        nameBox.style.flexGrow = 1;
        nameBox.style.flexShrink = 1;
        nameBox.style.alignItems = Align.Center;
        nameBox.style.marginRight = 10;
        row.Add(nameBox);

        _title = Ui.Label("DifficultyName", "", 22);
        _title.enableRichText = false;
        _title.style.whiteSpace = WhiteSpace.NoWrap;
        _title.style.overflow = Overflow.Hidden;
        _title.style.textOverflow = TextOverflow.Ellipsis;
        _title.style.flexShrink = 1;
        _title.RegisterCallback(ModLog.On<ClickEvent>("Click on name", _ => Safe("Starting the rename", BeginRename)));
        nameBox.Add(_title);

        _pencil = Ui.Box("RenameButton");
        _pencil.style.width = _pencil.style.height = 36;
        _pencil.style.flexShrink = 0;
        _pencil.style.alignItems = Align.Center;
        _pencil.style.justifyContent = Justify.Center;
        _pencil.style.color = Ui.Mute;
        var pencil = Icons.Pencil();
        pencil.pickingMode = PickingMode.Ignore;
        pencil.style.width = pencil.style.height = IconSize;
        _pencil.Add(pencil);
        _pencil.RegisterCallback(ModLog.On<PointerEnterEvent>("Pencil hover", _ => _pencil.style.color = Color.white));
        _pencil.RegisterCallback(ModLog.On<PointerLeaveEvent>("Pencil leave", _ => _pencil.style.color = Ui.Mute));
        _pencil.RegisterCallback(ModLog.On<ClickEvent>("Click on pencil", _ => Safe("Starting the rename", BeginRename)));
        tooltips.Register(_pencil, "Rename");
        nameBox.Add(_pencil);

        _renameInput = i.Text("RenameInput");
        _renameInput.maxLength = NameLimit;
        _renameInput.style.width = 420;
        _renameInput.style.maxWidth = new StyleLength(UiLength.Percent(100));
        _renameInput.style.marginBottom = 0;
        _renameInput.ToggleDisplayStyle(false);
        _renameInput.RegisterValueChangedCallback(_ => Safe("Typing the new name", OnRenameTyped));
        // The focus-out tells what ended the edit: Enter, Esc, or anything else (the mouse).
        var inner = _renameInput.Q<TextElement>();
        inner.RegisterCallback<FocusInEvent>(_ => Safe("Focus in rename box", () => _hasFocus = true));
        inner.RegisterCallback<FocusOutEvent>(_ => Safe("Focus out of rename box", OnRenameFocusOut));
        nameBox.Add(_renameInput);

        _note = Ui.Label("DifficultyState", "", 13, Ui.Mute);
        _note.style.marginRight = 10;
        row.Add(_note);

        _revert = i.Button("RevertButton", "Revert", Revert, "menu-button", "menu-button--medium");
        SmallButton(_revert);
        row.Add(_revert);
        _save = i.Button("SaveButton", "Save", Save, "menu-button", "menu-button--medium");
        SmallButton(_save);
        _save.style.marginLeft = 8;
        row.Add(_save);

        _errors = Ui.Label("DifficultyErrors", "", 13, Tints.ErrorInk);
        _errors.enableRichText = false;
        _errors.style.marginTop = 8;
        Root.Add(_errors);
    }

    public VisualElement Root { get; }

    // True from opening the rename box until it is closed, also while its focus-out runs. It is cleared one tick
    // after closing, so an Enter that ended the edit cannot also start the game in the same frame.
    public bool IsRenaming { get; private set; }

    public void Refresh()
    {
        var entry = _editor.Selected;
        if (_open && (entry.Id != _renameId || !_editor.CanRename))
        {
            CloseRename();
        }
        _title.text = entry.Name;
        _pencil.ToggleDisplayStyle(!_open && _editor.CanRename);
        _title.ToggleDisplayStyle(!_open);
        _note.text = entry.IsPreset
            ? (_editor.IsDirty ? "Edited original: Save as to keep it" : "Original difficulty")
            : (_editor.IsDirty ? "Unsaved changes" : "Saved");
        _save.text = entry.IsPreset ? "Save as…" : "Save";
        _save.SetEnabled(_editor.CanSave);
        _revert.SetEnabled(_editor.CanRevert);
        ShowErrors();
    }

    private void ShowErrors()
    {
        var text = string.Join(" · ", _renameError == null ? _editor.Errors : _editor.Errors.Prepend(_renameError));
        _errors.text = text;
        _errors.ToggleDisplayStyle(text.Length > 0);
    }

    private void Revert()
    {
        if (_editor.CanRevert)
        {
            _editor.Revert();
        }
    }

    private void Save()
    {
        if (!_editor.CanSave)
        {
            return;
        }
        if (_editor.Selected.IsPreset)
        {
            _dialogs.AskName("Save as", _editor.SuggestSaveAsName(), name => _editor.NameError(name, false),
                name => _editor.SaveAs(name));
        }
        else
        {
            _editor.Save();
        }
    }

    // A failure in the rename box must leave no box open without focus (IsRenaming would block Enter), so it closes it.
    private void Safe(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            ModLog.Error(what + " failed: " + e);
            ModLog.Guard("Closing the rename box", () =>
            {
                _open = false;
                _renameError = null;
                IsRenaming = false;
                _renameInput.Blur();
                _renameInput.ToggleDisplayStyle(false);
                _title.ToggleDisplayStyle(true);
                _pencil.ToggleDisplayStyle(_editor.CanRename);
            });
        }
    }

    private void BeginRename()
    {
        if (_open || !_editor.CanRename)
        {
            return;
        }
        _open = true;
        IsRenaming = true;
        _renameId = _editor.Selected.Id;
        _renameError = null;
        _renameInput.SetValueWithoutNotify(_editor.Selected.Name);
        _title.ToggleDisplayStyle(false);
        _pencil.ToggleDisplayStyle(false);
        _renameInput.ToggleDisplayStyle(true);
        _hasFocus = false;
        FocusRenameBox();
    }

    // Focus() may have no effect (the element is not laid out yet). Check on the next tick: try once more, and if the
    // box still has no focus, close it, so it is never left open without focus (IsRenaming would block Enter).
    private void FocusRenameBox()
    {
        _renameInput.Focus();
        _renameInput.schedule.Execute(() => Safe("Focusing the rename box", () =>
        {
            if (!_open)
            {
                return;
            }
            if (!_hasFocus)
            {
                _renameInput.Focus();
            }
            // The text element applies its own selection when it gains focus; select again after that has run.
            _renameInput.SelectAll();
            _renameInput.schedule.Execute(() => Safe("Checking the rename box", () =>
            {
                if (_open && !_hasFocus)
                {
                    CloseRename();
                    Refresh();
                }
            }));
        }));
    }

    private void OnRenameTyped()
    {
        if (!_open)
        {
            return;
        }
        _renameError = _editor.NameError(_renameInput.value, true);
        ShowErrors();
    }

    private void OnRenameFocusOut()
    {
        _hasFocus = false;
        if (!_open)
        {
            return;
        }
        if (_input.WasCancelPressedLastFrame)
        {
            EndRename(save: false);
            return;
        }
        var error = _editor.NameError(_renameInput.value, true);
        if (error == null)
        {
            EndRename(save: true);
        }
        else if (_input.WasConfirmPressedLastFrame)
        {
            // Enter with a bad name: show why, and put the cursor back, so the box is never left open without focus.
            _renameError = error;
            ShowErrors();
            FocusRenameBox();
        }
        else
        {
            EndRename(save: false);
        }
    }

    private void EndRename(bool save)
    {
        var name = _renameInput.value;
        CloseRename();
        if (save)
        {
            _editor.Rename(name);
        }
        Refresh();
    }

    // Closes the box without saving anything.
    private void CloseRename()
    {
        _open = false;
        _renameError = null;
        // Blur first (the handler ignores it, the box is marked closed): a hidden box that kept focus would never
        // send the focus-out the game needs to unblock its input.
        _renameInput.Blur();
        _renameInput.ToggleDisplayStyle(false);
        _renameInput.schedule.Execute(() => ModLog.Guard("Ending the rename", () => IsRenaming = _open));
    }

    private static void SmallButton(Button button)
    {
        button.style.minWidth = 110;
        button.style.flexShrink = 0;
    }
}
