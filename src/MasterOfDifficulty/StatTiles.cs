using System;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The four tiles above the timeline. Built once; Refresh only changes texts, sizes and colours.
internal sealed class StatTiles
{
    private const int MaxMarks = 12;
    // Each block in the gauge is a square: 44 px for up to 3 blocks, then smaller, never under 22 px.
    private const float MaxBlockSide = 44;
    private const float MinBlockSide = 22;
    private const float GaugeStackHeight = 132;
    private const float GaugeBorder = 2;
    private const float MarkHeight = 12;
    private static readonly Color GaugeBackground = Ui.Hex(0x1b, 0x26, 0x30);

    private readonly VisualElement _gauge;
    private readonly VisualElement _gaugeFill;
    private readonly Label[] _marks = new Label[MaxMarks];
    private readonly Label _depthValue;
    private readonly Label _depthUnit;
    private readonly Label _depthSub;
    private readonly Label _depthCompare;
    private readonly CycleTile _first;
    private readonly CycleTile _later;
    private readonly Label _safeValue;
    private readonly Label _safeUnit;
    private readonly Label _safeSub;
    private readonly Label _safeCompare;
    private string _settledTip = "";
    private readonly Texts _texts;
    private readonly WeatherTexts _weather;

    public StatTiles(ITooltipRegistrar tooltips, Texts texts, WeatherTexts weather)
    {
        _texts = texts;
        _weather = weather;
        var row = Ui.Row("StatTilesRow");
        row.style.flexWrap = Wrap.Wrap;
        // Tiles have a right and bottom margin instead of a gap; this takes the last one back.
        row.style.marginRight = -12;
        row.style.marginBottom = -12;
        Root.Add(row);

        var depth = Tile("DepthTile", 280, 2);
        depth.style.flexDirection = FlexDirection.Row;
        depth.style.alignItems = Align.Center;
        var gauge = Ui.Box("DepthGauge");
        gauge.style.flexShrink = 0;
        gauge.style.marginRight = 12;
        gauge.style.backgroundColor = GaugeBackground;
        gauge.style.overflow = Overflow.Hidden;
        Ui.Border(gauge, Ui.Frame, GaugeBorder, 2);
        _gaugeFill = Ui.Box("DepthGaugeFill");
        _gaugeFill.style.position = Position.Absolute;
        _gaugeFill.style.left = _gaugeFill.style.right = _gaugeFill.style.bottom = 0;
        _gaugeFill.style.backgroundColor = Ui.Water;
        gauge.Add(_gaugeFill);
        for (var i = 0; i < MaxMarks; i++)
        {
            var mark = Ui.PlainText("DepthGaugeMark" + i, "", 10);
            mark.style.position = Position.Absolute;
            mark.style.left = mark.style.right = 0;
            mark.style.paddingLeft = 3;
            mark.style.paddingTop = mark.style.paddingBottom = 0;
            mark.style.marginTop = mark.style.marginBottom = 0;
            mark.style.borderTopWidth = 1;
            mark.style.borderTopColor = Ui.Alpha(Color.white, 0.33f);
            mark.pickingMode = PickingMode.Ignore;
            // A huge number is cut off at the glass, not wrapped over the marks below it.
            mark.style.whiteSpace = WhiteSpace.NoWrap;
            mark.style.overflow = Overflow.Hidden;
            _marks[i] = mark;
            gauge.Add(mark);
        }
        depth.Add(gauge);
        _gauge = gauge;

        var text = Ui.Box("DepthText");
        text.style.flexGrow = 1;
        text.style.flexShrink = 1;
        text.Add(Ui.PlainText("DepthLabel", texts.T("Tile.Depth"), 12, Ui.Mute));
        (_depthValue, _depthUnit) = AddValue(text, "DepthValue");
        _depthSub = Ui.PlainText("DepthSub", "", 12, Ui.Mute);
        _depthCompare = Ui.PlainText("DepthCompare", "", 12, Ui.Mute);
        _depthCompare.style.marginTop = 2;
        text.Add(_depthSub);
        text.Add(_depthCompare);
        depth.Add(text);
        row.Add(depth);

        _first = new CycleTile("FirstCycleTile", tooltips, weather, null);
        _later = new CycleTile("LaterCyclesTile", tooltips, weather, () => _settledTip);
        row.Add(_first.Root);
        row.Add(_later.Root);

        var safe = Tile("SafeDaysTile", 170, 1);
        safe.Add(Ui.PlainText("SafeDaysLabel", texts.T("Tile.SafeDays"), 12, Ui.Mute));
        (_safeValue, _safeUnit) = AddValue(safe, "SafeDaysValue");
        _safeSub = Ui.PlainText("SafeDaysSub", "", 12, Ui.Mute);
        _safeCompare = Ui.PlainText("SafeDaysCompare", "", 12, Ui.Mute);
        _safeCompare.style.marginTop = 2;
        safe.Add(_safeSub);
        safe.Add(_safeCompare);
        row.Add(safe);
    }

