using System;
using System.Text.RegularExpressions;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Text in which a colour marker such as [drought] becomes a square in front of the word after it. Each word is its
// own label in a wrapping row, so the line can break anywhere. A square and its word are one group, so no line ends
// with a lone square. Only our own texts come here: a name the player typed is never read for markers.
internal sealed class MarkedText
{
    private static readonly Regex Markers = new(@"(\[temperate\]|\[drought\]|\[badtide\]|\[mix\])");

    private readonly int _index;
    private readonly int _size;
    private readonly VisualElement _flow;
    // Words and squares so far, for their names.
    private int _count;
    // The square that waits for its word.
    private VisualElement? _square;

    private MarkedText(int index, int size)
    {
        _index = index;
        _size = size;
        _flow = Ui.Row("HelpBulletFlow" + index);
        _flow.style.flexWrap = Wrap.Wrap;
    }

    // index is the place of the text in its dialog, for the element names.
    public static VisualElement Build(string text, int index, int size)
    {
        // Text at the even places, markers at the odd ones.
        var parts = Markers.Split(text);
        var element = parts.Length == 1
            ? Ui.PlainText("HelpBulletText" + index, text, size)
            : new MarkedText(index, size).Fill(parts);
        Ui.Fill(element);
        return element;
    }

    private VisualElement Fill(string[] parts)
    {
        for (var i = 0; i < parts.Length; i++)
        {
            if (i % 2 == 1)
            {
                _square = Square(NextName("HelpSwatch"), parts[i]);
            }
            else
            {
                AddWords(parts[i]);
            }
        }
        if (_square is not null)
        {
            _flow.Add(_square);
        }
        return _flow;
    }

    private void AddWords(string text)
    {
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var label = Ui.PlainText(NextName("HelpWord"), word, _size);
            label.style.marginRight = 4;
            Fit(label);
            _flow.Add(_square is null ? label : Group(_square, label));
            _square = null;
        }
    }

    private string NextName(string kind) => $"{kind}{_index}_{_count++}";

    private VisualElement Group(VisualElement square, Label word)
    {
        var group = Ui.Row($"HelpGroup{_index}_{_count}");
        Fit(group);
        group.Add(square);
        group.Add(word);
        return group;
    }

    // Some languages have no spaces: a long run then wraps inside its own label instead of leaving the dialog.
    private static void Fit(VisualElement e)
    {
        e.style.maxWidth = Ui.PercentLength(100);
        e.style.flexShrink = 1;
    }

    private static VisualElement Square(string name, string marker)
    {
        var square = Ui.Swatch(name, 12, marker switch
        {
            "[temperate]" => Ui.Temperate,
            "[badtide]" => Ui.Badtide,
            _ => Ui.Drought,
        });
        if (marker == "[mix]")
        {
            Ui.PaintDry(square, true, true);
        }
        square.style.marginTop = 4;
        square.style.marginRight = 4;
        return square;
    }
}
