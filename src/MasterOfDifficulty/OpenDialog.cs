using System;
using Timberborn.CoreUI;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// A dialog on the panel stack, modelled on the game's DialogBox. It can be closed only once, so a double click or
// Enter plus a click cannot run the callback twice. It closes first and then runs the callback, which may open another.
internal sealed class OpenDialog : IPanelController
{
    private readonly PanelStack _stack;
    private readonly VisualElement _root;
    private readonly Func<bool> _canConfirm;
    private readonly Action _onConfirm;

    public OpenDialog(PanelStack stack, VisualElement root, Func<bool> canConfirm, Action onConfirm)
    {
        _stack = stack;
        _root = root;
        _canConfirm = canConfirm;
        _onConfirm = onConfirm;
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
        Cancel();
        ModLog.Guard("Dialog confirm action", _onConfirm);
        return true;
    }

    public void Cancel()
    {
        if (!IsClosed)
        {
            IsClosed = true;
            _stack.Pop(this);
        }
    }
}
