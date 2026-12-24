using System;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The 300-day weather timeline: title, legend and help buttons, the scrolling track, and the buttons under it.
internal sealed class TimelineView
{
    // The mockup's track is 300% of the scroller; the main column is about 950 units, so about 910 inside the frame.
    private const float DefaultViewportWidth = 910;
    private const float FallbackStep = 450;
    private const float MinTipWidth = 66;

    private readonly ITooltipRegistrar _tooltips;
    private readonly Texts _texts;
    private readonly ScrollView _scroller;
    private readonly TimelineTrack _track;

    public TimelineView(StockInputs inputs, ITooltipRegistrar tooltips, Texts texts, WeatherTexts weather,
        Action onTip, Action onHelp)
    {
        _tooltips = tooltips;
        _texts = texts;
        _track = new TimelineTrack(tooltips, texts, weather);
        _scroller = BuildScroller(inputs);
        SetTrackWidth(3 * DefaultViewportWidth);

        Root.style.backgroundColor = Ui.Panel;
        Ui.Border(Root, Ui.Plaque, 4, 2);
        Ui.Padding(Root, 14, 14);
        Root.Add(BuildTop(inputs, onTip, onHelp));
        Root.Add(_scroller);
        Root.Add(BuildNav(inputs));
    }

    public VisualElement Root { get; } = new() { name = "TimelineView" };

    // The scroll position is never touched.
    public void Refresh(WeatherStats s) => _track.Refresh(s);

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
        top.Add(BuildLegend());
        top.Add(BuildTipButton(inputs, onTip));
        top.Add(BuildHelpButton(inputs, onHelp));
        return top;
    }

    private VisualElement BuildLegend()
    {
        var legend = Ui.Row("TimelineLegend");
        legend.style.marginRight = 16;
        legend.Add(LegendItem("Temperate", _texts.T("Timeline.Temperate"), Ui.Temperate));
        legend.Add(LegendItem("Drought", _texts.Full(GameKeys.Drought), Ui.Drought));
        legend.Add(LegendItem("Badtide", _texts.Full(GameKeys.Badtide), Ui.Badtide));
        return legend;
    }

    // id names the elements and stays the same in every language.
    private static VisualElement LegendItem(string id, string text, Color color)
    {
        var item = Ui.Row("TimelineLegend" + id);
        item.style.alignItems = Align.Center;
        item.style.marginRight = 12;
        var square = Ui.Swatch("TimelineLegendSquare" + id, 12, color);
        square.style.marginRight = 4;
        item.Add(square);
        item.Add(Ui.PlainText("TimelineLegendText" + id, text, 13, Ui.Mute));
        return item;
    }

    private Button BuildTipButton(StockInputs inputs, Action onTip)
    {
        var tip = SmallButton(inputs, "TimelineTipButton", _texts.T("Timeline.Tip"), onTip, MinTipWidth);
        tip.style.flexShrink = 0;
        // The bulb is 15 wide from 9 on; the text comes after it.
        tip.style.paddingLeft = 30;
        tip.style.paddingRight = 8;
        tip.style.marginRight = 8;
        tip.RegisterCallback(ModLog.On<GeometryChangedEvent>("Sizing the Tip button", _ => FitToText(tip)));
        var bulb = Icons.Bulb();
        Ui.Pin(bulb, left: 9, top: 8);
        bulb.pickingMode = PickingMode.Ignore;
        tip.Add(bulb);
        _tooltips.Register(tip, _texts.T("Timeline.TipTooltip"));
        return tip;
    }

    // A long word widens the button. Measured by hand: an element with a child (the bulb) does not size to its text.
    private static void FitToText(Button button)
    {
        var text = button.MeasureTextSize(button.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
        button.style.width = Mathf.Max(MinTipWidth, Mathf.Ceil(text.x) + 38);
    }

    private Button BuildHelpButton(StockInputs inputs, Action onHelp)
    {
        var help = SmallButton(inputs, "TimelineHelpButton", "?", onHelp, 32);
        _tooltips.Register(help, _texts.T("Timeline.HelpTooltip"));
        return help;
    }

    private static Button SmallButton(StockInputs inputs, string name, string text, Action onClick, float width)
    {
        var button = inputs.Button(name, text, onClick, "wide-menu-button");
        button.style.minWidth = 0;
        Ui.Size(button, width, 32);
        Ui.Padding(button, 0, 0);
        return button;
    }

    private ScrollView BuildScroller(StockInputs inputs)
    {
        var scroller = inputs.Scroll("TimelineScroller");
        scroller.mode = ScrollViewMode.Horizontal;
        scroller.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        scroller.horizontalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
        scroller.focusable = true;
        // The wheel must scroll the page. ScrollView.OnScrollWheel moves horizontalScroller.value by delta * size and
        // stops propagation only when the value changed (or nestedInteractionKind is StopScrolling); with size 0 it
        // does neither, so the event bubbles up to the main scroll view.
        scroller.mouseWheelScrollSize = 0;
        scroller.nestedInteractionKind = ScrollView.NestedInteractionKind.Default;
        scroller.style.backgroundColor = Ui.Panel2;
        Ui.Border(scroller, Ui.Frame, 2, 4);
        scroller.contentContainer.style.flexShrink = 0;
        scroller.contentContainer.style.flexGrow = 0;
        scroller.contentContainer.Add(_track.Root);
        HandleEvents(scroller);
        return scroller;
    }

    private void HandleEvents(ScrollView scroller)
    {
        scroller.RegisterCallback(ModLog.On<GeometryChangedEvent>("Timeline resized", _ => FitTrack()));
        scroller.RegisterCallback(ModLog.On<PointerDownEvent>("Click on the timeline", _ => scroller.Focus()));
        scroller.RegisterCallback(ModLog.On<FocusInEvent>("Timeline focus in", _ => Ui.BorderColor(scroller, Ui.Gold)));
        scroller.RegisterCallback(ModLog.On<FocusOutEvent>("Timeline focus out", _ => Ui.BorderColor(scroller, Ui.Frame)));
        // Trickle down so the scroll view's own key handling cannot take the arrows first.
        scroller.RegisterCallback(ModLog.On<KeyDownEvent>("Key in the timeline", OnKeyDown), TrickleDown.TrickleDown);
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

    // Null while the timeline has no size yet.
    private float? VisibleWidth => _scroller.contentViewport.resolvedStyle.width is >= 100 and var width ? width : null;

    // The track is three times as wide as the visible part, as in the mockup.
    private void FitTrack()
    {
        if (VisibleWidth is { } width)
        {
            SetTrackWidth(3 * width);
        }
    }

    private void SetTrackWidth(float width)
    {
        _track.Root.style.width = width;
        _scroller.contentContainer.style.width = width;
    }

    private void OnKeyDown(KeyDownEvent e)
    {
        var direction = e.keyCode switch
        {
            KeyCode.RightArrow => 1,
            KeyCode.LeftArrow => -1,
            _ => 0,
        };
        if (direction != 0)
        {
            Step(direction);
            e.StopPropagation();
        }
    }

    // Half the visible width, clamped to the ends.
    private void Step(int direction)
    {
        var step = VisibleWidth / 2 ?? FallbackStep;
        var slider = _scroller.horizontalScroller;
        slider.value = Mathf.Clamp(slider.value + direction * step, slider.lowValue, Mathf.Max(slider.lowValue, slider.highValue));
    }
}
