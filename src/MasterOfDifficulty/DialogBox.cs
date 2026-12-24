using System;
using Timberborn.CoreUI;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The elements of the game's Core/DialogBox template, a fresh one for every dialog.
internal sealed class DialogBox
{
    private const string Template = "Core/DialogBox";

    // The title and the message show player or file text, so no rich text.
    public DialogBox(VisualElementLoader loader, string title, string? message)
    {
        Root = loader.LoadVisualElement(Template);
        Box = Need<VisualElement>("Box");
        Content = Need<VisualElement>("Content");
        Message = Need<Label>("Message");
        Buttons = Need<VisualElement>("Buttons");
        Confirm = NeedButton("ConfirmButton");
        Cancel = NeedButton("CancelButton");
        Info = NeedButton("InfoButton");
        AddTitle(title);
        SetMessage(message);
    }

    public VisualElement Root { get; }
    public VisualElement Box { get; }
    public VisualElement Content { get; }
    public Label Message { get; }
    public VisualElement Buttons { get; }
    public Button Confirm { get; }
    public Button Cancel { get; }
    public Button Info { get; }

    // One or two buttons: without a text for Cancel there is only the first.
    public void SetButtons(string confirm, string? cancel)
    {
        Confirm.text = confirm;
        Cancel.text = cancel ?? "";
        Cancel.ToggleDisplayStyle(cancel != null);
        Info.ToggleDisplayStyle(false);
    }

    public void CancelOnClick(OpenDialog dialog) =>
        Cancel.RegisterCallback(ModLog.On<ClickEvent>("Dialog cancel", _ => dialog.Cancel()));

    // A line under a text box, for an error or a result.
    public Label AddStatusLine(string name)
    {
        var line = Ui.PlainText(name, "", 13, Ui.ErrorInk);
        line.style.minHeight = 20;
        line.style.marginBottom = 12;
        Content.Add(line);
        return line;
    }

    private Button NeedButton(string name)
    {
        var button = Need<Button>(name);
        button.focusable = false;
        return button;
    }

    private T Need<T>(string name) where T : VisualElement =>
        Root.Q<T>(name) ?? throw new InvalidOperationException("The game's dialog box has no " + typeof(T).Name + " named " + name + ".");

    private void AddTitle(string title)
    {
        var label = Ui.PlainText("DialogTitle", title, 18);
        label.style.marginBottom = 10;
        label.style.alignSelf = Align.FlexStart;
        Content.Insert(0, label);
    }

    private void SetMessage(string? message)
    {
        Message.enableRichText = false;
        if (string.IsNullOrEmpty(message))
        {
            Message.RemoveFromHierarchy();
            return;
        }
        Message.text = message;
    }
}
