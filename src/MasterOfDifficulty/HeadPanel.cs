using System;
using System.Linq;
using MasterOfDifficulty.Core;
using Timberborn.CoreUI;
using Timberborn.InputSystem;
using Timberborn.TooltipSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The line above the figures: the name, its state, Revert, Save, and the errors under them.
internal sealed class HeadPanel
{
    private readonly DifficultyEditor _editor;
    private readonly Dialogs _dialogs;
    private readonly Texts _texts;

    private readonly NameLine _name;
    private readonly Label _note;
    private readonly Button _revert;
    private readonly Button _save;
    private readonly Label _errors;

    public HeadPanel(DifficultyEditor editor, StockInputs inputs, Dialogs dialogs, InputService input, ITooltipRegistrar tooltips, Texts texts)
    {
        _editor = editor;
        _dialogs = dialogs;
        _texts = texts;
        _name = new NameLine(editor, inputs, input, tooltips, texts, Refresh, ShowErrors);
        _note = Ui.Label("DifficultyState", "", 13, Ui.Mute);
        _note.style.marginRight = 10;
        _revert = SmallButton(inputs, "RevertButton", texts.T("Head.Revert"), Revert);
        _save = SmallButton(inputs, "SaveButton", texts.Full(GameKeys.Save), Save);
        _save.style.marginLeft = 8;
        _errors = Ui.PlainText("DifficultyErrors", "", 13, Ui.ErrorInk);
        _errors.style.marginTop = 8;

        Root = Ui.Box("HeadPanel");
        Root.style.backgroundColor = Ui.Panel;
        Ui.Padding(Root, 14, 14);
        Ui.Border(Root, Ui.Plaque, 4);
        Root.Add(BuildRow());
        Root.Add(_errors);
    }

    public VisualElement Root { get; }

    public bool IsRenaming => _name.IsRenaming;

    private VisualElement BuildRow()
    {
        var row = Ui.Row("HeadRow");
        row.style.alignItems = Align.Center;
        row.style.flexWrap = Wrap.Wrap;
        foreach (var part in new[] { _name.Root, _note, _revert, _save })
        {
            row.Add(part);
        }
        return row;
    }

    private static Button SmallButton(StockInputs inputs, string name, string text, Action onClick)
    {
        var button = inputs.Button(name, text, onClick, "menu-button", "menu-button--medium");
        button.style.minWidth = 110;
        button.style.flexShrink = 0;
        return button;
    }

    public void Refresh()
    {
        _name.Refresh();
        _note.text = _texts.T((_editor.Selected.IsPreset, _editor.IsDirty) switch
        {
            (true, true) => "Head.OriginalEdited",
            (true, false) => "Head.Original",
            (false, true) => "Head.Unsaved",
            (false, false) => "Head.Saved",
        });
        _save.text = _editor.Selected.IsPreset ? _texts.T("Head.SaveAs") : _texts.Full(GameKeys.Save);
        _save.SetEnabled(_editor.CanSave);
        _revert.SetEnabled(_editor.CanRevert);
        ShowErrors();
    }

    private void ShowErrors()
    {
        var text = string.Join(" · ", _name.Error == null ? _editor.Errors : _editor.Errors.Prepend(_name.Error));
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
            _dialogs.AskName(_texts.T("Head.SaveAsTitle"), _editor.SuggestSaveAsName(), name => _editor.NameError(name, false),
                name => _editor.SaveAs(name));
        }
        else
        {
            _editor.Save();
        }
    }
}
