using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The four tiles above the timeline. Built once; Refresh only changes texts, sizes and colours.
internal sealed class StatTiles
{
    private readonly Texts _texts;
    private readonly WeatherTexts _weather;
    private readonly DepthGauge _gauge = new();
    private readonly TileFigure _depth;
    private readonly CycleTile _first;
    private readonly CycleTile _later;
    private readonly TileFigure _safeDays;
    private string _settledTip = "";

    public StatTiles(ITooltipRegistrar tooltips, Texts texts, WeatherTexts weather)
    {
        _texts = texts;
        _weather = weather;

        var depthText = Ui.Box("DepthText");
        Ui.Fill(depthText);
        _depth = new TileFigure(depthText, "Depth", texts.T("Tile.Depth"));
        _first = new CycleTile("FirstCycleTile", tooltips, weather);
        _later = new CycleTile("LaterCyclesTile", tooltips, weather, () => _settledTip);
        var safeDays = Tile.Frame("SafeDaysTile", 170, 1);
        _safeDays = new TileFigure(safeDays, "SafeDays", texts.T("Tile.SafeDays"));

        Root.Add(BuildRow(BuildDepthTile(depthText), _first.Root, _later.Root, safeDays));
    }

    public VisualElement Root { get; } = new() { name = "StatTiles" };

    private static VisualElement BuildRow(params VisualElement[] tiles)
    {
        var row = Ui.Row("StatTilesRow");
        row.style.flexWrap = Wrap.Wrap;
        // Tiles have a right and bottom margin instead of a gap; this takes the last one back.
        row.style.marginRight = -12;
        row.style.marginBottom = -12;
        foreach (var tile in tiles)
        {
            row.Add(tile);
        }
        return row;
    }

    private VisualElement BuildDepthTile(VisualElement text)
    {
        var tile = Tile.Frame("DepthTile", 280, 2);
        tile.style.flexDirection = FlexDirection.Row;
        tile.style.alignItems = Align.Center;
        tile.Add(_gauge.Root);
        tile.Add(text);
        return tile;
    }

    public void Refresh(WeatherStats s, WeatherStats baseline, string baselineName)
    {
        _gauge.Refresh(s);
        _depth.Show(WeatherTexts.Number(s.Depth), _weather.BlocksUnit(s.Depth), _weather.LongestDry(s),
            _weather.DepthCompared(s, baseline, baselineName));
        RefreshCycles(s, baseline, baselineName);
        var (number, unit) = _weather.SafeDaysValue(s);
        _safeDays.Show(number, unit, _weather.SafeDaysDetail(s), _weather.SafeDaysCompared(s, baseline, baselineName));
    }

    private void RefreshCycles(WeatherStats s, WeatherStats baseline, string baselineName)
    {
        var first = s.FirstCycle;
        var firstBefore = baseline.FirstCycle;
        _first.Refresh(_texts.T("Tile.FirstCycle"), first.TemperateAvg, first.HazardAvg, first.BadtideChance,
            _weather.CycleCompared(first.TemperateAvg, first.HazardAvg, firstBefore.TemperateAvg, firstBefore.HazardAvg, baselineName));
        _settledTip = _weather.SettledTip(s);
        _later.Refresh(_weather.SettledTitle(s), s.SettledTemperateAvg, s.SettledHazardAvg, s.LongRunShare,
            _weather.CycleCompared(s.SettledTemperateAvg, s.SettledHazardAvg,
                baseline.SettledTemperateAvg, baseline.SettledHazardAvg, baselineName));
    }
}
