using System;
using MasterOfDifficulty.Core;
using Timberborn.CoreUI;
using Timberborn.InputSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The content of the dialog that asks for a name: the box, and what is wrong with the name under it.
internal sealed class NameDialog
{
    private readonly DialogBox _box;
    private readonly TextField _field;
    private readonly Label _errorLine;
    private readonly Func<string, string?> _errorOf;

    // errorOf says what is wrong with a name, or null.
    public NameDialog(DialogBox box, StockInputs inputs, Texts texts, string initial, Func<string, string?> errorOf)
    {
        _box = box;
        _errorOf = errorOf;
        var label = Ui.Label("NameLabel", texts.T("Dialog.Name"), 13, Ui.Mute);
        label.style.marginBottom = 4;
        label.style.alignSelf = Align.FlexStart;
        box.Content.Add(label);

        _field = inputs.Text("NameInput");
        _field.maxLength = Names.MaxLength;
        _field.SetValueWithoutNotify(initial);
        _field.style.marginBottom = 4;
        box.Content.Add(_field);

        _errorLine = box.AddStatusLine("NameError");
        _field.RegisterValueChangedCallback(ModLog.On<ChangeEvent<string>>("Name typed", _ => Check()));
        Check();
    }

    public string Name => _field.value;

    public bool IsFine { get; private set; }

    private void Check()
    {
        var error = _errorOf(_field.value);
        IsFine = error == null;
        _errorLine.text = error ?? "";
        _box.Confirm.SetEnabled(IsFine);
    }

    // Enter in the box confirms when the name is fine and otherwise keeps the dialog (and the box) open.
    // Esc cancels. Leaving the box with the mouse does nothing: the dialog stays, its buttons work.
    public void HandleKeys(InputService input, OpenDialog dialog) =>
        _field.Q<TextElement>().SetConfirmCancelActions(input,
            () => ModLog.Guard("Confirm name box", () => ConfirmOrStay(dialog)),
            () => ModLog.Guard("Cancel name box", dialog.Cancel));

    private void ConfirmOrStay(OpenDialog dialog)
    {
        if (!dialog.Confirm() && !dialog.IsClosed)
        {
            _field.schedule.Execute(() => ModLog.Guard("Refocus name box", () => _field.Focus()));
        }
    }

    public void SelectName()
    {
        _field.Focus();
        _field.SelectAll();
        // The text element applies its own selection when it gains focus; select again after that has run.
        _field.schedule.Execute(() => ModLog.Guard("Select name", () => _field.SelectAll()));
    }
}
