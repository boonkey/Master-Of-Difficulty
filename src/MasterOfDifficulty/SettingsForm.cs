using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Stub: filled in by a later task.
internal sealed class SettingsForm
{
    public SettingsForm(DifficultyEditor e, StockInputs i, ITooltipRegistrar t)
    {
    }

    public VisualElement Root { get; } = new() { name = "SettingsForm" };

    public VisualElement DroughtChartSlot { get; } = new() { name = "DroughtChartSlot" };

    public VisualElement BadtideChartSlot { get; } = new() { name = "BadtideChartSlot" };

    public void Refresh()
    {
    }
}
