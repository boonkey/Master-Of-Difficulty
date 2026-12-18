using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Stub: filled in by a later task.
internal sealed class StatTiles
{
    public StatTiles(ITooltipRegistrar t)
    {
    }

    public VisualElement Root { get; } = new() { name = "StatTiles" };

    public void Refresh(WeatherStats s, WeatherStats baseline, string baselineName)
    {
    }
}
