using System;
using System.Globalization;
using System.Linq;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// What scrolls in the timeline: the ruler, the season blocks, and the windows in which each season can start.
internal sealed class TimelineTrack
{
    private const int Days = WeatherStats.Days;

    private readonly ITooltipRegistrar _tooltips;
    private readonly Texts _texts;
    private readonly VisualElement _band;
    private readonly VisualElement _windows;
    private readonly ElementPool<Block> _temperate;
    private readonly ElementPool<Block> _dry;
    private readonly ElementPool<VisualElement> _dryWindows;
    private readonly ElementPool<VisualElement> _temperateWindows;
    private WeatherStats? _last;

    // A season block and the cycle it shows now.
    private sealed class Block
    {
        public Block(Label element) => Element = element;

        public Label Element { get; }
        public TimelineCycle? Cycle { get; set; }
    }

    public TimelineTrack(ITooltipRegistrar tooltips, Texts texts, WeatherTexts weather)
    {
        _tooltips = tooltips;
        _texts = texts;
        _temperate = new(index => BuildBlock("TimelineTemperateBlock" + index, Ui.Temperate, weather.TemperateTip), block => block.Element);
        _dry = new(index => BuildBlock("TimelineDryBlock" + index, null, weather.HazardTip), block => block.Element);
        _dryWindows = new(index => BuildWindow("TimelineWindowDry" + index, 6, Ui.Drought), window => window);
        _temperateWindows = new(index => BuildWindow("TimelineWindowTemperate" + index, 22, Ui.Temperate), window => window);

        _band = Strip("TimelineBand", 30, 62);
        _windows = Strip("TimelineRange", 100, 44);
        _windows.Add(BuildWindowsLabel(texts));
        Root = Ui.Box("TimelineTrack");
        Root.style.height = 150;
        Root.style.flexShrink = 0;
        Root.Add(TimelineRuler.Build(texts.T("Timeline.DayOne")));
        Root.Add(_band);
        Root.Add(_windows);
    }

    public VisualElement Root { get; }

    private static VisualElement Strip(string name, float top, float height)
    {
        var strip = Ui.Box(name);
        Ui.Pin(strip, left: 0, right: 0, top: top);
        strip.style.height = height;
        return strip;
    }

    private static Label BuildWindowsLabel(Texts texts)
    {
        var label = Ui.PlainText("TimelineRangeLabel", texts.T("Timeline.Windows"), 11, Ui.Mute);
        Ui.Pin(label, left: 6, top: 32);
        label.pickingMode = PickingMode.Ignore;
        return label;
    }

    // Temperate blocks carry "Cycle #n"; dry ones get their colour from their cycle.
    private Block BuildBlock(string name, Color? color, Func<TimelineCycle, string> tipOf)
    {
        var label = Ui.PlainText(name, "", 11, Ui.Dark);
        Ui.Pin(label, top: 0);
        label.style.height = Ui.PercentLength(100);
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.overflow = Overflow.Hidden;
        label.style.unityTextAlign = TextAnchor.UpperLeft;
        label.style.unityFontStyleAndWeight = FontStyle.Bold;
        Ui.Padding(label, 0, 0);
        label.style.paddingLeft = 4;
        label.style.paddingTop = 3;
        Ui.Margin(label, 0, 0);
        label.style.borderRightWidth = 2;
        label.style.borderRightColor = Ui.Bg;
        if (color is { } fixedColor)
        {
            label.style.backgroundColor = fixedColor;
        }
        var block = new Block(label);
        // One registration for the life of the element; the getter reads whichever cycle it shows now.
        _tooltips.Register(label, () => ModLog.GuardText("Timeline tooltip", () => block.Cycle is null ? "" : tipOf(block.Cycle)));
        _band.Add(label);
        return block;
    }

    private VisualElement BuildWindow(string name, float top, Color color)
    {
        var window = Ui.Box(name);
        Ui.Pin(window, top: top);
        window.style.height = 6;
        window.style.backgroundColor = Ui.Alpha(color, 0.6f);
        Ui.Corners(window, 3);
        window.pickingMode = PickingMode.Ignore;
        _windows.Add(window);
        return window;
    }

    public void Refresh(WeatherStats s)
    {
        // Same cached stats: nothing on the timeline can have changed.
        if (ReferenceEquals(s, _last))
        {
            return;
        }
        _temperate.StartOver();
        _dry.StartOver();
        _dryWindows.StartOver();
        _temperateWindows.StartOver();
        foreach (var cycle in s.Timeline.Where(cycle => cycle.Start < Days))
        {
            ShowCycle(cycle);
        }
        _temperate.HideRest();
        _dry.HideRest();
        _dryWindows.HideRest();
        _temperateWindows.HideRest();
        // Only now: a refresh that threw is retried on the next call.
        _last = s;
    }

    private void ShowCycle(TimelineCycle c)
    {
        var temperate = ShowBlock(_temperate, c, c.Start, c.Cycle.TemperateAvg);
        temperate.text = BlockText(c.Cycle.Number.ToString(CultureInfo.InvariantCulture), Math.Min(c.Cycle.TemperateAvg, Days - c.Start));
        var hasDry = c.Cycle.HazardAvg > 0;
        if (hasDry && c.HazardStart < Days)
        {
            var dry = ShowBlock(_dry, c, c.HazardStart, c.Cycle.HazardAvg);
            Ui.PaintDry(dry, c.Cycle.Drought.Mass > 0, c.Cycle.Badtide.Mass > 0);
        }
        if (hasDry)
        {
            ShowWindow(_dryWindows, c.HazardStartLo, c.HazardStartHi);
        }
        ShowWindow(_temperateWindows, c.EndLo, c.EndHi);
    }

    // Blocks are drawn at their average length and cut at the last day.
    private static Label ShowBlock(ElementPool<Block> pool, TimelineCycle cycle, double start, double length)
    {
        var block = pool.Take();
        block.Cycle = cycle;
        block.Element.style.left = PercentOfDays(start);
        block.Element.style.width = PercentOfDays(Math.Min(length, Days - start));
        return block.Element;
    }

    // As much as fits in a block of that many days.
    private string BlockText(string number, double days) => days switch
    {
        > 8 => _texts.T("Timeline.Cycle", number),
        > 3.2 => "#" + number,
        _ => "",
    };

    // From the earliest to the latest start. A window past the last day is not shown, a very narrow one is widened.
    private static void ShowWindow(ElementPool<VisualElement> pool, double earliest, double latest)
    {
        if (earliest >= Days)
        {
            return;
        }
        var window = pool.Take();
        window.style.left = PercentOfDays(earliest);
        window.style.width = Ui.PercentLength(Math.Max(0.3, (Math.Min(Days, latest) - earliest) / Days * 100));
    }

    private static StyleLength PercentOfDays(double days) => Ui.PercentLength(days / Days * 100);
}
