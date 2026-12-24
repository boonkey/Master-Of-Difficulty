using System;
using MasterOfDifficulty.Core;
using Timberborn.CoreUI;
using Timberborn.InputSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Opens the dialogs, pushed on the panel stack like the game's own DialogBox and InputBox.
internal sealed class Dialogs
{
    private const float WideWidth = 900;

    private readonly PanelStack _stack;
    private readonly VisualElementLoader _loader;
    private readonly StockInputs _inputs;
    private readonly InputService _input;
    private readonly Action<string> _toast;
    private readonly Texts _texts;

    public Dialogs(PanelStack stack, VisualElementLoader loader, StockInputs inputs, InputService input, Action<string> toast, Texts texts)
    {
        _stack = stack;
        _loader = loader;
        _inputs = inputs;
        _input = input;
        _toast = toast;
        _texts = texts;
    }

    public void Ask(string title, string message, string ok, Action onOk)
    {
        var box = new DialogBox(_loader, title, message);
        box.SetButtons(ok, _texts.Full(GameKeys.Cancel));
        _stack.PushDialog(WithButtons(box, () => true, onOk));
    }

    // The question every switch away from unsaved changes asks: selecting another entry, and importing.
    public void AskDiscard(string name, Action onDiscard) =>
        Ask(_texts.T("Head.Unsaved"), _texts.T("Dialog.DiscardQuestion", name), _texts.T("Dialog.Discard"), onDiscard);

    public void AskName(string title, string initial, Func<string, string?> error, Action<string> onOk)
    {
        var box = new DialogBox(_loader, title, null);
        box.SetButtons(_texts.Full(GameKeys.Ok), _texts.Full(GameKeys.Cancel));
        var content = new NameDialog(box, _inputs, _texts, initial, error);
        var dialog = WithButtons(box, () => content.IsFine, () => onOk(content.Name));
        content.HandleKeys(_input, dialog);
        _stack.PushDialog(dialog);
        content.SelectName();
    }

    // unsavedName gives the name of the entry that has unsaved changes, or null; importing switches to the new entry,
    // so it asks first (on top of this dialog) and Cancel there leaves this dialog and its text as they were.
    public void ImportExport(string json, Func<string, ImportResult> import, Func<string?> unsavedName)
    {
        var box = new DialogBox(_loader, _texts.T("Side.ImportExport"), _texts.T("Dialog.ImportInfo"));
        var content = new ImportExportDialog(box, _inputs, _texts, json);
        // Enter must not confirm here: in the box it adds a line, elsewhere it does nothing.
        var dialog = new OpenDialog(_stack, box.Root, () => false, () => { });
        content.Connect(_input, dialog, () => ImportIfAllowed(dialog, unsavedName, () => content.Import(dialog, import)), _toast);
        _stack.PushDialog(dialog);
    }

    private void ImportIfAllowed(OpenDialog dialog, Func<string?> unsavedName, Action import)
    {
        if (dialog.IsClosed)
        {
            return;
        }
        if (unsavedName() is { } unsaved)
        {
            AskDiscard(unsaved, import);
        }
        else
        {
            import();
        }
    }

    public void Show(string title, VisualElement content)
    {
        var box = new DialogBox(_loader, title, null);
        box.Box.style.width = WideWidth;
        box.Box.style.maxWidth = WideWidth;
        box.Content.Add(content);
        box.SetButtons(_texts.T("Dialog.Close"), null);
        _stack.PushDialog(WithButtons(box, () => true, () => { }));
    }

    // Called while the screen is built: a changed game template must lead to the stock screen, not to a failure later.
    public void Verify()
    {
        _ = new DialogBox(_loader, "Check", "Check");
        _inputs.Text("VerifyInput");
    }

    private OpenDialog WithButtons(DialogBox box, Func<bool> canConfirm, Action onConfirm)
    {
        var dialog = new OpenDialog(_stack, box.Root, canConfirm, onConfirm);
        box.Confirm.RegisterCallback(ModLog.On<ClickEvent>("Dialog confirm", _ => dialog.Confirm()));
        box.Cancel.RegisterCallback(ModLog.On<ClickEvent>("Dialog cancel", _ => dialog.Cancel()));
        return dialog;
    }
}
