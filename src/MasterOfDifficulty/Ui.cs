using System;
using MasterOfDifficulty.Core;
using UnityEngine;
using UnityEngine.UIElements;
using UiLength = UnityEngine.UIElements.Length;

namespace MasterOfDifficulty;

// The mockup's colours, and the small element helpers every part of the screen uses.
// No number may reach a style as NaN, infinity or out of range: percentages go through PercentLength.
internal static class Ui
{
    public static readonly Color Bg = Hex(0x05, 0x1a, 0x19);
    public static readonly Color Panel = Hex(0x0b, 0x23, 0x23);
    public static readonly Color Panel2 = Hex(0x14, 0x27, 0x23);
    public static readonly Color Frame = Hex(0xbb, 0xa1, 0x6c);
    public static readonly Color Plaque = Hex(0x7f, 0x6f, 0x4c);
    public static readonly Color Line = Hex(0x5d, 0x5a, 0x41);
    public static readonly Color Mute = Hex(0xcc, 0xcc, 0xcc);
    public static readonly Color Gold = Hex(0xe3, 0xc6, 0x83);
    public static readonly Color Temperate = Hex(0x78, 0xb0, 0x48);
    public static readonly Color Drought = Hex(0xe0, 0x8f, 0x2e);
    public static readonly Color Badtide = Hex(0xc8, 0x37, 0x2d);
    public static readonly Color Water = Hex(0x55, 0xb0, 0xe6);
    public static readonly Color Green = Hex(0x1f, 0x78, 0x5f);
    public static readonly Color ErrorInk = Hex(0xff, 0x8f, 0x78);
    public static readonly Color Dark = Hex(0x1a, 0x14, 0x08);

    private static Texture2D? _mixTexture;

    // The mockup's 135 degree stripe of drought and badtide, 4 pixels each. Repeats seamlessly.
    // Unity's == null is also true for a texture it has destroyed (a scene change), which is then made again.
    public static Texture2D MixTexture
    {
        get
        {
            if (_mixTexture == null)
            {
                _mixTexture = CreateMixTexture();
            }
            return _mixTexture;
        }
    }

    public static Label Label(string name, string text, int size, Color? color = null)
    {
        var label = new Label(text) { name = name };
        label.style.fontSize = size;
        label.style.color = color ?? Color.white;
        label.style.whiteSpace = WhiteSpace.Normal;
        return label;
    }

    public static VisualElement Box(string name) => new() { name = name };

    public static VisualElement Row(string name)
    {
        var row = Box(name);
        row.style.flexDirection = FlexDirection.Row;
        return row;
    }

    // A row whose children sit on one middle line.
    public static VisualElement CenteredRow(string name)
    {
        var row = Row(name);
        row.style.alignItems = Align.Center;
        return row;
    }

    public static Color Hex(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f, 1f);

    public static double ClampPercent(double value) => double.IsNaN(value) ? 0 : Math.Min(100, Math.Max(0, value));

    public static StyleLength PercentLength(double value) => new(UiLength.Percent((float)ClampPercent(value)));

    public static Color Alpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

    // A label that never interprets rich text: it can show a name the player typed.
    public static Label PlainText(string name, string text, int size, Color? color = null)
    {
        var label = Label(name, text, size, color);
        label.enableRichText = false;
        return label;
    }

    // Sets the corners too: without a radius they become square.
    public static void Border(VisualElement e, Color color, float width, float radius = 0)
    {
        BorderColor(e, color);
        e.style.borderTopWidth = e.style.borderRightWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = width;
        Corners(e, radius);
    }

    public static void BorderColor(VisualElement e, Color color) =>
        e.style.borderTopColor = e.style.borderRightColor = e.style.borderBottomColor = e.style.borderLeftColor = color;

    public static void Corners(VisualElement e, float radius) =>
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius =
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;

    public static void Padding(VisualElement e, float vertical, float horizontal)
    {
        e.style.paddingTop = e.style.paddingBottom = vertical;
        e.style.paddingLeft = e.style.paddingRight = horizontal;
    }

    public static void Show(VisualElement e, bool visible) => e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

    // Out of the layout, at these distances from the edges of its parent. An edge that is left out stays free.
    public static void Pin(VisualElement e, float? left = null, float? right = null, float? top = null, float? bottom = null)
    {
        e.style.position = Position.Absolute;
        e.style.left = OrUnset(left);
        e.style.right = OrUnset(right);
        e.style.top = OrUnset(top);
        e.style.bottom = OrUnset(bottom);
    }

    private static StyleLength OrUnset(float? value) => value is { } set ? new StyleLength(set) : StyleKeyword.Null;

    public static void Size(VisualElement e, float width, float height)
    {
        e.style.width = width;
        e.style.height = height;
    }

    public static void Margin(VisualElement e, float vertical, float horizontal)
    {
        e.style.marginTop = e.style.marginBottom = vertical;
        e.style.marginLeft = e.style.marginRight = horizontal;
    }

    // Takes the free space, and gives way when there is too little.
    public static void Fill(VisualElement e)
    {
        e.style.flexGrow = 1;
        e.style.flexShrink = 1;
    }

    // One line that ends in "..." when it does not fit.
    public static void OneLine(Label label)
    {
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.overflow = Overflow.Hidden;
        label.style.textOverflow = TextOverflow.Ellipsis;
    }

    // An icon in the middle of a larger area that takes the mouse. The icon is drawn in the box's text colour.
    public static VisualElement IconBox(string name, VisualElement icon, Color color, float width, float height)
    {
        var box = Box(name);
        Size(box, width, height);
        box.style.flexShrink = 0;
        box.style.alignItems = Align.Center;
        box.style.justifyContent = Justify.Center;
        box.style.color = color;
        icon.pickingMode = PickingMode.Ignore;
        box.Add(icon);
        return box;
    }

    // what names the element in the log.
    public static void OnHover(VisualElement e, string what, Action enter, Action leave)
    {
        e.RegisterCallback(ModLog.On<PointerEnterEvent>(what + " hover", _ => enter()));
        e.RegisterCallback(ModLog.On<PointerLeaveEvent>(what + " leave", _ => leave()));
    }

    public static VisualElement Swatch(string name, float size, Color color)
    {
        var square = Box(name);
        square.style.width = square.style.height = size;
        square.style.flexShrink = 0;
        Corners(square, 2);
        square.style.backgroundColor = color;
        return square;
    }

    public static Color HazardColor(Hazard hazard) => hazard == Hazard.Drought ? Drought : Badtide;

    // The colour of a dry season: orange for droughts only, red for badtides only, 8x8 stripes of both for a mix.
    public static void PaintDry(VisualElement e, bool drought, bool badtide)
    {
        if (drought && badtide)
        {
            e.style.backgroundColor = Color.clear;
            e.style.backgroundImage = new StyleBackground(MixTexture);
            e.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
            e.style.backgroundSize = new BackgroundSize(8, 8);
            return;
        }
        e.style.backgroundImage = StyleKeyword.None;
        e.style.backgroundColor = badtide ? Badtide : Drought;
    }

    // Same, from the share of badtides among the dry seasons .
    public static void PaintDry(VisualElement e, double badtideShare)
    {
        var (drought, badtide) = WeatherTexts.MixOf(badtideShare);
        PaintDry(e, drought, badtide);
    }

    private static Texture2D CreateMixTexture()
    {
        const int size = 8;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point,
        };
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                texture.SetPixel(x, y, (x + y) % size < size / 2 ? Drought : Badtide);
            }
        }
        texture.Apply();
        return texture;
    }
}
