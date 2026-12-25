using System.Globalization;
using MasterOfDifficulty.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The days above the timeline: one tick per day, longer every 5, a label every 10. Built once: 301 elements.
internal static class TimelineRuler
{
    private const int Days = WeatherStats.Days;

    public static VisualElement Build(string dayOne)
    {
        var ruler = Ui.Box("TimelineRuler");
        Ui.Pin(ruler, left: 0, right: 0, top: 0);
        ruler.style.height = 22;
        ruler.style.borderBottomWidth = 1;
        ruler.style.borderBottomColor = Ui.Line;
        for (var day = 0; day <= Days; day++)
        {
            ruler.Add(BuildTick(day, dayOne));
        }
        return ruler;
    }

    private static VisualElement BuildTick(int day, string dayOne)
    {
        var tick = day % 10 == 0
            ? BuildLabel(day, day == 0 ? dayOne : day.ToString(CultureInfo.InvariantCulture))
            : BuildMark(day, isLong: day % 5 == 0);
        tick.style.left = Ui.PercentLength(day * 100.0 / Days);
        tick.pickingMode = PickingMode.Ignore;
        return tick;
    }

    // Day 100 stands out.
    private static VisualElement BuildLabel(int day, string text)
    {
        var label = Ui.PlainText("TimelineTick" + day, text, 11, day == 100 ? Ui.Gold : Color.white);
        Ui.Pin(label, top: 0);
        label.style.height = Ui.PercentLength(100);
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.paddingLeft = 4;
        label.style.paddingTop = 2;
        Ui.Margin(label, 0, 0);
        label.style.borderLeftWidth = 2;
        label.style.borderLeftColor = day == 100 ? Ui.Gold : Ui.Alpha(Color.white, 0.8f);
        return label;
    }

    private static VisualElement BuildMark(int day, bool isLong)
    {
        var mark = Ui.Box("TimelineMark" + day);
        Ui.Pin(mark, bottom: 0);
        mark.style.height = isLong ? 9 : 4;
        mark.style.borderLeftWidth = 1;
        mark.style.borderLeftColor = Ui.Alpha(Color.white, isLong ? 0.6f : 0.25f);
        return mark;
    }
}
