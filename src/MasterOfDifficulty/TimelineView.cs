using System;
using System.Collections.Generic;
using System.Globalization;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The 300-day weather timeline. The ruler is built once; season blocks and start windows are pooled elements
// that Refresh reuses (extra ones are hidden). Tooltip texts are computed when the mouse enters a block.
internal sealed class TimelineView
{
    private const int Days = WeatherStats.Days;
    // The mockup's track is 300% of the scroller; the main column is about 950 units, so about 910 inside the frame.
    private const float DefaultViewportWidth = 910;
    private const float FallbackStep = 450;
    private static readonly Color BlockLabelColor = Ui.Dark;

    private readonly ITooltipRegistrar _tooltips;
    private readonly ScrollView _scroller;
    private readonly VisualElement _track;
    private readonly VisualElement _band;
    private readonly VisualElement _range;
    private readonly List<Block> _temperate = new();
    private readonly List<Block> _hazard = new();
    private readonly List<VisualElement> _hazardWindows = new();
    private readonly List<VisualElement> _temperateWindows = new();
    private WeatherStats? _last;
    private readonly Texts _texts;
    private readonly WeatherTexts _weather;

    public TimelineView(StockInputs inputs, ITooltipRegistrar tooltips, Texts texts, WeatherTexts weather,
        Action onTip, Action onHelp)
    {
        _tooltips = tooltips;
        _texts = texts;
        _weather = weather;
        Root.style.backgroundColor = Ui.Panel;
        Ui.Border(Root, Ui.Plaque, 4, 2);
        Ui.Padding(Root, 14, 14);

        Root.Add(BuildTop(inputs, onTip, onHelp));

        _scroller = inputs.Scroll("TimelineScroller");
        _scroller.mode = ScrollViewMode.Horizontal;
        _scroller.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        _scroller.horizontalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
        _scroller.focusable = true;
        // The wheel must scroll the page. ScrollView.OnScrollWheel moves horizontalScroller.value by delta * size and
        // stops propagation only when the value changed (or nestedInteractionKind is StopScrolling); with size 0 it
        // does neither, so the event bubbles up to the main scroll view.
        _scroller.mouseWheelScrollSize = 0;
        _scroller.nestedInteractionKind = ScrollView.NestedInteractionKind.Default;
        _scroller.style.backgroundColor = Ui.Panel2;
        Ui.Border(_scroller, Ui.Frame, 2, 4);
        _scroller.contentContainer.style.flexShrink = 0;
        _scroller.contentContainer.style.flexGrow = 0;

        _track = Ui.Box("TimelineTrack");
        _track.style.height = 150;
        _track.style.flexShrink = 0;
        SetTrackWidth(3 * DefaultViewportWidth);
        _scroller.contentContainer.Add(_track);
        _track.Add(BuildRuler(texts.T("Timeline.DayOne")));
        _band = Ui.Box("TimelineBand");
        _band.style.position = Position.Absolute;
        _band.style.top = 30;
        _band.style.height = 62;
        _band.style.left = _band.style.right = 0;
        _track.Add(_band);
        _range = Ui.Box("TimelineRange");
        _range.style.position = Position.Absolute;
        _range.style.top = 100;
        _range.style.height = 44;
        _range.style.left = _range.style.right = 0;
        var rangeLabel = Ui.PlainText("TimelineRangeLabel", texts.T("Timeline.Windows"), 11, Ui.Mute);
        rangeLabel.style.position = Position.Absolute;
        rangeLabel.style.left = 6;
        rangeLabel.style.top = 32;
        rangeLabel.pickingMode = PickingMode.Ignore;
        _range.Add(rangeLabel);
        _track.Add(_range);
        Root.Add(_scroller);

        _scroller.RegisterCallback(ModLog.On<GeometryChangedEvent>("Timeline resized", _ => FitTrack()));
        _scroller.RegisterCallback(ModLog.On<PointerDownEvent>("Click on the timeline", _ => _scroller.Focus()));
        _scroller.RegisterCallback(ModLog.On<FocusInEvent>("Timeline focus in", _ => Ui.BorderColor(_scroller, Ui.Gold)));
        _scroller.RegisterCallback(ModLog.On<FocusOutEvent>("Timeline focus out", _ => Ui.BorderColor(_scroller, Ui.Frame)));
        // Trickle down so the scroll view's own key handling cannot take the arrows first.
        _scroller.RegisterCallback(ModLog.On<KeyDownEvent>("Key in the timeline", OnKeyDown), TrickleDown.TrickleDown);

        Root.Add(BuildNav(inputs));
    }

