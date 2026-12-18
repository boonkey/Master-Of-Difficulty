using System;
using MasterOfDifficulty.Core;
using Timberborn.CoreUI;
using Timberborn.InputSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Colours of the mockup that Ui.cs does not have.
internal static class Tints
{
    public static readonly Color Green = new(0x1f / 255f, 0x78 / 255f, 0x5f / 255f, 1f);
    public static readonly Color ErrorInk = new(1f, 0x8f / 255f, 0x78 / 255f, 1f);
}

// Dialogs on the game's Core/DialogBox template, pushed on the panel stack like the game's own DialogBox and InputBox.
internal sealed class Dialogs
{
    private const string Template = "Core/DialogBox";
    private const int NameLimit = 40;
    private const float WideWidth = 900;
    private const string NotAnExport = "That is not a difficulty export.";
    private const string NotSaved = "Could not save the imported difficulty.";

    private readonly PanelStack _stack;
    private readonly VisualElementLoader _loader;
    private readonly StockInputs _inputs;
    private readonly InputService _input;
    private readonly Action<string> _toast;

    public Dialogs(PanelStack stack, VisualElementLoader loader, StockInputs inputs, InputService input, Action<string> toast)
    {
        _stack = stack;
        _loader = loader;
        _inputs = inputs;
        _input = input;
        _toast = toast;
    }

    public void Ask(string title, string message, string ok, Action onOk)
    {
        var parts = Load(title, message);
        parts.Confirm.text = ok;
        parts.Cancel.text = "Cancel";
        parts.Info.ToggleDisplayStyle(false);
        var dialog = new Dialog(_stack, parts.Root, () => true, onOk, null);
        parts.Confirm.RegisterCallback(ModLog.On<ClickEvent>("Dialog confirm", _ => dialog.Confirm()));
        parts.Cancel.RegisterCallback(ModLog.On<ClickEvent>("Dialog cancel", _ => dialog.Cancel()));
        _stack.PushDialog(dialog);
    }

    // The question every switch away from unsaved changes asks: selecting another entry, and importing.
    public void AskDiscard(string name, Action onDiscard) =>
        Ask("Unsaved changes", $"Discard your changes to “{name}”?", "Discard", onDiscard);

    public void AskName(string title, string initial, Func<string, string?> error, Action<string> onOk)
    {
        var parts = Load(title, null);
        var field = _inputs.Text("NameInput");
        field.maxLength = NameLimit;
        field.SetValueWithoutNotify(initial);
        field.style.marginBottom = 4;
        var errorLine = Line("NameError", Tints.ErrorInk);
        var label = Ui.Label("NameLabel", "Name", 13, Ui.Mute);
        label.style.marginBottom = 4;
        label.style.alignSelf = Align.FlexStart;
        parts.Content.Add(label);
        parts.Content.Add(field);
        parts.Content.Add(errorLine);
        parts.Confirm.text = "OK";
        parts.Cancel.text = "Cancel";
        parts.Info.ToggleDisplayStyle(false);

        string? current = null;
        void Update()
        {
            current = error(field.value);
            errorLine.text = current ?? "";
            parts.Confirm.SetEnabled(current == null);
        }
        field.RegisterValueChangedCallback(ModLog.On<ChangeEvent<string>>("Name typed", _ => Update()));
        Update();

        var dialog = new Dialog(_stack, parts.Root, () => current == null, () => onOk(field.value), null);
        parts.Confirm.RegisterCallback(ModLog.On<ClickEvent>("Dialog confirm", _ => dialog.Confirm()));
        parts.Cancel.RegisterCallback(ModLog.On<ClickEvent>("Dialog cancel", _ => dialog.Cancel()));
        // Enter in the box confirms when the name is fine and otherwise keeps the dialog (and the box) open.
        // Esc cancels. Leaving the box with the mouse does nothing: the dialog stays, its buttons work.
        field.Q<TextElement>().SetConfirmCancelActions(_input, () => ModLog.Guard("Confirm name box", () =>
        {
            if (!dialog.Confirm() && !dialog.IsClosed)
            {
                field.schedule.Execute(() => ModLog.Guard("Refocus name box", () => field.Focus()));
            }
        }), () => ModLog.Guard("Cancel name box", dialog.Cancel));
        _stack.PushDialog(dialog);
        field.Focus();
        field.SelectAll();
        // The text element applies its own selection when it gains focus; select again after that has run.
        field.schedule.Execute(() => ModLog.Guard("Select name", () => field.SelectAll()));
    }

