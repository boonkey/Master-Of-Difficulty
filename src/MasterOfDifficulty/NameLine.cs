using System;
using MasterOfDifficulty.Core;
using Timberborn.CoreUI;
using Timberborn.InputSystem;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The name of the selected difficulty, renamed in place: a click on it or on the pencil opens a text box.
internal sealed class NameLine
{
    private const float IconSize = 18;

    private readonly DifficultyEditor _editor;
    private readonly InputService _input;
    private readonly Action _refresh;
    private readonly Action _errorChanged;
    private readonly Label _title;
    private readonly VisualElement _pencil;
    private readonly TextField _box;

    // True while the box is open. _renameId is the entry being renamed.
    private bool _open;
    private string _renameId = "";
    // Set on FocusIn and cleared on FocusOut of the inner text element (the composite field is never the focused one).
    private bool _hasFocus;

    // refresh updates the whole head; errorChanged only the errors.
    public NameLine(DifficultyEditor editor, StockInputs inputs, InputService input, ITooltipRegistrar tooltips, Texts texts,
        Action refresh, Action errorChanged)
    {
        _editor = editor;
        _input = input;
        _refresh = refresh;
        _errorChanged = errorChanged;
        _title = BuildTitle();
        _pencil = BuildPencil(tooltips, texts);
        _box = BuildBox(inputs);

        Root = Ui.Row("HeadNameBox");
        Ui.Fill(Root);
        Root.style.alignItems = Align.Center;
        Root.style.marginRight = 10;
        Root.Add(_title);
        Root.Add(_pencil);
        Root.Add(_box);
    }

    public VisualElement Root { get; }

    // What is wrong with the name in the box, or null.
    public string? Error { get; private set; }

    // True from opening the box until it is closed, also while its focus-out runs. It is cleared one tick
    // after closing, so an Enter that ended the edit cannot also start the game in the same frame.
    public bool IsRenaming { get; private set; }

    private Label BuildTitle()
    {
        var title = Ui.PlainText("DifficultyName", "", 22);
        Ui.OneLine(title);
        title.style.flexShrink = 1;
        title.RegisterCallback<ClickEvent>(_ => Safe("Starting the rename", Begin));
        return title;
    }

    private VisualElement BuildPencil(ITooltipRegistrar tooltips, Texts texts)
    {
        var icon = Icons.Pencil();
        Ui.Size(icon, IconSize, IconSize);
        var pencil = Ui.IconBox("RenameButton", icon, Ui.Mute, 36, 36);
        Ui.OnHover(pencil, "Pencil", () => pencil.style.color = Color.white, () => pencil.style.color = Ui.Mute);
        pencil.RegisterCallback<ClickEvent>(_ => Safe("Starting the rename", Begin));
        tooltips.Register(pencil, texts.T("Head.Rename"));
        return pencil;
    }

    private TextField BuildBox(StockInputs inputs)
    {
        var box = inputs.Text("RenameInput");
        box.maxLength = Names.MaxLength;
        box.style.width = 420;
        box.style.maxWidth = Ui.PercentLength(100);
        box.style.marginBottom = 0;
        box.ToggleDisplayStyle(false);
        box.RegisterValueChangedCallback(_ => Safe("Typing the new name", OnTyped));
        // The focus-out tells what ended the edit: Enter, Esc, or anything else (the mouse).
        var inner = box.Q<TextElement>();
        inner.RegisterCallback<FocusInEvent>(_ => Safe("Focus in rename box", () => _hasFocus = true));
        inner.RegisterCallback<FocusOutEvent>(_ => Safe("Focus out of rename box", OnFocusOut));
        return box;
    }

    public void Refresh()
    {
        if (_open && (_editor.Selected.Id != _renameId || !_editor.CanRename))
        {
            Close();
        }
        _title.text = _editor.Selected.Name;
        ShowParts();
    }

    private void ShowParts()
    {
        _title.ToggleDisplayStyle(!_open);
        _pencil.ToggleDisplayStyle(!_open && _editor.CanRename);
        _box.ToggleDisplayStyle(_open);
    }

    // A failure must leave no box open without focus (IsRenaming would block Enter), so it closes it.
    private void Safe(string what, Action action)
    {
        if (!ModLog.Guard(what, action))
        {
            ModLog.Guard("Closing the rename box", () =>
            {
                _open = false;
                Error = null;
                IsRenaming = false;
                _box.Blur();
                ShowParts();
            });
        }
    }

    private void Begin()
    {
        if (_open || !_editor.CanRename)
        {
            return;
        }
        _open = true;
        IsRenaming = true;
        _renameId = _editor.Selected.Id;
        Error = null;
        _box.SetValueWithoutNotify(_editor.Selected.Name);
        ShowParts();
        _hasFocus = false;
        FocusBox();
    }

    // Focus() may have no effect (the element is not laid out yet). Check on the next tick: try once more, and if the
    // box still has no focus, close it, so it is never left open without focus (IsRenaming would block Enter).
    private void FocusBox()
    {
        _box.Focus();
        _box.schedule.Execute(() => Safe("Focusing the rename box", FocusAgain));
    }

    private void FocusAgain()
    {
        if (!_open)
        {
            return;
        }
        if (!_hasFocus)
        {
            _box.Focus();
        }
        // The text element applies its own selection when it gains focus; select again after that has run.
        _box.SelectAll();
        _box.schedule.Execute(() => Safe("Checking the rename box", CloseWithoutFocus));
    }

    private void CloseWithoutFocus()
    {
        if (_open && !_hasFocus)
        {
            Close();
            _refresh();
        }
    }

    private void OnTyped()
    {
        if (_open)
        {
            ShowError(_editor.NameError(_box.value, true));
        }
    }

    private void ShowError(string? error)
    {
        Error = error;
        _errorChanged();
    }

    private void OnFocusOut()
    {
        _hasFocus = false;
        if (!_open)
        {
            return;
        }
        var cancelled = _input.WasCancelPressedLastFrame;
        var error = _editor.NameError(_box.value, true);
        if (!cancelled && error != null && _input.WasConfirmPressedLastFrame)
        {
            // Enter with a bad name: show why, and put the cursor back, so the box is never left open without focus.
            ShowError(error);
            FocusBox();
            return;
        }
        End(save: !cancelled && error == null);
    }

    private void End(bool save)
    {
        var name = _box.value;
        Close();
        if (save)
        {
            _editor.Rename(name);
        }
        _refresh();
    }

    // Closes the box without saving anything.
    private void Close()
    {
        _open = false;
        Error = null;
        // Blur first (the handler ignores it, the box is marked closed): a hidden box that kept focus would never
        // send the focus-out the game needs to unblock its input.
        _box.Blur();
        _box.ToggleDisplayStyle(false);
        _box.schedule.Execute(() => ModLog.Guard("Ending the rename", () => IsRenaming = _open));
    }
}
