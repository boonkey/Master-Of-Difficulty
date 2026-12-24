using System;
using MasterOfDifficulty.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// A glass of stacked squares, one per block of water depth, filled up to the water that is needed.
internal sealed class DepthGauge
{
    private const int MaxMarks = 12;
    // Each block in the gauge is a square: 44 px for up to 3 blocks, then smaller, never under 22 px.
    private const float MaxBlockSide = 44;
    private const float MinBlockSide = 22;
    private const float StackHeight = 132;
    private const float BorderWidth = 2;
    private const float MarkHeight = 12;
    private static readonly Color Background = Ui.Hex(0x1b, 0x26, 0x30);

    private readonly VisualElement _fill;
    private readonly Label[] _marks = new Label[MaxMarks];

    public DepthGauge()
    {
        Root = Ui.Box("DepthGauge");
        Root.style.flexShrink = 0;
        Root.style.marginRight = 12;
        Root.style.backgroundColor = Background;
        Root.style.overflow = Overflow.Hidden;
        Ui.Border(Root, Ui.Frame, BorderWidth, 2);

        _fill = Ui.Box("DepthGaugeFill");
        Ui.Pin(_fill, left: 0, right: 0, bottom: 0);
        _fill.style.backgroundColor = Ui.Water;
        Root.Add(_fill);
        for (var i = 0; i < MaxMarks; i++)
        {
            _marks[i] = BuildMark(i);
            Root.Add(_marks[i]);
        }
    }

    public VisualElement Root { get; }

    private static Label BuildMark(int index)
    {
        var mark = Ui.PlainText("DepthGaugeMark" + index, "", 10);
        Ui.Pin(mark, left: 0, right: 0);
        mark.style.paddingLeft = 3;
        mark.style.paddingTop = mark.style.paddingBottom = 0;
        mark.style.marginTop = mark.style.marginBottom = 0;
        mark.style.borderTopWidth = 1;
        mark.style.borderTopColor = Ui.Alpha(Color.white, 0.33f);
        mark.pickingMode = PickingMode.Ignore;
        // A huge number is cut off at the glass, not wrapped over the marks below it.
        mark.style.whiteSpace = WhiteSpace.NoWrap;
        mark.style.overflow = Overflow.Hidden;
        return mark;
    }

    public void Refresh(WeatherStats s)
    {
        // The scale is the depth in blocks (at least 1); the fill is the exact water needed on that scale.
        var scale = Math.Max(s.Depth, 1);
        _fill.style.height = Ui.PercentLength(s.Depth > 0 ? s.WaterNeeded / scale * 100 : 0);
        var shown = scale <= MaxMarks ? (int)scale : MaxMarks;
        var side = Mathf.Floor(Mathf.Clamp(StackHeight / shown, MinBlockSide, MaxBlockSide));
        Ui.Size(Root, side + 2 * BorderWidth, side * shown + 2 * BorderWidth);
        PlaceMarks(scale, shown, side);
    }

    // From the top down: a number is labelled only when it is at least a text height below the last one shown.
    private void PlaceMarks(double scale, int shown, float side)
    {
        var lastY = float.NegativeInfinity;
        for (var i = MaxMarks - 1; i >= 0; i--)
        {
            // The line sits on top of its square, the number just under it.
            var y = side * shown - side * (i + 1);
            var visible = i < shown && y - lastY >= MarkHeight;
            Ui.Show(_marks[i], visible);
            if (!visible)
            {
                continue;
            }
            lastY = y;
            _marks[i].text = WeatherTexts.Number(LevelOf(i, scale));
            _marks[i].style.top = y;
            // The top square's line is the gauge's own border.
            _marks[i].style.borderTopWidth = i == shown - 1 ? 0 : 1;
        }
    }

    // Every block up to 12; above that 12 evenly spaced whole numbers, the last one the full depth.
    private static double LevelOf(int mark, double scale) =>
        scale <= MaxMarks ? mark + 1 : Math.Round(scale * (mark + 1) / MaxMarks);
}
