using MasterOfDifficulty.Core;
using Timberborn.InputSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Stub: filled in by a later task.
internal sealed class HeadPanel
{
    public HeadPanel(DifficultyEditor e, StockInputs i, Dialogs d, InputService input)
    {
    }

    public VisualElement Root { get; } = new() { name = "HeadPanel" };

    public bool IsRenaming { get; private set; }

    public void Refresh()
    {
    }
}
