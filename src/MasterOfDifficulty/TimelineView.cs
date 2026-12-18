using System;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Stub: filled in by a later task.
internal sealed class TimelineView
{
    public TimelineView(StockInputs i, ITooltipRegistrar t, Action onTip, Action onHelp)
    {
    }

    public VisualElement Root { get; } = new() { name = "TimelineView" };

    public void Refresh(WeatherStats s)
    {
    }
}
