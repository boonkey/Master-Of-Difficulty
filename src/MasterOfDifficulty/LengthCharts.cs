using System;
using System.Globalization;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The two length charts under the Droughts and Badtides columns: one bar per drought or badtide of the game.
// Each chart has 16 bar slots built once; Refresh shows 8 to 16 of them.
internal sealed class LengthCharts
{
    private readonly Chart _drought;
    private readonly Chart _badtide;
    private readonly WeatherTexts _weather;

    public LengthCharts(VisualElement droughtSlot, VisualElement badtideSlot, ITooltipRegistrar tooltips,
        WeatherTexts weather)
    {
        _weather = weather;
        _drought = new Chart(Hazard.Drought, tooltips, weather);
        _badtide = new Chart(Hazard.Badtide, tooltips, weather);
        droughtSlot.Add(_drought.Root);
        badtideSlot.Add(_badtide.Root);
    }

    public void Refresh(GameModeValues effective, WeatherStats s)
    {
        var droughtOff = _weather.ChartOff(Hazard.Drought, effective);
        var badtideOff = _weather.ChartOff(Hazard.Badtide, effective);
        // Both charts share one height scale: the longest hazard that can happen (at least 1).
        double top = Math.Max(1, Math.Max(
            droughtOff is null ? effective.DroughtDuration.Max : 0,
            badtideOff is null ? effective.BadtideDuration.Max : 0));
        var count = Math.Min(Chart.MaxBars, Math.Max(Chart.MinBars,
            Math.Max(effective.DroughtDurationHandicapCycles, effective.BadtideDurationHandicapCycles) + 2L));
        var bars = (int)count;
        _drought.Refresh(droughtOff, s, top, bars, effective.DroughtDuration.Min, effective.DroughtDuration.Max,
            effective.DroughtDurationHandicapCycles, 0);
        _badtide.Refresh(badtideOff, s, top, bars, effective.BadtideDuration.Min, effective.BadtideDuration.Max,
            effective.BadtideDurationHandicapCycles, effective.CyclesBeforeRandomizingBadtide);
    }

    private sealed class Chart
    {
        public const int MinBars = 8;
        public const int MaxBars = 16;
        private const float AreaHeight = 68;
        private const float PlotHeight = 84;
        private const float MinRangeHeight = 3;
        // Rough width of one axis column and of one digit, to thin the axis numbers out when they get long.
        private const float ColumnWidth = 20;
        private const float DigitWidth = 5.5f;
        private static readonly Color RampTint = new(1f, 1f, 1f, 0.04f);
        private static readonly Color DroughtRange = Ui.Hex(0xff, 0xcf, 0x7a);
        private static readonly Color BadtideRange = Ui.Hex(0xff, 0x7a, 0x68);

        private readonly Hazard _hazard;
        private readonly string _kind;
        private readonly Label _off;
        private readonly VisualElement _plot;
        private readonly VisualElement _axis;
        private readonly VisualElement _fullLine;
        private readonly Label _fullLabel;
        private readonly Column[] _columns = new Column[MaxBars];
        private readonly Label[] _axisLabels = new Label[MaxBars];
        private WeatherStats? _stats;
        private readonly WeatherTexts _weather;

        public Chart(Hazard hazard, ITooltipRegistrar tooltips, WeatherTexts weather)
        {
            _weather = weather;
            _hazard = hazard;
            _kind = hazard == Hazard.Drought ? "Drought" : "Badtide";
            var name = _kind + "Chart";
            Root = Ui.Box(name);
            Root.style.marginTop = 10;
            Root.style.marginBottom = 4;
            Root.style.backgroundColor = Ui.Panel2;
            Ui.Border(Root, Ui.Frame, 2, 4);
            Ui.Padding(Root, 8, 10);

            var heading = Ui.PlainText(name + "Heading", weather.ChartHeading(hazard), 12, Ui.Mute);
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.marginBottom = 4;
            Root.Add(heading);

            _off = Ui.PlainText(name + "Off", "", 12, Ui.Mute);
            _off.style.marginTop = 6;
            Root.Add(_off);

            _plot = Ui.Box(name + "Plot");
            _plot.style.height = PlotHeight;
            _plot.style.borderBottomWidth = 1;
            _plot.style.borderBottomColor = Ui.Line;
            var area = Ui.Row(name + "Area");
            area.style.position = Position.Absolute;
            area.style.top = PlotHeight - AreaHeight;
            area.style.left = area.style.right = area.style.bottom = 0;
            _plot.Add(area);

            _fullLine = Ui.Box(name + "FullLine");
            _fullLine.style.position = Position.Absolute;
            _fullLine.style.left = _fullLine.style.right = 0;
            _fullLine.style.borderTopWidth = 1;
            _fullLine.style.borderTopColor = Ui.Alpha(Color.white, 0.33f);
            _fullLine.pickingMode = PickingMode.Ignore;
            _fullLabel = Ui.PlainText(name + "FullLabel", "", 10, Ui.Mute);
            _fullLabel.style.position = Position.Absolute;
            _fullLabel.style.right = 0;
            _fullLabel.style.bottom = 2;
            _fullLabel.pickingMode = PickingMode.Ignore;
            _fullLine.Add(_fullLabel);
            area.Add(_fullLine);

            _axis = Ui.Row(name + "Axis");
            _axis.style.marginTop = 2;
            var barColor = hazard == Hazard.Drought ? Ui.Drought : Ui.Badtide;
            var rangeColor = hazard == Hazard.Drought ? DroughtRange : BadtideRange;
            for (var i = 0; i < MaxBars; i++)
            {
                var column = new Column(name + "Bar" + (i + 1), barColor, rangeColor);
                _columns[i] = column;
                area.Add(column.Root);
                var k = i + 1;
                // Registered once; the getter reads the stats of the last refresh, and a hidden bar has none.
                tooltips.Register(column.Root, () => ModLog.GuardText("Length chart tooltip",
                    () => _stats is null || !column.Shown ? "" : _weather.LengthTip(_hazard, k, _stats)));

                var label = Ui.PlainText(name + "AxisLabel" + (i + 1), "", 10, Ui.Mute);
                label.style.flexGrow = 1;
                label.style.flexBasis = 0;
                label.style.marginRight = 3;
                label.style.unityTextAlign = TextAnchor.UpperCenter;
                label.style.whiteSpace = WhiteSpace.NoWrap;
                _axisLabels[i] = label;
                _axis.Add(label);
            }
            Root.Add(_plot);
            Root.Add(_axis);
        }

