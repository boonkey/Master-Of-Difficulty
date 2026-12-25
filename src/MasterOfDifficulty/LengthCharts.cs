using System;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The two length charts under the Droughts and Badtides columns: one bar per drought or badtide of the game.
internal sealed class LengthCharts
{
    private readonly LengthChart _drought;
    private readonly LengthChart _badtide;
    private readonly WeatherTexts _weather;

    public LengthCharts(VisualElement droughtSlot, VisualElement badtideSlot, ITooltipRegistrar tooltips,
        WeatherTexts weather)
    {
        _weather = weather;
        _drought = new LengthChart(Hazard.Drought, tooltips, weather);
        _badtide = new LengthChart(Hazard.Badtide, tooltips, weather);
        droughtSlot.Add(_drought.Root);
        badtideSlot.Add(_badtide.Root);
    }

    public void Refresh(GameModeValues effective, WeatherStats s)
    {
        var drought = effective.Of(Hazard.Drought);
        var badtide = effective.Of(Hazard.Badtide);
        var droughtOff = _weather.ChartOff(Hazard.Drought, effective);
        var badtideOff = _weather.ChartOff(Hazard.Badtide, effective);
        // Both charts share one height scale: the longest hazard that can happen (at least 1).
        var top = Math.Max(1, Math.Max(droughtOff is null ? drought.Duration.Max : 0, badtideOff is null ? badtide.Duration.Max : 0));
        var bars = (int)Math.Clamp(Math.Max(drought.EarlyCycles, badtide.EarlyCycles) + 2L, LengthChart.MinBars, LengthChart.MaxBars);
        _drought.Refresh(droughtOff, s, drought, top, bars, 0);
        _badtide.Refresh(badtideOff, s, badtide, top, bars, effective.CyclesBeforeRandomizingBadtide);
    }
}
