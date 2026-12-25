using MasterOfDifficulty.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The "Reading the timeline" and "Tip" dialogs. Their content is built each time one opens, so nothing here
// lives on between openings.
internal sealed class HelpDialogs
{
    private const int TextSize = 14;
    // The dialog box is 900 wide with 45 padding, so content gets 810. All of it must fit a height of 460.
    private const float ContentWidth = 810;
    private const float ContentMaxHeight = 460;

    private readonly Dialogs _dialogs;
    private readonly StockInputs _inputs;
    private readonly Texts _texts;
    private readonly WeatherTexts _weather;

    public HelpDialogs(Dialogs dialogs, StockInputs inputs, Texts texts, WeatherTexts weather)
    {
        _dialogs = dialogs;
        _inputs = inputs;
        _texts = texts;
        _weather = weather;
    }

    public void ShowHelp(WeatherStats s)
    {
        var scroll = NewScroll("HelpScroll");
        var content = scroll.contentContainer;
        foreach (var key in new[] { "Help.Cycle", "Help.Colours", "Help.Early", "Help.Lines", "Help.Hover" })
        {
            Bullet(content, _texts.T(key));
        }
        content.Add(HelpTable.Build(_weather.HelpRows(s), _texts));
        _dialogs.Show(_texts.T("Help.Title"), scroll);
    }

    public void ShowTip(GameModeValues effective, WeatherStats s)
    {
        var scroll = NewScroll("TipScroll");
        var content = scroll.contentContainer;

        Paragraph(content, "TipIntro", _texts.T("Tip.Intro"));
        Heading(content, _texts.T("Tip.WithThis"));
        foreach (var item in _weather.StreakTips(effective, s))
        {
            Bullet(content, item);
        }
        Heading(content, _texts.T("Tip.EarlyLengths"));
        Paragraph(content, "TipEarlyLengths", _weather.EarlyLengthsTip(effective, s));
        _dialogs.Show(_texts.T("Tip.Title"), scroll);
    }

    // The one scroll view of a dialog: texts and table together, so title and Close stay on screen.
    private ScrollView NewScroll(string name)
    {
        var scroll = _inputs.Scroll(name);
        scroll.style.width = ContentWidth;
        scroll.style.maxHeight = ContentMaxHeight;
        return scroll;
    }

    private static void Heading(VisualElement parent, string text)
    {
        var heading = Ui.PlainText("HelpHeading" + parent.childCount, text, TextSize, Ui.Gold);
        heading.style.marginTop = 14;
        heading.style.marginBottom = 4;
        parent.Add(heading);
    }

    private static void Paragraph(VisualElement parent, string name, string text)
    {
        var paragraph = Ui.PlainText(name, text, TextSize);
        paragraph.style.marginBottom = 8;
        parent.Add(paragraph);
    }

    // A list item: a small dot, then text.
    private static void Bullet(VisualElement parent, string text)
    {
        var index = parent.childCount;
        var item = Ui.Row("HelpBullet" + index);
        item.style.marginTop = item.style.marginBottom = 4;
        item.Add(Dot("HelpBulletDot" + index));
        item.Add(MarkedText.Build(text, index, TextSize));
        parent.Add(item);
    }

    private static VisualElement Dot(string name)
    {
        var dot = Ui.Swatch(name, 4, Color.white);
        dot.style.marginTop = 8;
        dot.style.marginLeft = 6;
        dot.style.marginRight = 10;
        return dot;
    }
}
