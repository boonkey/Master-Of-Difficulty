using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using MasterOfDifficulty.Core;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

// Sentences exported from the mockup by tests/golden/export.js (texts.json): the 3 presets, then 20 random modes.
public class WeatherTextsTests
{
    private const string Normal = "Normal";

    private static readonly Lazy<JsonElement[]> Modes = new(() =>
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "tests", "golden", "texts.json")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir!, "tests", "golden", "texts.json")));
        return doc.RootElement.EnumerateArray().Select(e => e.Clone()).ToArray();
    });

    private static readonly WeatherStats Base = WeatherStats.For(Presets.Normal);

    public static IEnumerable<object[]> Golden() =>
        Modes.Value.Select((_, i) => new object[] { i });

    private static string? Str(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetString();

    private static JsonElement Tile(JsonElement mode, string id) =>
        mode.GetProperty("tiles").EnumerateArray().Single(t => t.GetProperty("id").GetString() == id);

    [Fact]
    public void GoldenFileHasThePresetsAndTwentyRandomModes() => Assert.Equal(23, Modes.Value.Length);

    [Theory, MemberData(nameof(Golden))]
    public void DepthTile(int index)
    {
        var (_, stats) = Load(index);
        var tile = Tile(Modes.Value[index], "depth");
        Assert.Equal(tile.GetProperty("value").GetString(), WeatherTexts.Blocks(stats.Depth));
        Assert.Equal(tile.GetProperty("detail").GetString(), WeatherTexts.LongestDry(stats));
        Assert.Equal(tile.GetProperty("comparison").GetString(), WeatherTexts.DepthCompared(stats, Base, Normal));
    }

    [Theory, MemberData(nameof(Golden))]
    public void CycleTiles(int index)
    {
        var (_, stats) = Load(index);
        var mode = Modes.Value[index];
        var first = Tile(mode, "firstCycle");
        var c1 = stats.FirstCycle;
        var b1 = Base.FirstCycle;
        Assert.Equal(first.GetProperty("value").GetString(), WeatherTexts.Number(c1.TemperateAvg + c1.HazardAvg) + " days");
        Assert.Equal(first.GetProperty("comparison").GetString(),
            WeatherTexts.CycleCompared(c1.TemperateAvg, c1.HazardAvg, b1.TemperateAvg, b1.HazardAvg, Normal));
        AssertMixTitle(first, c1.HazardAvg, c1.BadtideChance);

        var later = Tile(mode, "laterCycles");
        Assert.Equal(later.GetProperty("label").GetString(), WeatherTexts.SettledTitle(stats));
        Assert.Equal(later.GetProperty("title").GetString(), WeatherTexts.SettledTip(stats));
        Assert.Equal(later.GetProperty("value").GetString(),
            WeatherTexts.Number(stats.SettledTemperateAvg + stats.SettledHazardAvg) + " days");
        Assert.Equal(later.GetProperty("comparison").GetString(),
            WeatherTexts.CycleCompared(stats.SettledTemperateAvg, stats.SettledHazardAvg,
                Base.SettledTemperateAvg, Base.SettledHazardAvg, Normal));
        AssertMixTitle(later, stats.SettledHazardAvg, stats.LongRunShare);
    }

    private static void AssertMixTitle(JsonElement tile, double hazardAvg, double share)
    {
        var titles = tile.GetProperty("detailTitles").EnumerateArray().Select(Str).ToArray();
        if (hazardAvg > 0)
        {
            Assert.Equal(new[] { null, "Dry season: " + WeatherTexts.HazardMix(share) }, titles);
        }
        else
        {
            Assert.Equal(new string?[] { null }, titles);
        }
    }

    [Theory, MemberData(nameof(Golden))]
    public void BadtideTile(int index)
    {
        var (_, stats) = Load(index);
        var tile = Tile(Modes.Value[index], "badtides");
        Assert.Equal(tile.GetProperty("value").GetString(),
            stats.SafeMin is { } days ? days.ToString("0", CultureInfo.InvariantCulture) + " days" : "Never");
        Assert.Equal(Str(tile.GetProperty("detail")) ?? "", WeatherTexts.SafeDaysDetail(stats));
        Assert.Equal(tile.GetProperty("comparison").GetString(), WeatherTexts.SafeDaysCompared(stats, Base, Normal));
    }

    [Theory, MemberData(nameof(Golden))]
    public void TimelineTips(int index)
    {
        var (_, stats) = Load(index);
        var expected = Modes.Value[index].GetProperty("segmentTips").EnumerateArray().Select(e => e.GetString()!).ToList();
        var actual = new List<string>();
        foreach (var c in stats.Timeline)
        {
            actual.Add(WeatherTexts.TemperateTip(c));
            if (c.Cycle.HazardAvg > 0 && c.HazardStart < WeatherStats.Days)
            {
                actual.Add(WeatherTexts.HazardTip(c));
            }
        }
        Assert.Equal(expected, actual);
    }

    [Theory, MemberData(nameof(Golden))]
    public void LengthChartTexts(int index)
    {
        var (values, stats) = Load(index);
        var mode = Modes.Value[index];
        var charts = mode.GetProperty("chartText").EnumerateArray().Select(e => e.GetString()!).ToArray();
        foreach (var (hazard, key) in new[] { (Hazard.Drought, "droughtBarTips"), (Hazard.Badtide, "badtideBarTips") })
        {
            var text = charts[(int)hazard - 1];
            var heading = WeatherTexts.ChartHeading(hazard);
            var bars = mode.GetProperty(key).EnumerateArray().Select(e => e.GetString()!).ToList();
            var off = WeatherTexts.ChartOff(hazard, values);
            if (off != null)
            {
                Assert.Equal(heading + off, text);
                Assert.Empty(bars);
            }
            else
            {
                Assert.StartsWith(heading + " ", text);
                Assert.NotEmpty(bars);
                Assert.Equal(bars, Enumerable.Range(1, bars.Count).Select(k => WeatherTexts.LengthTip(hazard, k, stats)).ToList());
            }
        }
    }

    [Theory, MemberData(nameof(Golden))]
    public void HelpTable(int index)
    {
        var (_, stats) = Load(index);
        var expected = Modes.Value[index].GetProperty("helpRows").EnumerateArray()
            .Select(r => r.EnumerateArray().Select(e => e.GetString()!).ToArray()).ToList();
        var actual = WeatherTexts.HelpRows(stats).Select(r => r.DryDays == "" && r.Hazards == ""
            ? new[] { r.Cycle, r.From, r.Days, r.DryFrom }
            : new[] { r.Cycle, r.From, r.Days, r.DryFrom, r.DryDays, r.Hazards }).ToList();
        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i], actual[i]);
        }
    }

    [Theory, MemberData(nameof(Golden))]
    public void TipDialog(int index)
    {
        var (values, stats) = Load(index);
        var tip = Modes.Value[index].GetProperty("tip").EnumerateArray().Select(e => e.GetString()!).ToList();
        // The first paragraph is fixed text owned by the view; the rest is generated.
        var actual = WeatherTexts.StreakTips(values, stats).Append(WeatherTexts.EarlyLengthsTip(values, stats)).ToList();
        Assert.Equal(tip.Skip(1).ToList(), actual);
    }

    [Fact]
    public void HelpRowForACycleWithoutDrySeasonHasTheSentenceOnly()
    {
        var (_, stats) = Load(14);
        var row = WeatherTexts.HelpRows(stats)[0];
        Assert.Equal("No dry season this cycle", row.DryFrom);
        Assert.Equal("", row.DryDays);
        Assert.Equal("", row.Hazards);
    }

    [Theory]
    [InlineData(1, "1st"), InlineData(2, "2nd"), InlineData(3, "3rd"), InlineData(4, "4th"), InlineData(11, "11th"),
     InlineData(12, "12th"), InlineData(13, "13th"), InlineData(21, "21st"), InlineData(22, "22nd"),
     InlineData(111, "111th"), InlineData(112, "112th"), InlineData(113, "113th"), InlineData(121, "121st")]
    public void Ordinal(int n, string expected) => Assert.Equal(expected, WeatherTexts.Ordinal(n));

    [Theory]
    [InlineData(0.05, "0.1"), InlineData(0.04, "0"), InlineData(0.15, "0.2"), InlineData(2.5, "2.5"), InlineData(17.25, "17.3"),
     InlineData(15, "15"), InlineData(-0.04, "0"), InlineData(2000000000, "2000000000"),
     InlineData(4294967296.0, "4294967296"), InlineData(1e15, "1000000000000000"),
     InlineData(1e20, "100000000000000000000"), InlineData(123456789012345680000.0, "123456789012345680000")]
    public void Number(double n, string expected) => Assert.Equal(expected, WeatherTexts.Number(n));

    [Theory]
    [InlineData(0.4000000059604645, "40%"), InlineData(0.005, "1%"), InlineData(0.004, "0%"), InlineData(1, "100%"), InlineData(0.695, "70%")]
    public void Percent(double share, string expected) => Assert.Equal(expected, WeatherTexts.Percent(share));

    [Fact]
    public void RangeCollapsesEqualEnds()
    {
        Assert.Equal("5", WeatherTexts.Range(new Length(5, 5, 5)));
        Assert.Equal("5–9", WeatherTexts.Range(new Length(5, 9, 7)));
        Assert.Equal("2000000000–4294967296", WeatherTexts.Range(new Length(2e9, 4294967296.0, 3e9)));
    }

    [Fact]
    public void BlocksNamesTheUnit()
    {
        Assert.Equal("0 blocks", WeatherTexts.Blocks(0));
        Assert.Equal("1 block", WeatherTexts.Blocks(1));
        Assert.Equal("2 blocks", WeatherTexts.Blocks(2));
    }

    [Fact]
    public void HazardMixNamesTheSingleHazardAtTheEnds()
    {
        Assert.Equal("drought", WeatherTexts.HazardMix(0));
        Assert.Equal("badtide", WeatherTexts.HazardMix(1));
        Assert.Equal("60% drought, 40% badtide", WeatherTexts.HazardMix(0.4));
    }

    [Fact]
    public void BaselineNameReplacesNormalInComparisonsOnly()
    {
        var easy = WeatherStats.For(Presets.Easy);
        Assert.Equal("Same as Mine", WeatherTexts.DepthCompared(Base, Base, "Mine"));
        Assert.StartsWith("Mine: ", WeatherTexts.SafeDaysCompared(easy, Base, "Mine"));
        Assert.Equal("Mine: 15 wet, 2.6 dry", WeatherTexts.CycleCompared(17.5, 1, 15, 2.6, "Mine"));
        Assert.Equal("Same as Mine", WeatherTexts.CycleCompared(15.04, 2.6, 15, 2.64, "Mine"));
    }

    [Fact]
    public void HugeDayCountsPrintAsPlainDigits()
    {
        var huge = Presets.Normal with
        {
            DroughtDuration = new IntRange(2_000_000_000, int.MaxValue),
            BadtideDuration = new IntRange(2_000_000_000, int.MaxValue),
        };
        var stats = WeatherStats.For(huge);
        var text = WeatherTexts.LongestDry(stats);
        Assert.Equal("Longest drought: 2147483648 days (badtide 2147483648).", text);
        foreach (var row in WeatherTexts.HelpRows(stats))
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
            Assert.Equal("Normal: 15 wet, 2.6 dry", WeatherTexts.CycleCompared(17.5, 1, 15, 2.6, Normal));
            Assert.Equal("Cycle 2 temperate: 17.5 days from about day 20", WeatherTexts.TemperateTip(stats.Timeline[1]));
            Assert.Equal("40%", WeatherTexts.Percent(0.4));
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    private static (GameModeValues Values, WeatherStats Stats) Load(int index)
    {
        var values = ReadValues(Modes.Value[index].GetProperty("values"));
        return (values, WeatherStats.For(values));
    }

    private static GameModeValues ReadValues(JsonElement e)
    {
        int Int(string key) => e.GetProperty(key).GetInt32();
        float Float(string key) => (float)e.GetProperty(key).GetDouble();
        IntRange Ints(string key) => new(e.GetProperty(key).GetProperty("Min").GetInt32(), e.GetProperty(key).GetProperty("Max").GetInt32());
        FloatRange Floats(string key) => new((float)e.GetProperty(key).GetProperty("Min").GetDouble(), (float)e.GetProperty(key).GetProperty("Max").GetDouble());
        return new GameModeValues
        {
            StartingAdults = Int("StartingAdults"),
            AdultAgeProgress = Floats("AdultAgeProgress"),
            StartingChildren = Int("StartingChildren"),
            ChildAgeProgress = Floats("ChildAgeProgress"),
            FoodConsumption = Float("FoodConsumption"),
            WaterConsumption = Float("WaterConsumption"),
            StartingFood = Int("StartingFood"),
            StartingWater = Int("StartingWater"),
            TemperateWeatherDuration = Ints("TemperateWeatherDuration"),
            DroughtDuration = Ints("DroughtDuration"),
            DroughtDurationHandicapMultiplier = Float("DroughtDurationHandicapMultiplier"),
            DroughtDurationHandicapCycles = Int("DroughtDurationHandicapCycles"),
            CyclesBeforeRandomizingBadtide = Int("CyclesBeforeRandomizingBadtide"),
            ChanceForBadtide = Float("ChanceForBadtide"),
            BadtideDuration = Ints("BadtideDuration"),
            BadtideDurationHandicapMultiplier = Float("BadtideDurationHandicapMultiplier"),
            BadtideDurationHandicapCycles = Int("BadtideDurationHandicapCycles"),
            InjuryChance = Float("InjuryChance"),
            DemolishableRecoveryRate = Float("DemolishableRecoveryRate"),
        };
    }
}
