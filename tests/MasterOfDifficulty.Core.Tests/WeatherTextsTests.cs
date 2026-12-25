using System.Text.RegularExpressions;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using MasterOfDifficulty.Core;
using MasterOfDifficulty.Core.Tests.Localization;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

// Sentences exported from the mockup by tests/golden/export.js (texts.json): the 3 presets, then 20 random modes.
public class WeatherTextsTests
{
    private const string Normal = "Normal";

    private static readonly WeatherTexts Weather = new(TestTexts.English);

    private static readonly Lazy<JsonElement[]> Modes = new(() => Golden.Modes("texts.json"));

    private static readonly WeatherStats Base = WeatherStats.For(Presets.Normal);

    private static string? Str(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetString();

    private static JsonElement Tile(JsonElement mode, string id) =>
        mode.GetProperty("tiles").EnumerateArray().Single(t => t.GetProperty("id").GetString() == id);

    [Fact]
    public void GoldenFileHasThePresetsAndTwentyRandomModes() => Assert.Equal(23, Modes.Value.Length);

    // One test per topic, over every mode of the mockup.
    private static void EveryMode(Action<JsonElement, GameModeValues, WeatherStats, Differences> check) =>
        Golden.CheckEvery(Modes.Value, Golden.NameOf, (mode, index, differences) =>
        {
            var (values, stats) = Load(index);
            check(mode, values, stats, differences);
        });

    [Fact]
    public void EveryDepthTileMatches() => EveryMode((mode, _, stats, d) =>
    {
        var tile = Tile(mode, "depth");
        d.Equal("value", tile.GetProperty("value").GetString(), Weather.Blocks(stats.Depth));
        d.Equal("detail", tile.GetProperty("detail").GetString(), Weather.LongestDry(stats));
        d.Equal("comparison", tile.GetProperty("comparison").GetString(), Weather.DepthCompared(stats, Base, Normal));
    });

    [Fact]
    public void EveryCycleTileMatches() => EveryMode((mode, _, stats, d) =>
    {
        CheckFirstCycleTile(Tile(mode, "firstCycle"), stats, d);
        CheckLaterCyclesTile(Tile(mode, "laterCycles"), stats, d);
    });

    private static void CheckFirstCycleTile(JsonElement tile, WeatherStats stats, Differences d)
    {
        var c1 = stats.FirstCycle;
        var b1 = Base.FirstCycle;
        var days = c1.TemperateAvg + c1.HazardAvg;
        d.Equal("first.value", English(tile.GetProperty("value").GetString()!), WeatherTexts.Number(days) + " " + Weather.DaysUnit(days));
        d.Equal("first.comparison", tile.GetProperty("comparison").GetString(),
            Weather.CycleCompared(c1.TemperateAvg, c1.HazardAvg, b1.TemperateAvg, b1.HazardAvg, Normal));
        d.Equal("first.detail", tile.GetProperty("detail").GetString(), Weather.CycleSplit(c1.TemperateAvg, c1.HazardAvg));
        CheckMixTitle("first.detailTitles", tile, c1.HazardAvg, c1.BadtideChance, d);
    }

    private static void CheckLaterCyclesTile(JsonElement tile, WeatherStats stats, Differences d)
    {
        d.Equal("later.label", tile.GetProperty("label").GetString(), Weather.SettledTitle(stats));
        d.Equal("later.title", tile.GetProperty("title").GetString(), Weather.SettledTip(stats));
        var days = stats.SettledTemperateAvg + stats.SettledHazardAvg;
        d.Equal("later.value", English(tile.GetProperty("value").GetString()!), WeatherTexts.Number(days) + " " + Weather.DaysUnit(days));
        d.Equal("later.comparison", tile.GetProperty("comparison").GetString(),
            Weather.CycleCompared(stats.SettledTemperateAvg, stats.SettledHazardAvg,
                Base.SettledTemperateAvg, Base.SettledHazardAvg, Normal));
        d.Equal("later.detail", tile.GetProperty("detail").GetString(),
            Weather.CycleSplit(stats.SettledTemperateAvg, stats.SettledHazardAvg));
        CheckMixTitle("later.detailTitles", tile, stats.SettledHazardAvg, stats.LongRunShare, d);
    }

    private static void CheckMixTitle(string field, JsonElement tile, double hazardAvg, double share, Differences d)
    {
        var titles = tile.GetProperty("detailTitles").EnumerateArray().Select(Str).ToArray();
        var expected = hazardAvg > 0 ? new[] { null, Weather.DryTip(share) } : new string?[] { null };
        d.SameItems(field, expected, titles);
    }

    [Fact]
    public void EveryBadtideTileMatches() => EveryMode((mode, _, stats, d) =>
    {
        var tile = Tile(mode, "badtides");
        var (number, unit) = Weather.SafeDaysValue(stats);
        d.Equal("value", tile.GetProperty("value").GetString(), unit.Length == 0 ? number : number + " " + unit);
        d.Equal("detail", English(Str(tile.GetProperty("detail")) ?? ""), Weather.SafeDaysDetail(stats));
        d.Equal("comparison", tile.GetProperty("comparison").GetString(), Weather.SafeDaysCompared(stats, Base, Normal));
    });

    // Where the mockup's English is wrong: it writes "1 days", and "0–1 day" for a range.
    private static string English(string golden) =>
        Regex.Replace(golden, @"(?<![\d.–])1 days", "1 day").Replace("0–1 day.", "0–1 days.");

    private static string[] Strings(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToArray();

    [Fact]
    public void EveryTimelineTipMatches() => EveryMode((mode, _, stats, d) =>
    {
        var expected = Strings(mode.GetProperty("segmentTips")).Select(English).ToArray();
        var actual = new List<string>();
        foreach (var c in stats.Timeline)
        {
            actual.Add(Weather.TemperateTip(c));
            if (c.Cycle.HazardAvg > 0 && c.HazardStart < WeatherStats.Days)
            {
                actual.Add(Weather.HazardTip(c));
            }
        }
        d.SameItems("segmentTips", expected, actual);
    });

    [Fact]
    public void EveryLengthChartTextMatches() => EveryMode((mode, values, stats, d) =>
    {
        var charts = Strings(mode.GetProperty("chartText"));
        CheckChart(Hazard.Drought, charts[0], mode.GetProperty("droughtBarTips"), values, stats, d);
        CheckChart(Hazard.Badtide, charts[1], mode.GetProperty("badtideBarTips"), values, stats, d);
    });

    private static void CheckChart(Hazard hazard, string text, JsonElement barTips, GameModeValues values,
        WeatherStats stats, Differences d)
    {
        var heading = Weather.ChartHeading(hazard);
        var bars = Strings(barTips).Select(English).ToArray();
        var off = Weather.ChartOff(hazard, values);
        if (off != null)
        {
            d.Equal($"{hazard} chartText", text, heading + off);
            d.Equal($"{hazard} bar count", bars.Length, 0);
            return;
        }
        d.Equal($"{hazard} chartText starts with the heading", true, text.StartsWith(heading + " ", StringComparison.Ordinal));
        d.Equal($"{hazard} has bars", true, bars.Length > 0);
        d.SameItems($"{hazard}BarTips", bars, Enumerable.Range(1, bars.Length).Select(k => Weather.LengthTip(hazard, k, stats)).ToArray());
    }

    [Fact]
    public void EveryHelpTableMatches() => EveryMode((mode, _, stats, d) =>
    {
        var expected = mode.GetProperty("helpRows").EnumerateArray().Select(Strings).ToArray();
        var actual = Weather.HelpRows(stats).Select(r => r.DryDays == "" && r.Hazards.Count == 0
            ? new[] { r.Cycle, r.From, r.Days, r.DryFrom }
            : new[] { r.Cycle, r.From, r.Days, r.DryFrom, r.DryDays, string.Join(" ", r.Hazards.Select(h => h.Text)) }).ToArray();
        d.Equal("helpRows.Count", expected.Length, actual.Length);
        for (var i = 0; i < Math.Min(expected.Length, actual.Length); i++)
        {
            d.SameItems($"helpRows[{i}]", expected[i], actual[i]);
        }
    });

    [Fact]
    public void EveryTipDialogMatches() => EveryMode((mode, values, stats, d) =>
    {
        // The first paragraph is fixed text owned by the view; the rest is generated.
        var expected = Strings(mode.GetProperty("tip")).Skip(1).ToArray();
        d.SameItems("tip", expected, Weather.StreakTips(values, stats).Append(Weather.EarlyLengthsTip(values, stats)).ToArray());
    });

    [Fact]
    public void HelpRowListsTheDroughtBeforeTheBadtide()
    {
        var row = Weather.HelpRows(Load(0).Stats).First(r => r.Hazards.Count == 2);
        Assert.Equal(new[] { Hazard.Drought, Hazard.Badtide }, row.Hazards.Select(h => h.Hazard));
        Assert.EndsWith("drought)", row.Hazards[0].Text);
        Assert.EndsWith("badtide)", row.Hazards[1].Text);
    }

    [Fact]
    public void CycleSplitAndSafeDaysValue()
    {
        Assert.Equal("15 wet | 2.6 dry", Weather.CycleSplit(15, 2.6));
        Assert.Equal("15 wet", Weather.CycleSplit(15, 0));
        Assert.Equal(("77", "days"), Weather.SafeDaysValue(Base));
        Assert.Equal(("Never", ""), Weather.SafeDaysValue(WeatherStats.For(NoBadtides)));
    }

    private static readonly GameModeValues NoBadtides = Presets.Normal with
    {
        CyclesBeforeRandomizingBadtide = 0,
        BadtideDuration = new Range<int>(0, 0),
        BadtideDurationHandicapMultiplier = 0,
        BadtideDurationHandicapCycles = 0,
        ChanceForBadtide = 0,
    };

    [Fact]
    public void GateAtIntMaxNamesCycle2147483648Everywhere()
    {
        // No early-length ramps, so the settled cycle is the first one that can have a badtide.
        var values = Presets.Normal with
        {
            CyclesBeforeRandomizingBadtide = int.MaxValue,
            DroughtDurationHandicapCycles = 0,
            BadtideDurationHandicapCycles = 0,
        };
        var stats = WeatherStats.For(values);
        Assert.Contains("cycle 2147483648.", Weather.SafeDaysDetail(stats));
        Assert.Equal("Cycle 2147483648 onward", Weather.SettledTitle(stats));
        Assert.Contains("by cycle 2147483648:", Weather.SettledTip(stats));
        Assert.Contains("Cycle 2147483648, the first", Weather.StreakTips(values, stats)[0]);
    }

    [Fact]
    public void ChartOffWhenEveryDrySeasonIsABadtide()
    {
        var values = Presets.Normal with { ChanceForBadtide = 1, CyclesBeforeRandomizingBadtide = 0 };
        Assert.Equal("Every dry season is a badtide, so there are no droughts.", Weather.ChartOff(Hazard.Drought, values));
        Assert.Null(Weather.ChartOff(Hazard.Badtide, values));
    }

    [Fact]
    public void StreakTipsWithCertainBadtides()
    {
        var values = Presets.Normal with { ChanceForBadtide = 1, CyclesBeforeRandomizingBadtide = 0 };
        Assert.Equal(new[] { "The chance is 100%: every dry season is a badtide." },
            Weather.StreakTips(values, WeatherStats.For(values)));
        var gated = values with { CyclesBeforeRandomizingBadtide = 3 };
        Assert.Equal(new[] { "The chance is 100%: every dry season from cycle 4 is a badtide." },
            Weather.StreakTips(gated, WeatherStats.For(gated)));
    }

    [Fact]
    public void StreakTipsWithoutGateStartWithTheRuns()
    {
        var values = Presets.Normal with { CyclesBeforeRandomizingBadtide = 0 };
        var tips = Weather.StreakTips(values, WeatherStats.For(values));
        Assert.Equal("After 5 droughts in a row, the chance of another is halved. After 7 in a row, the next is always a badtide.", tips[0]);
        Assert.Equal("After 3 badtides in a row, the chance of another is halved. After 4 in a row, the next is always a drought.", tips[1]);
        Assert.Equal("In the long run about 40% of dry seasons are badtides.", tips[2]);
        Assert.Equal("Setting “Cycles before badtides can start” to 7 or more makes that first possible cycle a sure badtide.", tips[3]);
        Assert.Equal(4, tips.Count);
    }

    [Fact]
    public void StreakTipsLeaveOutARunThatNeverEndsInPractice()
    {
        var values = Presets.Normal with { ChanceForBadtide = 0.999999f };
        var stats = WeatherStats.For(values);
        Assert.True(stats.BadtideStreak.Endless);
        Assert.DoesNotContain(Weather.StreakTips(values, stats), t => t.Contains("badtides in a row"));
    }

    [Fact]
    public void SafeDaysComparedWithABaselineWithoutBadtides()
    {
        var never = WeatherStats.For(NoBadtides);
        Assert.Equal("Normal: never", Weather.SafeDaysCompared(Base, never, "Normal"));
        Assert.Equal("Same as Normal", Weather.SafeDaysCompared(never, never, "Normal"));
        Assert.Equal("Normal: 77 days", Weather.SafeDaysCompared(never, Base, "Normal"));
    }

    [Fact]
    public void HelpRowForACycleWithoutDrySeasonHasTheSentenceOnly()
    {
        var (_, stats) = Load(14);
        var row = Weather.HelpRows(stats)[0];
        Assert.Equal("No dry season this cycle", row.DryFrom);
        Assert.Equal("", row.DryDays);
        Assert.Empty(row.Hazards);
    }

    [Theory]
    [InlineData(1, "1st"), InlineData(2, "2nd"), InlineData(3, "3rd"), InlineData(4, "4th"), InlineData(11, "11th"),
     InlineData(12, "12th"), InlineData(13, "13th"), InlineData(21, "21st"), InlineData(22, "22nd"),
     InlineData(111, "111th"), InlineData(112, "112th"), InlineData(113, "113th"), InlineData(121, "121st")]
    public void Ordinal(int n, string expected) => Assert.Equal(expected, Weather.Ordinal(Hazard.Drought, n));

    [Theory]
    [InlineData(0.05, "0.1"), InlineData(0.04, "0"), InlineData(0.15, "0.2"), InlineData(2.5, "2.5"), InlineData(17.25, "17.3"),
     InlineData(15, "15"), InlineData(-0.04, "0"), InlineData(2000000000, "2000000000"),
     InlineData(4294967296.0, "4294967296"), InlineData(1e15, "1000000000000000"),
     InlineData(1e20, "100000000000000000000"), InlineData(123456789012345680000.0, "123456789012345680000")]
    public void Number(double n, string expected) => Assert.Equal(expected, WeatherTexts.Number(n));

    [Theory]
    [InlineData(0.4000000059604645, "40%"), InlineData(0.005, "1%"), InlineData(0.004, "0%"), InlineData(1, "100%"), InlineData(0.695, "70%")]
    public void Percent(double share, string expected) => Assert.Equal(expected, Weather.Percent(share));

    [Fact]
    public void RangeCollapsesEqualEnds()
    {
        Assert.Equal("5", WeatherTexts.Range(new Length(5, 5, 5)));
        Assert.Equal("5–9", WeatherTexts.Range(new Length(5, 9, 7)));
        Assert.Equal("2000000000–4294967296", WeatherTexts.Range(new Length(2e9, 4294967296.0, 3e9)));
    }

    private static WeatherStats DroughtsOf(int min, int max) => WeatherStats.For(Presets.Normal with
    {
        DroughtDuration = new Range<int>(min, max),
        DroughtDurationHandicapCycles = 0,
        BadtideDuration = new Range<int>(0, 0),
        ChanceForBadtide = 0f,
    });

    [Fact]
    public void ACountOfOneDayIsSingular()
    {
        var stats = DroughtsOf(1, 1);
        Assert.Equal("Longest drought: 1 day.", Weather.LongestDry(stats));
        Assert.Contains(": 1 day,", Weather.LengthTip(Hazard.Drought, 1, stats));
        Assert.Contains("drought 1 day (", Weather.HazardTip(stats.Timeline[0]));
        Assert.Equal("day", Weather.DaysUnit(1));
        Assert.Equal("days", Weather.DaysUnit(0));
    }

    [Fact]
    public void ARangeFromZeroToOneIsPlural()
    {
        var stats = DroughtsOf(0, 1);
        Assert.Contains("0–1 days", Weather.LengthTip(Hazard.Drought, 1, stats));
        Assert.Contains("drought 0–1 days (", Weather.HazardTip(stats.Timeline[0]));
    }

    [Fact]
    public void BlocksNamesTheUnit()
    {
        Assert.Equal("0 blocks", Weather.Blocks(0));
        Assert.Equal("1 block", Weather.Blocks(1));
        Assert.Equal("2 blocks", Weather.Blocks(2));
        Assert.Equal("block", Weather.BlocksUnit(1));
        Assert.Equal("blocks", Weather.BlocksUnit(2));
    }

    [Fact]
    public void HazardMixNamesTheSingleHazardAtTheEnds()
    {
        Assert.Equal("drought", Weather.HazardMix(0));
        Assert.Equal("badtide", Weather.HazardMix(1));
        Assert.Equal("60% drought, 40% badtide", Weather.HazardMix(0.4));
    }

    [Fact]
    public void BaselineNameReplacesNormalInComparisonsOnly()
    {
        var easy = WeatherStats.For(Presets.Easy);
        Assert.Equal("Same as Mine", Weather.DepthCompared(Base, Base, "Mine"));
        Assert.StartsWith("Mine: ", Weather.SafeDaysCompared(easy, Base, "Mine"));
        Assert.Equal("Mine: 15 wet, 2.6 dry", Weather.CycleCompared(17.5, 1, 15, 2.6, "Mine"));
        Assert.Equal("Same as Mine", Weather.CycleCompared(15.04, 2.6, 15, 2.64, "Mine"));
    }

    [Fact]
    public void HugeDayCountsPrintAsPlainDigits()
    {
        var huge = Presets.Normal with
        {
            DroughtDuration = new Range<int>(2_000_000_000, int.MaxValue),
            BadtideDuration = new Range<int>(2_000_000_000, int.MaxValue),
        };
        var stats = WeatherStats.For(huge);
        var text = Weather.LongestDry(stats);
        Assert.Equal("Longest drought: 2147483648 days (badtide 2147483648).", text);
        Assert.NotEmpty(Weather.HelpRows(stats));
        foreach (var row in Weather.HelpRows(stats))
        {
            Assert.DoesNotContain("E", row.DryDays + row.Days + row.From + row.DryFrom);
            Assert.DoesNotContain(",", row.Days + row.From + row.DryFrom);
        }
    }

    [Fact]
    public void FormattingIgnoresTheCurrentCulture()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("0.1", WeatherTexts.Number(0.05));
            Assert.Equal("2.5", WeatherTexts.Number(2.5));
            Assert.Equal("1000000", WeatherTexts.Number(1_000_000));
            Assert.Equal("17.5 wet", WeatherTexts.Number(17.5) + " wet");
            var (_, stats) = Load(0);
            Assert.Equal("Normal: 15 wet, 2.6 dry", Weather.CycleCompared(17.5, 1, 15, 2.6, Normal));
            Assert.Equal("Cycle 2 temperate: 17.5 days from about day 20", Weather.TemperateTip(stats.Timeline[1]));
            Assert.Equal("40%", Weather.Percent(0.4));
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    private static (GameModeValues Values, WeatherStats Stats) Load(int index)
    {
        var values = Golden.ReadValues(Modes.Value[index].GetProperty("values"));
        return (values, WeatherStats.For(values));
    }

    [Fact]
    public void LongestDryUsesTheFormOfTheLanguage()
    {
        var russian = new WeatherTexts(new Texts(_ => "a {0}|b {0}|c {0}|d {0}", "ruRU", _ => { }));
        var stats = WeatherStats.For(Presets.Normal with
        {
            DroughtDuration = new Range<int>(9, 9),
            BadtideDuration = new Range<int>(0, 0),
            ChanceForBadtide = 0f,
        });
        Assert.Equal("c 9", russian.LongestDry(stats));
    }
}