    public VisualElement Root { get; } = new() { name = "StatTiles" };

    public void Refresh(WeatherStats s, WeatherStats baseline, string baselineName)
    {
        // The gauge scale is the depth in blocks (at least 1); the fill is the exact water needed on that scale.
        var scale = Math.Max(s.Depth, 1);
        _gaugeFill.style.height = Ui.PercentLength(s.Depth > 0 ? s.WaterNeeded / scale * 100 : 0);
        var shown = scale <= MaxMarks ? (int)scale : MaxMarks;
        var side = Mathf.Floor(Mathf.Clamp(GaugeStackHeight / shown, MinBlockSide, MaxBlockSide));
        var inner = side * shown;
        _gauge.style.width = side + 2 * GaugeBorder;
        _gauge.style.height = inner + 2 * GaugeBorder;
        // From the top down: a number is labelled only when it is at least a text height below the last one shown.
        var lastY = float.NegativeInfinity;
        for (var i = MaxMarks - 1; i >= 0; i--)
        {
            var mark = _marks[i];
            var visible = false;
            if (i < shown)
            {
                // Every block up to 12; above that 12 evenly spaced whole numbers, the last one the full depth.
                var level = scale <= MaxMarks ? i + 1 : Math.Round(scale * (i + 1) / MaxMarks);
                // The line sits on top of its square, the number just under it.
                var y = inner - side * (i + 1);
                if (y - lastY >= MarkHeight)
                {
                    visible = true;
                    lastY = y;
                    mark.text = WeatherTexts.Number(level);
                    mark.style.top = y;
                    // The top square's line is the gauge's own border.
                    mark.style.borderTopWidth = i == shown - 1 ? 0 : 1;
                }
            }
            Ui.Show(mark, visible);
        }

        SetValue(_depthValue, _depthUnit, WeatherTexts.Number(s.Depth), _weather.BlocksUnit(s.Depth));
        _depthSub.text = _weather.LongestDry(s);
        _depthCompare.text = _weather.DepthCompared(s, baseline, baselineName);

        var c = s.FirstCycle;
        var bc = baseline.FirstCycle;
        _first.Update(_texts.T("Tile.FirstCycle"), c.TemperateAvg, c.HazardAvg, c.BadtideChance,
            _weather.CycleCompared(c.TemperateAvg, c.HazardAvg, bc.TemperateAvg, bc.HazardAvg, baselineName));
        _settledTip = _weather.SettledTip(s);
        _later.Update(_weather.SettledTitle(s), s.SettledTemperateAvg, s.SettledHazardAvg, s.LongRunShare,
            _weather.CycleCompared(s.SettledTemperateAvg, s.SettledHazardAvg,
                baseline.SettledTemperateAvg, baseline.SettledHazardAvg, baselineName));

        var (safeNumber, safeUnit) = _weather.SafeDaysValue(s);
        SetValue(_safeValue, _safeUnit, safeNumber, safeUnit);
        var detail = _weather.SafeDaysDetail(s);
        _safeSub.text = detail;
        Ui.Show(_safeSub, detail.Length > 0);
        _safeCompare.text = _weather.SafeDaysCompared(s, baseline, baselineName);
    }

    private static VisualElement Tile(string name, float basis, float grow)
    {
        var tile = Ui.Box(name);
        tile.style.flexGrow = grow;
        tile.style.flexShrink = 1;
        tile.style.flexBasis = basis;
        tile.style.minWidth = 0;
        tile.style.marginRight = 12;
        tile.style.marginBottom = 12;
        tile.style.backgroundColor = Ui.Panel2;
        tile.style.overflow = Overflow.Hidden;
        Ui.Border(tile, Ui.Frame, 2, 4);
        Ui.Padding(tile, 8, 12);
        return tile;
    }

    private static (Label Value, Label Unit) AddValue(VisualElement parent, string name)
    {
        var row = Ui.Row(name + "Row");
        row.style.alignItems = Align.FlexEnd;
        var value = Ui.PlainText(name, "", 22);
        value.style.flexShrink = 1;
        var unit = Ui.PlainText(name + "Unit", "", 13, Ui.Mute);
        unit.style.marginLeft = 4;
        unit.style.marginBottom = 3;
        unit.style.flexShrink = 0;
        row.Add(value);
        row.Add(unit);
        parent.Add(row);
        return (value, unit);
    }