    // unsavedName gives the name of the entry that has unsaved changes, or null; importing switches to the new entry,
    // so it asks first (on top of this dialog) and Cancel there leaves this dialog and its text as they were.
    public void ImportExport(string json, Func<string, ImportResult> import, Func<string?>? unsavedName = null)
    {
        var parts = Load("Import / export", "This difficulty as JSON. Paste another one here to import it.");
        parts.Box.style.maxWidth = 700;
        parts.Message.style.alignSelf = Align.FlexStart;

        var field = _inputs.Text("ImportExportText");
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
        var line = Line("ImportExportStatus", Tints.ErrorInk);
        parts.Content.Add(field);
        parts.Content.Add(line);
        field.RegisterValueChangedCallback(ModLog.On<ChangeEvent<string>>("Import text typed", _ => line.text = ""));

        // The order of the mockup: Copy, Close, Import pasted.
        parts.Info.text = "Copy";
        parts.Cancel.text = "Close";
        parts.Confirm.text = "Import pasted";
        parts.Buttons.Clear();
        parts.Buttons.Add(parts.Info);
        parts.Buttons.Add(parts.Cancel);
        parts.Buttons.Add(parts.Confirm);

        // Enter must not confirm here: in the box it adds a line, elsewhere it does nothing.
        var dialog = new Dialog(_stack, parts.Root, () => false, () => { }, null);
        parts.Cancel.RegisterCallback(ModLog.On<ClickEvent>("Dialog cancel", _ => dialog.Cancel()));
        parts.Info.RegisterCallback(ModLog.On<ClickEvent>("Copy export", _ =>
        {
            GUIUtility.systemCopyBuffer = field.value;
            line.style.color = Ui.Mute;
            line.text = "Copied.";
            _toast("Copied.");
        }));
        void RunImport()
        {
            if (dialog.IsClosed)
            {
                return;
            }
            var result = import(field.value);
            if (result == ImportResult.Imported)
            {
                dialog.Cancel();
                return;
            }
            line.style.color = Tints.ErrorInk;
            line.text = result == ImportResult.NotSaved ? NotSaved : NotAnExport;
        }
        parts.Confirm.RegisterCallback(ModLog.On<ClickEvent>("Import pasted", _ =>
        {
            if (dialog.IsClosed)
            {
                return;
            }
            var unsaved = unsavedName?.Invoke();
            if (unsaved == null)
            {
                RunImport();
            }
            else
            {
                AskDiscard(unsaved, RunImport);
            }
        }));
        // Esc in the box restores its text and leaves it; the focus-out then closes the dialog.
        field.Q<TextElement>().SetConfirmCancelActions(_input, () => { }, () => ModLog.Guard("Cancel import box", dialog.Cancel));
        _stack.PushDialog(dialog);
    }

    public void Show(string title, VisualElement content)
    {
        var parts = Load(title, null);
        parts.Box.style.width = WideWidth;
        parts.Box.style.maxWidth = WideWidth;
        parts.Content.Add(content);
        parts.Confirm.text = "Close";
        parts.Cancel.ToggleDisplayStyle(false);
        parts.Info.ToggleDisplayStyle(false);
        var dialog = new Dialog(_stack, parts.Root, () => true, () => { }, null);
        parts.Confirm.RegisterCallback(ModLog.On<ClickEvent>("Dialog confirm", _ => dialog.Confirm()));
        _stack.PushDialog(dialog);
    }

    // Called while the screen is built: a changed game template must lead to the stock screen, not to a failure later.
    public void Verify()
    {
        Load("Check", "Check");
        _inputs.Text("VerifyInput");
    }

    // A fresh template for every dialog. The title and the message show player or file text, so no rich text.
    private Parts Load(string title, string? message)
    {
        var root = _loader.LoadVisualElement(Template);
        var parts = new Parts(
            root,
            Need<VisualElement>(root, "Box"),
            Need<VisualElement>(root, "Content"),
            Need<Label>(root, "Message"),
            Need<VisualElement>(root, "Buttons"),
            Need<Button>(root, "ConfirmButton"),
            Need<Button>(root, "CancelButton"),
            Need<Button>(root, "InfoButton"));
        foreach (var button in new[] { parts.Confirm, parts.Cancel, parts.Info })
        {
            button.focusable = false;
        }
        var titleLabel = Ui.Label("DialogTitle", title, 18);
        titleLabel.enableRichText = false;
        titleLabel.style.marginBottom = 10;
        titleLabel.style.alignSelf = Align.FlexStart;
        parts.Content.Insert(0, titleLabel);
        parts.Message.enableRichText = false;
        if (string.IsNullOrEmpty(message))
        {
            parts.Message.RemoveFromHierarchy();
        }
        else
        {
            parts.Message.text = message;
        }
        return parts;
    }

    private static T Need<T>(VisualElement root, string name) where T : VisualElement =>
        root.Q<T>(name) ?? throw new InvalidOperationException("The game's dialog box has no " + typeof(T).Name + " named " + name + ".");

    private static Label Line(string name, Color color)
    {
        var line = Ui.Label(name, "", 13, color);
        line.enableRichText = false;
        line.style.minHeight = 20;
        line.style.marginBottom = 12;
        return line;
    }

    private sealed record Parts(
        VisualElement Root, VisualElement Box, VisualElement Content, Label Message, VisualElement Buttons,
        Button Confirm, Button Cancel, Button Info);

    // Modelled on the game's DialogBox. It can be closed only once, so a double click or Enter plus a click
    // cannot run the callback twice. It closes first and then runs the callback, which may open another dialog.
    private sealed class Dialog : IPanelController
    {
        private readonly PanelStack _stack;
        private readonly VisualElement _root;
        private readonly Func<bool> _canConfirm;
        private readonly Action _onConfirm;
        private readonly Action? _onCancel;

        public Dialog(PanelStack stack, VisualElement root, Func<bool> canConfirm, Action onConfirm, Action? onCancel)
        {
            _stack = stack;
            _root = root;
            _canConfirm = canConfirm;
            _onConfirm = onConfirm;
            _onCancel = onCancel;
        }

        public bool IsClosed { get; private set; }

        public VisualElement GetPanel() => _root;

        public bool OnUIConfirmed() => ModLog.Guard("Dialog confirm key", Confirm, false);

        public void OnUICancelled() => ModLog.Guard("Dialog cancel key", Cancel);

        public bool Confirm()
        {
            if (IsClosed || !_canConfirm())
            {
                return false;
            }
            Close();
            ModLog.Guard("Dialog confirm action", _onConfirm);
            return true;
        }

        public void Cancel()
        {
            if (Close())
            {
                if (_onCancel != null)
                {
                    ModLog.Guard("Dialog cancel action", _onCancel);
                }
            }
        }

        private bool Close()
        {
            if (IsClosed)
            {
                return false;
            }
            IsClosed = true;
            _stack.Pop(this);
            return true;
        }
    }
}
