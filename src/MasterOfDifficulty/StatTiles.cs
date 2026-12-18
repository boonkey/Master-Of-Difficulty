using System;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;
using UiLength = UnityEngine.UIElements.Length;

namespace MasterOfDifficulty;

// Small helpers the four view files share. No value may reach a style as NaN, infinity or out of range.
internal static class Vis
{
    public static readonly Color Dark = new(0x1a / 255f, 0x14 / 255f, 0x08 / 255f, 1f);

    public static double Percent(double value) => double.IsNaN(value) ? 0 : Math.Min(100, Math.Max(0, value));

    public static StyleLength Pct(double value) => new(UiLength.Percent((float)Percent(value)));

    public static Color Alpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

    // A label that never interprets rich text: it can show a name the player typed.
    public static Label Text(string name, string text, int size, Color? color = null)
    {
        var label = Ui.Label(name, text, size, color);
        label.enableRichText = false;
        return label;
    }

    public static void Border(VisualElement e, Color color, float width, float radius = 0)
    {
        e.style.borderTopColor = e.style.borderRightColor = e.style.borderBottomColor = e.style.borderLeftColor = color;
        e.style.borderTopWidth = e.style.borderRightWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = width;
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;
    }

    public static void Padding(VisualElement e, float vertical, float horizontal)
    {
        e.style.paddingTop = e.style.paddingBottom = vertical;
        e.style.paddingLeft = e.style.paddingRight = horizontal;
    }

    public static void Show(VisualElement e, bool visible) => e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

    public static VisualElement Swatch(string name, float size, Color color)
    {
        var square = Ui.Box(name);
        square.style.width = square.style.height = size;
        square.style.flexShrink = 0;
        square.style.borderTopLeftRadius = square.style.borderTopRightRadius =
            square.style.borderBottomLeftRadius = square.style.borderBottomRightRadius = 2;
        square.style.backgroundColor = color;
        return square;
    }

    // The colour of a dry season: orange for droughts only, red for badtides only, 8x8 stripes of both for a mix.
    public static void PaintDry(VisualElement e, bool drought, bool badtide)
    {
        if (drought && badtide)
        {
            e.style.backgroundColor = Color.clear;
            e.style.backgroundImage = new StyleBackground(Ui.MixTexture);
            e.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
            e.style.backgroundSize = new BackgroundSize(8, 8);
            return;
        }
        e.style.backgroundImage = StyleKeyword.None;
        e.style.backgroundColor = badtide ? Ui.Badtide : Ui.Drought;
    }

    // Same, from the share of badtides among the dry seasons (the thresholds HazardMix uses).
    public static void PaintDry(VisualElement e, double badtideShare) =>
        PaintDry(e, badtideShare < 1 - 1e-9, badtideShare > 1e-9);
}

// The four tiles above the timeline. Built once; Refresh only changes texts, widths and colours.
internal sealed class StatTiles
{
    private const int MaxMarks = 12;
    private const float GaugeInnerHeight = 64;
    private const float MarkHeight = 12;
    private static readonly Color GaugeBackground = new(0x1b / 255f, 0x26 / 255f, 0x30 / 255f, 1f);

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