    public VisualElement Root { get; } = new() { name = "TimelineView" };

    public void Refresh(WeatherStats s)
    {
        // Same cached stats: nothing on the timeline can have changed (the scroll position is never touched either way).
        if (ReferenceEquals(s, _last))
        {
            return;
        }
        var cycles = s.Timeline;
        var temperateUsed = 0;
        var hazardUsed = 0;
        var hazardWindowsUsed = 0;
        var temperateWindowsUsed = 0;
        foreach (var c in cycles)
        {
            if (c.Start >= Days)
            {
                continue;
            }
            // Blocks are drawn at their average length and cut at day 300.
            var temperateDays = Math.Min(c.Cycle.TemperateAvg, Days - c.Start);
            var block = Take(_temperate, temperateUsed++, _band, true);
            Place(block.Element, c.Start, temperateDays);
            block.Cycle = c;
            block.Element.text = temperateDays > 8
                ? _texts.T("Timeline.Cycle", c.Cycle.Number.ToString(CultureInfo.InvariantCulture))
                : temperateDays > 3.2 ? "#" + c.Cycle.Number.ToString(CultureInfo.InvariantCulture) : "";

            if (c.Cycle.HazardAvg > 0 && c.HazardStart < Days)
            {
                var hazard = Take(_hazard, hazardUsed++, _band, false);
                Place(hazard.Element, c.HazardStart, Math.Min(c.Cycle.HazardAvg, Days - c.HazardStart));
                hazard.Cycle = c;
                Ui.PaintDry(hazard.Element, c.Cycle.Drought.Mass > 0, c.Cycle.Badtide.Mass > 0);
            }

            if (c.Cycle.HazardAvg > 0 && c.HazardStartLo < Days)
            {
                var window = TakeWindow(_hazardWindows, hazardWindowsUsed++, "Dry", 6, Ui.Drought);
                PlaceWindow(window, c.HazardStartLo, c.HazardStartHi);
            }
            if (c.EndLo < Days)
            {
                var window = TakeWindow(_temperateWindows, temperateWindowsUsed++, "Temperate", 22, Ui.Temperate);
                PlaceWindow(window, c.EndLo, c.EndHi);
            }
        }
        for (var index = temperateUsed; index < _temperate.Count; index++)
        {
            Ui.Show(_temperate[index].Element, false);
        }
        for (var index = hazardUsed; index < _hazard.Count; index++)
        {
            Ui.Show(_hazard[index].Element, false);
        }
        HideFrom(_hazardWindows, hazardWindowsUsed);
        HideFrom(_temperateWindows, temperateWindowsUsed);
        // Only now: a refresh that threw is retried on the next call.
        _last = s;
    }

