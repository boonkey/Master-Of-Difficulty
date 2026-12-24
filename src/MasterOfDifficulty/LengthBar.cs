using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// One bar of a length chart: the minimum part below, the range part (lighter) on top.
internal sealed class LengthBar
{
    public const float AreaHeight = 68;
    private const float MinRangeHeight = 3;
    private static readonly Color EarlyTint = new(1f, 1f, 1f, 0.04f);

    private readonly VisualElement _minimum;
    private readonly VisualElement _range;
    private bool _shown;

    public LengthBar(string name, Color minimumColor, Color rangeColor)
    {
        Root = Ui.Box(name);
        Root.style.flexGrow = 1;
        Root.style.flexBasis = 0;
        Root.style.marginRight = 3;
        RoundTop(Root);
        _minimum = Part(name + "Min", minimumColor);
        _minimum.style.bottom = 0;
        _range = Part(name + "Range", rangeColor);
        RoundTop(_range);
        Root.Add(_minimum);
        Root.Add(_range);
    }

    public VisualElement Root { get; }

    public bool Shown
    {
        get => _shown;
        set
        {
            _shown = value;
            Ui.Show(Root, value);
        }
    }

    private static void RoundTop(VisualElement e) => e.style.borderTopLeftRadius = e.style.borderTopRightRadius = 2;

    private static VisualElement Part(string name, Color color)
    {
        var part = Ui.Box(name);
        Ui.Pin(part);
        part.style.left = Ui.PercentLength(18);
        part.style.right = Ui.PercentLength(18);
        part.style.backgroundColor = color;
        part.pickingMode = PickingMode.Ignore;
        return part;
    }

    // top: the days at the top of the chart.
    public void Refresh(Core.Length length, double top, bool isEarly, bool isRare)
    {
        var minimum = length.Min / top * 100;
        var range = (length.Max - length.Min) / top * 100;
        Root.style.backgroundColor = isEarly ? EarlyTint : Color.clear;
        _minimum.style.height = Ui.PercentLength(minimum);
        _range.style.bottom = Ui.PercentLength(minimum);
        // At least 3 units high, so a range of 1 day stays visible next to a 30-day scale.
        _range.style.height = Ui.ClampPercent(range) / 100 * AreaHeight < MinRangeHeight
            ? new StyleLength(MinRangeHeight)
            : Ui.PercentLength(range);
        _minimum.style.opacity = _range.style.opacity = isRare ? 0.35f : 1f;
    }
}
