using System;
using MasterOfDifficulty.Core;
using Timberborn.CoreUI;
using Timberborn.InputSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The content of the import and export dialog: one text box, a line for the result, and Copy, Close, Import pasted.
internal sealed class ImportExportDialog
{
    private readonly DialogBox _box;
    private readonly Texts _texts;
    private readonly TextField _field;
    private readonly Label _status;

    public ImportExportDialog(DialogBox box, StockInputs inputs, Texts texts, string json)
    {
        _box = box;
        _texts = texts;
        box.Box.style.maxWidth = 700;
        box.Message.style.alignSelf = Align.FlexStart;
        _field = BuildField(inputs, json);
        box.Content.Add(_field);
        _status = box.AddStatusLine("ImportExportStatus");
        _field.RegisterValueChangedCallback(ModLog.On<ChangeEvent<string>>("Import text typed", _ => _status.text = ""));
        ArrangeButtons();
    }

    // Connects the buttons and Esc. onImport runs for "Import pasted"; it calls Import when it may go on.
    public void Connect(InputService input, OpenDialog dialog, Action onImport, Action<string> toast)
    {
        _box.Cancel.RegisterCallback(ModLog.On<ClickEvent>("Dialog cancel", _ => dialog.Cancel()));
        _box.Info.RegisterCallback(ModLog.On<ClickEvent>("Copy export", _ => Copy(toast)));
        _box.Confirm.RegisterCallback(ModLog.On<ClickEvent>("Import pasted", _ => onImport()));
        // Esc in the box restores its text and leaves it; the focus-out then closes the dialog.
        _field.Q<TextElement>().SetConfirmCancelActions(input, () => { }, () => ModLog.Guard("Cancel import box", dialog.Cancel));
    }

    public void Import(OpenDialog dialog, Func<string, ImportResult> import)
    {
        if (dialog.IsClosed)
        {
            return;
        }
        var result = import(_field.value);
        if (result == ImportResult.Imported)
        {
            dialog.Cancel();
            return;
        }
        ShowStatus(result == ImportResult.NotSaved ? _texts.T("Dialog.ImportNotSaved") : _texts.T("Dialog.NotAnExport"), Ui.ErrorInk);
    }

    private static TextField BuildField(StockInputs inputs, string json)
    {
        var field = inputs.Text("ImportExportText");
        field.multiline = true;
        field.maxLength = -1;
        field.verticalScrollerVisibility = ScrollerVisibility.Auto;
        field.style.width = 560;
        field.style.height = field.style.minHeight = 300;
        field.style.flexShrink = 0;
        field.style.marginBottom = 4;
        var inner = field.Q<VisualElement>(className: TextField.inputUssClassName);
        inner.style.unityTextAlign = TextAnchor.UpperLeft;
        inner.style.fontSize = 13;
        field.SetValueWithoutNotify(json);
        return field;
    }

    // The order of the mockup: Copy, Close, Import pasted.
    private void ArrangeButtons()
    {
        _box.Info.text = _texts.T("Dialog.Copy");
        _box.Cancel.text = _texts.T("Dialog.Close");
        _box.Confirm.text = _texts.T("Dialog.ImportPasted");
        _box.Buttons.Clear();
        foreach (var button in new[] { _box.Info, _box.Cancel, _box.Confirm })
        {
            _box.Buttons.Add(button);
        }
    }

    private void Copy(Action<string> toast)
    {
        GUIUtility.systemCopyBuffer = _field.value;
        ShowStatus(_texts.T("Dialog.Copied"), Ui.Mute);
        toast(_texts.T("Dialog.Copied"));
    }

    private void ShowStatus(string text, Color color)
    {
        _status.style.color = color;
        _status.text = text;
    }
}