    public StatTiles(ITooltipRegistrar t)
    {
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
        gauge.style.width = 44;
        gauge.style.height = 66;
        gauge.style.flexShrink = 0;
        gauge.style.marginRight = 12;
        gauge.style.backgroundColor = GaugeBackground;
        gauge.style.overflow = Overflow.Hidden;
        Vis.Border(gauge, Ui.Frame, 2);
        gauge.style.borderTopWidth = 0;
        gauge.style.borderTopLeftRadius = gauge.style.borderTopRightRadius = 0;
        gauge.style.borderBottomLeftRadius = gauge.style.borderBottomRightRadius = 8;
        _gaugeFill = Ui.Box("DepthGaugeFill");
        _gaugeFill.style.position = Position.Absolute;
        _gaugeFill.style.left = _gaugeFill.style.right = _gaugeFill.style.bottom = 0;
        _gaugeFill.style.backgroundColor = Ui.Water;
        gauge.Add(_gaugeFill);
        for (var i = 0; i < MaxMarks; i++)
        {
            var mark = Vis.Text("DepthGaugeMark" + i, "", 10);
            mark.style.position = Position.Absolute;
            mark.style.left = mark.style.right = 0;
            mark.style.paddingLeft = 3;
            mark.style.paddingTop = mark.style.paddingBottom = 0;
            mark.style.marginTop = mark.style.marginBottom = 0;
            mark.style.borderTopWidth = 1;
            mark.style.borderTopColor = Vis.Alpha(Color.white, 0.33f);
            mark.pickingMode = PickingMode.Ignore;
            // A huge number is cut off at the glass, not wrapped over the marks below it.
            mark.style.whiteSpace = WhiteSpace.NoWrap;
            mark.style.overflow = Overflow.Hidden;
            _marks[i] = mark;
            gauge.Add(mark);
        }
        depth.Add(gauge);

        var text = Ui.Box("DepthText");
        text.style.flexGrow = 1;
        text.style.flexShrink = 1;
        text.Add(Vis.Text("DepthLabel", "Water depth to outlast dry spells for a 3×3 pool", 12, Ui.Mute));
        (_depthValue, _depthUnit) = AddValue(text, "DepthValue");
        _depthSub = Vis.Text("DepthSub", "", 12, Ui.Mute);
        _depthCompare = Vis.Text("DepthCompare", "", 12, Ui.Mute);
        _depthCompare.style.marginTop = 2;
        text.Add(_depthSub);
        text.Add(_depthCompare);
        depth.Add(text);
        row.Add(depth);

        _first = new CycleTile("FirstCycleTile", t, null);
        _later = new CycleTile("LaterCyclesTile", t, () => _settledTip);
        row.Add(_first.Root);
        row.Add(_later.Root);

        var safe = Tile("SafeDaysTile", 170, 1);
        safe.Add(Vis.Text("SafeDaysLabel", "Minimum days until badtides", 12, Ui.Mute));
        (_safeValue, _safeUnit) = AddValue(safe, "SafeDaysValue");
        _safeSub = Vis.Text("SafeDaysSub", "", 12, Ui.Mute);
        _safeCompare = Vis.Text("SafeDaysCompare", "", 12, Ui.Mute);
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
        _gaugeFill.style.height = Vis.Pct(s.Depth > 0 ? s.WaterNeeded / scale * 100 : 0);
        var shown = scale <= MaxMarks ? (int)scale : MaxMarks;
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
                // The line sits at the level, the number just under it; the lowest stays inside the gauge.
                var y = (float)Math.Min(GaugeInnerHeight - MarkHeight, GaugeInnerHeight * (1 - Math.Min(1, level / scale)));
                if (y - lastY >= MarkHeight)
                {
                    visible = true;
                    lastY = y;
                    mark.text = WeatherTexts.Number(level);
                    mark.style.top = y;
                }
            }
            Vis.Show(mark, visible);
        }

        SetValue(_depthValue, _depthUnit, WeatherTexts.Number(s.Depth), s.Depth == 1 ? "block" : "blocks");
        _depthSub.text = WeatherTexts.LongestDry(s);
        _depthCompare.text = WeatherTexts.DepthCompared(s, baseline, baselineName);

        var c = s.FirstCycle;
        var bc = baseline.FirstCycle;
        _first.Update("First cycle", c.TemperateAvg, c.HazardAvg, c.BadtideChance,
            WeatherTexts.CycleCompared(c.TemperateAvg, c.HazardAvg, bc.TemperateAvg, bc.HazardAvg, baselineName));
        _settledTip = WeatherTexts.SettledTip(s);
        _later.Update(WeatherTexts.SettledTitle(s), s.SettledTemperateAvg, s.SettledHazardAvg, s.LongRunShare,
            WeatherTexts.CycleCompared(s.SettledTemperateAvg, s.SettledHazardAvg,
                baseline.SettledTemperateAvg, baseline.SettledHazardAvg, baselineName));

        // "77 days" is shown as a number with a small unit, "Never" as it is.
        var safe = WeatherTexts.SafeDaysValue(s);
        const string DaysSuffix = " days";
        if (safe.EndsWith(DaysSuffix, StringComparison.Ordinal))
        {
            SetValue(_safeValue, _safeUnit, safe.Substring(0, safe.Length - DaysSuffix.Length), "days");
        }
        else
        {
            SetValue(_safeValue, _safeUnit, safe, "");
        }
        var detail = WeatherTexts.SafeDaysDetail(s);
        _safeSub.text = detail;
        Vis.Show(_safeSub, detail.Length > 0);
        _safeCompare.text = WeatherTexts.SafeDaysCompared(s, baseline, baselineName);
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
        Vis.Border(tile, Ui.Frame, 2, 4);
        Vis.Padding(tile, 8, 12);
        return tile;
    }

    private static (Label Value, Label Unit) AddValue(VisualElement parent, string name)
    {
        var row = Ui.Row(name + "Row");
        row.style.alignItems = Align.FlexEnd;
        var value = Vis.Text(name, "", 22);
        value.style.flexShrink = 1;
        var unit = Vis.Text(name + "Unit", "", 13, Ui.Mute);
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
        Vis.Show(unit, unitText.Length > 0);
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

        public CycleTile(string name, ITooltipRegistrar tooltips, Func<string>? tileTip)
        {
            Root = Tile(name, 170, 1);
            _title = Vis.Text(name + "Title", "", 12, Ui.Mute);
            Root.Add(_title);
            (_value, _valueUnit) = AddValue(Root, name + "Value");

            var bar = Ui.Row(name + "Bar");
            bar.style.height = 8;
            bar.style.marginTop = 5;
            bar.style.marginBottom = 4;
            bar.style.backgroundColor = Ui.Bg;
            bar.style.overflow = Overflow.Hidden;
            bar.style.borderTopLeftRadius = bar.style.borderTopRightRadius =
                bar.style.borderBottomLeftRadius = bar.style.borderBottomRightRadius = 4;
            _wetFill = Ui.Box(name + "BarWet");
            _wetFill.style.height = Vis.Pct(100);
            _wetFill.style.backgroundColor = Ui.Temperate;
            _dryFill = Ui.Box(name + "BarDry");
            _dryFill.style.height = Vis.Pct(100);
            bar.Add(_wetFill);
            bar.Add(_dryFill);
            Root.Add(bar);

            var keys = Ui.Row(name + "Keys");
            keys.style.flexWrap = Wrap.Wrap;
            var wetKey = Ui.Row(name + "WetKey");
            wetKey.style.alignItems = Align.Center;
            wetKey.style.marginRight = 12;
            var wetSquare = Vis.Swatch(name + "WetSquare", 10, Ui.Temperate);
            wetSquare.style.marginRight = 5;
            _wetKeyText = Vis.Text(name + "WetKeyText", "", 13);
            _wetKeyText.style.unityFontStyleAndWeight = FontStyle.Bold;
            wetKey.Add(wetSquare);
            wetKey.Add(_wetKeyText);
            keys.Add(wetKey);

            _dryKey = Ui.Row(name + "DryKey");
            _dryKey.style.alignItems = Align.Center;
            _drySquare = Vis.Swatch(name + "DrySquare", 10, Ui.Drought);
            _drySquare.style.marginRight = 5;
            _dryKeyText = Vis.Text(name + "DryKeyText", "", 13);
            _dryKeyText.style.unityFontStyleAndWeight = FontStyle.Bold;
            _dryKey.Add(_drySquare);
            _dryKey.Add(_dryKeyText);
            keys.Add(_dryKey);
            Root.Add(keys);

            _compare = Vis.Text(name + "Compare", "", 12, Ui.Mute);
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
            _valueUnit.text = "days";
            _wetFill.style.width = Vis.Pct(wet / total * 100);
            var hasDry = dry > 0;
            Vis.Show(_dryFill, hasDry);
            Vis.Show(_dryKey, hasDry);
            _dryFill.style.width = Vis.Pct(dry / total * 100);
            Vis.PaintDry(_dryFill, badtideShare);
            Vis.PaintDry(_drySquare, badtideShare);
            _wetKeyText.text = WeatherTexts.Number(wet) + " wet";
            _dryKeyText.text = WeatherTexts.Number(dry) + " dry";
            _dryTip = hasDry ? "Dry season: " + WeatherTexts.HazardMix(badtideShare) : "";
            _compare.text = compare;
        }
    }
}