        public VisualElement Root { get; }

        // firstIndex: how many cycles pass before the first one of this hazard can show (the badtide gate).
        public void Refresh(string? off, WeatherStats s, double top, int bars, double fullMin, double fullMax,
            int rampCycles, int firstIndex)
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

            _fullLine.style.bottom = Ui.PercentLength(fullMax / top * 100);
            _fullLabel.text = _weather.ShortDays(WeatherTexts.Number(fullMin) + "–" + WeatherTexts.Number(fullMax));

            var longest = (firstIndex + (long)bars).ToString(CultureInfo.InvariantCulture).Length;
            var stride = Math.Max(1, (int)Math.Ceiling(longest * DigitWidth / ColumnWidth));
            for (var i = 0; i < MaxBars; i++)
            {
                var column = _columns[i];
                var shown = i < bars;
                column.Shown = shown;
                Ui.Show(column.Root, shown);
                Ui.Show(_axisLabels[i], shown);
                if (!shown)
                {
                    continue;
                }
                var k = i + 1;
                var length = s.Model.LengthOf(_hazard, k);
                var rare = s.Model.When(_hazard, k).Mass < 0.1;
                column.Update(length.Min / top * 100, (length.Max - length.Min) / top * 100, rampCycles > 0 && i < rampCycles, rare);
                _axisLabels[i].text = i % stride == 0
                    ? (firstIndex + (long)k).ToString(CultureInfo.InvariantCulture)
                    : "";
            }
        }

        // One bar slot: the minimum part below, the range part (lighter) on top.
        private sealed class Column
        {
            private readonly VisualElement _minimum;
            private readonly VisualElement _range;

            public Column(string name, Color barColor, Color rangeColor)
            {
                Root = Ui.Box(name);
                Root.style.flexGrow = 1;
                Root.style.flexBasis = 0;
                Root.style.marginRight = 3;
                Root.style.borderTopLeftRadius = Root.style.borderTopRightRadius = 2;
                _minimum = Part(name + "Min", barColor);
                _range = Part(name + "Range", rangeColor);
                _range.style.borderTopLeftRadius = _range.style.borderTopRightRadius = 2;
                _minimum.style.bottom = 0;
                Root.Add(_minimum);
                Root.Add(_range);
            }

            public VisualElement Root { get; }

            public bool Shown { get; set; }

            public void Update(double minimumPercent, double rangePercent, bool ramp, bool rare)
            {
                Root.style.backgroundColor = ramp ? RampTint : Color.clear;
                _minimum.style.height = Ui.PercentLength(minimumPercent);
                _range.style.bottom = Ui.PercentLength(minimumPercent);
                // At least 3 units high, so a range of 1 day stays visible next to a 30-day scale.
                var rangeUnits = Ui.ClampPercent(rangePercent) / 100 * AreaHeight;
                _range.style.height = rangeUnits < MinRangeHeight
                    ? new StyleLength(MinRangeHeight)
                    : Ui.PercentLength(rangePercent);
                _minimum.style.opacity = _range.style.opacity = rare ? 0.35f : 1f;
            }

            private static VisualElement Part(string name, Color color)
            {
                var part = Ui.Box(name);
                part.style.position = Position.Absolute;
                part.style.left = Ui.PercentLength(18);
                part.style.right = Ui.PercentLength(18);
                part.style.backgroundColor = color;
                part.pickingMode = PickingMode.Ignore;
                return part;
            }
        }
    }
}
