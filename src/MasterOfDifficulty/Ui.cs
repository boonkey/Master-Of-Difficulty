using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Colours from the mockup's :root, and the small element helpers every part of the screen uses.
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
    private static Texture2D? _mixTexture;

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

    private static Color Hex(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f, 1f);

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
