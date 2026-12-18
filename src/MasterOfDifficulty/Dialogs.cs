using System;
using Timberborn.CoreUI;
using Timberborn.InputSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Stub: filled in by a later task.
internal sealed class Dialogs
{
    public Dialogs(PanelStack stack, VisualElementLoader loader, StockInputs inputs, InputService input, Action<string> toast)
    {
    }

    public void Ask(string title, string message, string ok, Action onOk)
    {
    }

    public void AskName(string title, string initial, Func<string, string?> error, Action<string> onOk)
    {
    }

    public void ImportExport(string json, Func<string, bool> import)
    {
    }

    public void Show(string title, VisualElement content)
    {
    }
}
