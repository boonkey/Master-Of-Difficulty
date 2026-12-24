using System;
using System.Globalization;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The lengths of the first droughts or badtides of a game. It has 16 bars, built once; Refresh shows 8 to 16 of them.
internal sealed class LengthChart
{
    public const int MinBars = 8;
    public const int MaxBars = 16;
    private const float PlotHeight = 84;
    // Rough width of one axis column and of one digit, to thin the axis numbers out when they get long.
    private const float ColumnWidth = 20;
    private const float DigitWidth = 5.5f;
    private static readonly Color DroughtRange = Ui.Hex(0xff, 0xcf, 0x7a);
    private static readonly Color BadtideRange = Ui.Hex(0xff, 0x7a, 0x68);

    private readonly Hazard _hazard;
    private readonly string _name;
    private readonly WeatherTexts _weather;
    private readonly Label _off;
    private readonly VisualElement _plot;
    private readonly VisualElement _axis;
    private readonly VisualElement _fullLine;
    private readonly Label _fullLabel;
    private readonly LengthBar[] _bars = new LengthBar[MaxBars];
    private readonly Label[] _axisLabels = new Label[MaxBars];
    private WeatherStats? _stats;

    public LengthChart(Hazard hazard, ITooltipRegistrar tooltips, WeatherTexts weather)
    {
        _hazard = hazard;
        _name = hazard + "Chart";
        _weather = weather;
        _off = Ui.PlainText(_name + "Off", "", 12, Ui.Mute);
        _off.style.marginTop = 6;
        _fullLabel = BuildFullLabel();
        _fullLine = BuildFullLine();
        _plot = BuildPlot(tooltips);
        _axis = BuildAxis();

        Root = Ui.Box(_name);
        Root.style.marginTop = 10;
        Root.style.marginBottom = 4;
        Root.style.backgroundColor = Ui.Panel2;
        Ui.Border(Root, Ui.Frame, 2, 4);
        Ui.Padding(Root, 8, 10);
        foreach (var part in new[] { BuildHeading(), _off, _plot, _axis })
        {
            Root.Add(part);
        }
    }

    public VisualElement Root { get; }

    private Label BuildHeading()
    {
        var heading = Ui.PlainText(_name + "Heading", _weather.ChartHeading(_hazard), 12, Ui.Mute);
        heading.style.unityFontStyleAndWeight = FontStyle.Bold;
        heading.style.marginBottom = 4;
        return heading;
    }

    private VisualElement BuildPlot(ITooltipRegistrar tooltips)
    {
        var area = Ui.Row(_name + "Area");
        Ui.Pin(area, left: 0, right: 0, top: PlotHeight - LengthBar.AreaHeight, bottom: 0);
        area.Add(_fullLine);
        for (var i = 0; i < MaxBars; i++)
        {
            _bars[i] = BuildBar(i + 1, tooltips);
            area.Add(_bars[i].Root);
        }
        var plot = Ui.Box(_name + "Plot");
        plot.style.height = PlotHeight;
        plot.style.borderBottomWidth = 1;
        plot.style.borderBottomColor = Ui.Line;
        plot.Add(area);
        return plot;
    }

    // Marks the longest one of full length.
    private VisualElement BuildFullLine()
    {
        var line = Ui.Box(_name + "FullLine");
        Ui.Pin(line, left: 0, right: 0);
        line.style.borderTopWidth = 1;
        line.style.borderTopColor = Ui.Alpha(Color.white, 0.33f);
        line.pickingMode = PickingMode.Ignore;
        line.Add(_fullLabel);
        return line;
    }

    private Label BuildFullLabel()
    {
        var label = Ui.PlainText(_name + "FullLabel", "", 10, Ui.Mute);
        Ui.Pin(label, right: 0, bottom: 2);
        label.pickingMode = PickingMode.Ignore;
        return label;
    }

    // k: the 1st, 2nd, ... of the game.
    private LengthBar BuildBar(int k, ITooltipRegistrar tooltips)
    {
        var bar = new LengthBar(_name + "Bar" + k, Ui.HazardColor(_hazard), _hazard == Hazard.Drought ? DroughtRange : BadtideRange);
        // Registered once; the getter reads the stats of the last refresh, and a hidden bar has none.
        tooltips.Register(bar.Root, () => ModLog.GuardText("Length chart tooltip",
            () => _stats is null || !bar.Shown ? "" : _weather.LengthTip(_hazard, k, _stats)));
        return bar;
    }

    private VisualElement BuildAxis()
    {
        var axis = Ui.Row(_name + "Axis");
        axis.style.marginTop = 2;
        for (var i = 0; i < MaxBars; i++)
        {
            _axisLabels[i] = BuildAxisLabel(i + 1);
            axis.Add(_axisLabels[i]);
        }
        return axis;
    }

    private Label BuildAxisLabel(int k)
    {
        var label = Ui.PlainText(_name + "AxisLabel" + k, "", 10, Ui.Mute);
        label.style.flexGrow = 1;
        label.style.flexBasis = 0;
        label.style.marginRight = 3;
        label.style.unityTextAlign = TextAnchor.UpperCenter;
        label.style.whiteSpace = WhiteSpace.NoWrap;
        return label;
    }

    // off: the sentence to show instead of the bars, or null. top: the days at the top of the chart.
    // cyclesBefore: how many cycles pass before the first one of this hazard can come (the badtide gate).
    public void Refresh(string? off, WeatherStats s, HazardValues values, double top, int bars, int cyclesBefore)
    {
        _stats = s;
        Ui.Show(_off, off is not null);
        Ui.Show(_plot, off is null);
        Ui.Show(_axis, off is null);
        if (off is not null)
        {
            _off.text = off;
            return;
        }
        _fullLine.style.bottom = Ui.PercentLength(values.Duration.Max / top * 100);
        _fullLabel.text = _weather.ShortDays(WeatherTexts.Number(values.Duration.Min) + "–" + WeatherTexts.Number(values.Duration.Max));
        for (var i = 0; i < MaxBars; i++)
        {
            _bars[i].Shown = i < bars;
        }
        for (var i = 0; i < bars; i++)
        {
            var isRare = s.Model.When(_hazard, i + 1).Mass < 0.1;
            _bars[i].Refresh(s.Model.LengthOf(_hazard, i + 1), top, isEarly: i < values.EarlyCycles, isRare);
        }
        RefreshAxis(bars, cyclesBefore);
    }

    // Long numbers are thinned out: only every 2nd or 3rd bar gets one.
    private void RefreshAxis(int bars, long cyclesBefore)
    {
        var digits = NumberText(cyclesBefore + bars).Length;
        var stride = Math.Max(1, (int)Math.Ceiling(digits * DigitWidth / ColumnWidth));
        for (var i = 0; i < MaxBars; i++)
        {
            Ui.Show(_axisLabels[i], i < bars);
            _axisLabels[i].text = i % stride == 0 ? NumberText(cyclesBefore + i + 1) : "";
        }
    }

    private static string NumberText(long number) => number.ToString(CultureInfo.InvariantCulture);
}