    private static void SetValue(Label value, Label unit, string number, string unitText)
    {
        value.text = number;
        unit.text = unitText;
        Ui.Show(unit, unitText.Length > 0);
    }

    // One cycle as a proportional wet / dry bar with two keys under it.
    private sealed class CycleTile
    {
        private readonly Label _title;
        private readonly Label _value;
        private readonly Label _valueUnit;
        private readonly VisualElement _wetFill;
        private readonly VisualElement _dryFill;
        private readonly Label _wetKeyText;
        private readonly VisualElement _dryKey;
        private readonly VisualElement _drySquare;
        private readonly Label _dryKeyText;
        private readonly Label _compare;
        private string _dryTip = "";
        private readonly WeatherTexts _weather;

        public CycleTile(string name, ITooltipRegistrar tooltips, WeatherTexts weather, Func<string>? tileTip)
        {
            _weather = weather;
            Root = Tile(name, 170, 1);
            _title = Ui.PlainText(name + "Title", "", 12, Ui.Mute);
            Root.Add(_title);
            (_value, _valueUnit) = AddValue(Root, name + "Value");

            var bar = Ui.Row(name + "Bar");
            bar.style.height = 8;
            bar.style.marginTop = 5;
            bar.style.marginBottom = 4;
            bar.style.backgroundColor = Ui.Bg;
            bar.style.overflow = Overflow.Hidden;
            Ui.Corners(bar, 4);
            _wetFill = Ui.Box(name + "BarWet");
            _wetFill.style.height = Ui.PercentLength(100);
            _wetFill.style.backgroundColor = Ui.Temperate;
            _dryFill = Ui.Box(name + "BarDry");
            _dryFill.style.height = Ui.PercentLength(100);
            bar.Add(_wetFill);
            bar.Add(_dryFill);
            Root.Add(bar);

            var keys = Ui.Row(name + "Keys");
            keys.style.flexWrap = Wrap.Wrap;
            var wetKey = Ui.Row(name + "WetKey");
            wetKey.style.alignItems = Align.Center;
            wetKey.style.marginRight = 12;
            var wetSquare = Ui.Swatch(name + "WetSquare", 10, Ui.Temperate);
            wetSquare.style.marginRight = 5;
            _wetKeyText = Ui.PlainText(name + "WetKeyText", "", 13);
            _wetKeyText.style.unityFontStyleAndWeight = FontStyle.Bold;
            wetKey.Add(wetSquare);
            wetKey.Add(_wetKeyText);
            keys.Add(wetKey);

            _dryKey = Ui.Row(name + "DryKey");
            _dryKey.style.alignItems = Align.Center;
            _drySquare = Ui.Swatch(name + "DrySquare", 10, Ui.Drought);
            _drySquare.style.marginRight = 5;
            _dryKeyText = Ui.PlainText(name + "DryKeyText", "", 13);
            _dryKeyText.style.unityFontStyleAndWeight = FontStyle.Bold;
            _dryKey.Add(_drySquare);
            _dryKey.Add(_dryKeyText);
            keys.Add(_dryKey);
            Root.Add(keys);

            _compare = Ui.PlainText(name + "Compare", "", 12, Ui.Mute);
            _compare.style.marginTop = 2;
            Root.Add(_compare);

            // Registered once; the getter reads the current text, and an empty text shows no tooltip.
            tooltips.Register(_dryKey, () => ModLog.GuardText("Dry season tooltip", () => _dryTip));
            if (tileTip is not null)
            {
                tooltips.Register(Root, () => ModLog.GuardText("Settled cycles tooltip", tileTip));
            }
        }

        public VisualElement Root { get; }

        public void Update(string title, double wet, double dry, double badtideShare, string compare)
        {
            var total = wet + dry;
            if (!(total > 0))
            {
                total = 1;
            }
            _title.text = title;
            _value.text = WeatherTexts.Number(wet + dry);
            _valueUnit.text = _weather.DaysUnit(wet + dry);
            _wetFill.style.width = Ui.PercentLength(wet / total * 100);
            var hasDry = dry > 0;
            Ui.Show(_dryFill, hasDry);
            Ui.Show(_dryKey, hasDry);
            _dryFill.style.width = Ui.PercentLength(dry / total * 100);
            Ui.PaintDry(_dryFill, badtideShare);
            Ui.PaintDry(_drySquare, badtideShare);
            _wetKeyText.text = _weather.Wet(wet);
            _dryKeyText.text = _weather.Dry(dry);
            _dryTip = hasDry ? _weather.DryTip(badtideShare) : "";
            _compare.text = compare;
        }
    }
}
