using System;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// One cycle as a proportional wet / dry bar with two keys under it.
internal sealed class CycleTile
{
    private readonly WeatherTexts _weather;
    private readonly Label _title;
    private readonly TileValue _value;
    private readonly VisualElement _wetFill;
    private readonly VisualElement _dryFill;
    private readonly Key _wetKey;
    private readonly Key _dryKey;
    private readonly Label _comparison;
    private string _dryTip = "";

    // tileTip: the tooltip of the whole tile, if it has one.
    public CycleTile(string name, ITooltipRegistrar tooltips, WeatherTexts weather, Func<string>? tileTip = null)
    {
        _weather = weather;
        Root = Tile.Frame(name, 170, 1);
        _title = Tile.AddNote(Root, name + "Title");
        _value = new TileValue(Root, name + "Value");
        _wetFill = Fill(name + "BarWet");
        _wetFill.style.backgroundColor = Ui.Temperate;
        _dryFill = Fill(name + "BarDry");
        Root.Add(BuildBar(name + "Bar"));

        _wetKey = new Key(name + "Wet", Ui.Temperate);
        _wetKey.Root.style.marginRight = 12;
        _dryKey = new Key(name + "Dry", Ui.Drought);
        var keys = Ui.Row(name + "Keys");
        keys.style.flexWrap = Wrap.Wrap;
        keys.Add(_wetKey.Root);
        keys.Add(_dryKey.Root);
        Root.Add(keys);
        _comparison = Tile.AddComparison(Root, name + "Compare");

        // Registered once; the getter reads the current text, and an empty text shows no tooltip.
        tooltips.Register(_dryKey.Root, () => ModLog.GuardText("Dry season tooltip", () => _dryTip));
        if (tileTip is not null)
        {
            tooltips.Register(Root, () => ModLog.GuardText("Settled cycles tooltip", tileTip));
        }
    }

    public VisualElement Root { get; }

    private VisualElement BuildBar(string name)
    {
        var bar = Ui.Row(name);
        bar.style.height = 8;
        bar.style.marginTop = 5;
        bar.style.marginBottom = 4;
        bar.style.backgroundColor = Ui.Bg;
        bar.style.overflow = Overflow.Hidden;
        Ui.Corners(bar, 4);
        bar.Add(_wetFill);
        bar.Add(_dryFill);
        return bar;
    }

    private static VisualElement Fill(string name)
    {
        var fill = Ui.Box(name);
        fill.style.height = Ui.PercentLength(100);
        return fill;
    }

    public void Refresh(string title, double wet, double dry, double badtideShare, string comparison)
    {
        var days = wet + dry;
        var hasDry = dry > 0;
        _title.text = title;
        _value.Show(WeatherTexts.Number(days), _weather.DaysUnit(days));
        _wetFill.style.width = ShareOf(wet, days);
        _dryFill.style.width = ShareOf(dry, days);
        Ui.Show(_dryFill, hasDry);
        Ui.Show(_dryKey.Root, hasDry);
        Ui.PaintDry(_dryFill, badtideShare);
        Ui.PaintDry(_dryKey.Square, badtideShare);
        _wetKey.Text.text = _weather.Wet(wet);
        _dryKey.Text.text = _weather.Dry(dry);
        _dryTip = hasDry ? _weather.DryTip(badtideShare) : "";
        _comparison.text = comparison;
    }

    private static StyleLength ShareOf(double part, double days) => Ui.PercentLength(days > 0 ? part / days * 100 : 0);

    // A coloured square with the days next to it.
    private sealed class Key
    {
        public Key(string name, Color color)
        {
            Root = Ui.Row(name + "Key");
            Root.style.alignItems = Align.Center;
            Square = Ui.Swatch(name + "Square", 10, color);
            Square.style.marginRight = 5;
            Text = Ui.PlainText(name + "KeyText", "", 13);
            Text.style.unityFontStyleAndWeight = FontStyle.Bold;
            Root.Add(Square);
            Root.Add(Text);
        }

        public VisualElement Root { get; }
        public VisualElement Square { get; }
        public Label Text { get; }
    }
}