    private VisualElement BuildTop(StockInputs inputs, Action onTip, Action onHelp)
    {
        var top = Ui.Row("TimelineTop");
        top.style.flexWrap = Wrap.Wrap;
        top.style.alignItems = Align.Center;
        top.style.marginBottom = 10;

        var title = Ui.PlainText("TimelineTitle", _texts.T("Timeline.Title"), 17);
        title.style.flexGrow = 1;
        title.style.marginRight = 16;
        top.Add(title);

        var legend = Ui.Row("TimelineLegend");
        legend.style.marginRight = 16;
        AddLegend(legend, "Temperate", _texts.T("Timeline.Temperate"), Ui.Temperate);
        AddLegend(legend, "Drought", _texts.Full(GameKeys.Drought), Ui.Drought);
        AddLegend(legend, "Badtide", _texts.Full(GameKeys.Badtide), Ui.Badtide);
        top.Add(legend);

        var tip = inputs.Button("TimelineTipButton", _texts.T("Timeline.Tip"), onTip, "wide-menu-button");
        // The bulb is 15 wide from 9 on; the text comes after it. A short word sits in a 66 wide button,
        // a longer one widens it. Measured by hand: an element with a child (the bulb) does not size to its text.
        tip.style.minWidth = 0;
        tip.style.width = 66;
        tip.style.flexShrink = 0;
        tip.RegisterCallback(ModLog.On<GeometryChangedEvent>("Sizing the Tip button", _ =>
        {
            var text = tip.MeasureTextSize(tip.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
            tip.style.width = Mathf.Max(66, Mathf.Ceil(text.x) + 38);
        }));
        tip.style.height = 32;
        Ui.Padding(tip, 0, 0);
        tip.style.paddingLeft = 30;
        tip.style.paddingRight = 8;
        tip.style.marginRight = 8;
        var bulb = Icons.Bulb();
        bulb.style.position = Position.Absolute;
        bulb.style.left = 9;
        bulb.style.top = 8;
        bulb.pickingMode = PickingMode.Ignore;
        tip.Add(bulb);
        _tooltips.Register(tip, _texts.T("Timeline.TipTooltip"));
        top.Add(tip);

        var help = inputs.Button("TimelineHelpButton", "?", onHelp, "wide-menu-button");
        help.style.minWidth = 0;
        help.style.width = 32;
        help.style.height = 32;
        Ui.Padding(help, 0, 0);
        _tooltips.Register(help, _texts.T("Timeline.HelpTooltip"));
        top.Add(help);
        return top;
    }

    // id names the elements and stays the same in every language.
    private static void AddLegend(VisualElement legend, string id, string text, Color color)
    {
        var item = Ui.Row("TimelineLegend" + id);
        item.style.alignItems = Align.Center;
        item.style.marginRight = 12;
        var square = Ui.Swatch("TimelineLegendSquare" + id, 12, color);
        square.style.marginRight = 4;
        item.Add(square);
        item.Add(Ui.PlainText("TimelineLegendText" + id, text, 13, Ui.Mute));
        legend.Add(item);
    }

    private VisualElement BuildNav(StockInputs inputs)
    {
        var nav = Ui.Row("TimelineNav");
        nav.style.justifyContent = Justify.FlexEnd;
        nav.style.marginTop = 8;
        // Plain text: the game's font may lack the arrow glyphs.
        var prev = inputs.Button("TimelinePrevButton", _texts.T("Timeline.Previous"), () => Step(-1), "wide-menu-button");
        prev.style.marginRight = 8;
        nav.Add(prev);
        nav.Add(inputs.Button("TimelineNextButton", _texts.T("Timeline.Next"), () => Step(1), "wide-menu-button"));
        return nav;
    }

    // One tick per day, longer every 5, a label every 10. Built once: 301 elements.
    private static VisualElement BuildRuler(string dayOne)
    {
        var ruler = Ui.Box("TimelineRuler");
        ruler.style.position = Position.Absolute;
        ruler.style.top = 0;
        ruler.style.left = ruler.style.right = 0;
        ruler.style.height = 22;
        ruler.style.borderBottomWidth = 1;
        ruler.style.borderBottomColor = Ui.Line;
        var tick = Ui.Alpha(Color.white, 0.8f);
        for (var day = 0; day <= Days; day++)
        {
            VisualElement element;
            if (day % 10 == 0)
            {
                var label = Ui.PlainText("TimelineTick" + day, day == 0 ? dayOne : day.ToString(CultureInfo.InvariantCulture), 11,
                    day == 100 ? Ui.Gold : Color.white);
                label.style.top = 0;
                label.style.height = Ui.PercentLength(100);
                label.style.whiteSpace = WhiteSpace.NoWrap;
                label.style.paddingLeft = 4;
                label.style.paddingTop = 2;
                label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
                label.style.borderLeftWidth = 2;
                label.style.borderLeftColor = day == 100 ? Ui.Gold : tick;
                element = label;
            }
            else
            {
                element = Ui.Box("TimelineMark" + day);
                element.style.bottom = 0;
                element.style.height = day % 5 == 0 ? 9 : 4;
                element.style.borderLeftWidth = 1;
                element.style.borderLeftColor = Ui.Alpha(Color.white, day % 5 == 0 ? 0.6f : 0.25f);
            }
            element.style.position = Position.Absolute;
            element.style.left = Ui.PercentLength(day * 100.0 / Days);
            element.pickingMode = PickingMode.Ignore;
            ruler.Add(element);
        }
        return ruler;
    }

    // The block pools. Temperate blocks are labels (they carry "Cycle #n"), dry seasons plain boxes.
    private Block Take(List<Block> pool, int index, VisualElement parent, bool temperate)
    {
        if (index < pool.Count)
        {
            Ui.Show(pool[index].Element, true);
            return pool[index];
        }
        var kind = temperate ? "Temperate" : "Dry";
        var label = Ui.PlainText("Timeline" + kind + "Block" + index, "", 11, BlockLabelColor);
        label.style.position = Position.Absolute;
        label.style.top = 0;
        label.style.height = Ui.PercentLength(100);
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.overflow = Overflow.Hidden;
        label.style.unityTextAlign = TextAnchor.UpperLeft;
        label.style.unityFontStyleAndWeight = FontStyle.Bold;
        label.style.paddingLeft = 4;
        label.style.paddingTop = 3;
        label.style.paddingRight = label.style.paddingBottom = 0;
        label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
        label.style.borderRightWidth = 2;
        label.style.borderRightColor = Ui.Bg;
        if (temperate)
        {
            label.style.backgroundColor = Ui.Temperate;
        }
        var block = new Block(label);
        // One registration for the life of the element; the getter reads whichever cycle it shows now.
        _tooltips.Register(label, () => ModLog.GuardText("Timeline tooltip", () => block.Cycle is null ? ""
            : temperate ? _weather.TemperateTip(block.Cycle) : _weather.HazardTip(block.Cycle)));
        pool.Add(block);
        _band.Add(label);
        return block;
    }

    private VisualElement TakeWindow(List<VisualElement> pool, int index, string kind, float top, Color color)
    {
        if (index < pool.Count)
        {
            Ui.Show(pool[index], true);
            return pool[index];
        }
        var window = Ui.Box("TimelineWindow" + kind + index);
        window.style.position = Position.Absolute;
        window.style.top = top;
        window.style.height = 6;
        window.style.backgroundColor = Ui.Alpha(color, 0.6f);
        Ui.Corners(window, 3);
        window.pickingMode = PickingMode.Ignore;
        pool.Add(window);
        _range.Add(window);
        return window;
    }

    private static void Place(VisualElement element, double start, double length)
    {
        element.style.left = Ui.PercentLength(start / Days * 100);
        element.style.width = Ui.PercentLength(length / Days * 100);
    }

    private static void PlaceWindow(VisualElement window, double lo, double hi)
    {
        window.style.left = Ui.PercentLength(lo / Days * 100);
        window.style.width = Ui.PercentLength(Math.Max(0.3, (Math.Min(Days, hi) - lo) / Days * 100));
    }

    private static void HideFrom(List<VisualElement> pool, int used)
    {
        for (var index = used; index < pool.Count; index++)
        {
            Ui.Show(pool[index], false);
        }
    }

    // The track is three times as wide as the visible part, as in the mockup.
    private void FitTrack()
    {
        var width = _scroller.contentViewport.resolvedStyle.width;
        if (float.IsNaN(width) || width < 100)
        {
            return;
        }
        SetTrackWidth(3 * width);
    }

    private void SetTrackWidth(float width)
    {
        _track.style.width = width;
        _scroller.contentContainer.style.width = width;
    }

    private void OnKeyDown(KeyDownEvent e)
    {
        if (e.keyCode == KeyCode.RightArrow)
        {
            Step(1);
        }
        else if (e.keyCode == KeyCode.LeftArrow)
        {
            Step(-1);
        }
        else
        {
            return;
        }
        e.StopPropagation();
    }

    // Half the visible width, clamped to the ends.
    private void Step(int direction)
    {
        var viewport = _scroller.contentViewport.resolvedStyle.width;
        var step = float.IsNaN(viewport) || viewport < 100 ? FallbackStep : viewport / 2;
        var slider = _scroller.horizontalScroller;
        var target = Mathf.Clamp(slider.value + direction * step, slider.lowValue, Mathf.Max(slider.lowValue, slider.highValue));
        slider.value = target;
    }

    private sealed class Block
    {
        public Block(Label element) => Element = element;

        public Label Element { get; }

        public TimelineCycle? Cycle { get; set; }
    }
}
