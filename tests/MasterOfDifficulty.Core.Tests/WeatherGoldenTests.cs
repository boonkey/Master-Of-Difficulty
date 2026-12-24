using System;
using System.Linq;
using System.Text.Json;
using MasterOfDifficulty.Core;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

// Numbers exported from the mockup by tests/golden/export.js (weather.json): the 3 presets, then 200 random modes.
public class WeatherGoldenTests
{
    private const double Tolerance = 1e-6;

    private static readonly Lazy<JsonElement[]> Modes = new(() => Golden.Modes("weather.json"));

    [Fact]
    public void GoldenFileHasThePresetsAndTwoHundredRandomModes() => Assert.Equal(203, Modes.Value.Length);

    [Fact]
    public void EveryModeMatchesTheMockup() =>
        Golden.CheckEvery(Modes.Value, Golden.NameOf, (golden, _, errors) => Compare(golden, errors));

    private static void Compare(JsonElement golden, Differences errors)
    {
        var stats = WeatherStats.For(Golden.ReadValues(golden.GetProperty("values")));

        void Near(string path, JsonElement expected, double? actual)
        {
            if (expected.ValueKind == JsonValueKind.Null)
            {
                if (actual is { } got && double.IsFinite(got))
                {
                    errors.Add($"{path}: mockup has no finite value, C# has {got}");
                }
            }
            else if (actual is not { } value || !double.IsFinite(value) || Math.Abs(value - expected.GetDouble()) > Tolerance)
            {
                errors.Add($"{path}: mockup {expected.GetDouble():R}, C# {actual?.ToString("R") ?? "null"}");
            }
        }

        void Whole(string path, JsonElement expected, long? actual)
        {
            long? want = expected.ValueKind == JsonValueKind.Null ? null : expected.GetInt64();
            if (want != actual)
            {
                errors.Add($"{path}: mockup {want?.ToString() ?? "null"}, C# {actual?.ToString() ?? "null"}");
            }
        }

        void Share(string path, JsonElement expected, HazardShare actual)
        {
            Near(path + ".mass", expected.GetProperty("mass"), actual.Mass);
            if (expected.GetProperty("mass").GetDouble() == 0)
            {
                // A hazard that cannot happen carries no other numbers.
                if (actual.Mass != 0 || actual.Avg != 0 || actual.Min != 0 || actual.Max != 0)
                {
                    errors.Add($"{path}: expected an empty share");
                }
                return;
            }
            Near(path + ".avg", expected.GetProperty("avg"), actual.Avg);
            Near(path + ".min", expected.GetProperty("min"), actual.Min);
            Near(path + ".max", expected.GetProperty("max"), actual.Max);
            Whole(path + ".occLo", expected.GetProperty("occLo"), actual.OccLo);
            Whole(path + ".occMed", expected.GetProperty("occMed"), actual.OccMed);
            Whole(path + ".occHi", expected.GetProperty("occHi"), actual.OccHi);
        }

        void CycleIs(string path, JsonElement expected, Cycle actual)
        {
            Whole(path + ".number", expected.GetProperty("number"), actual.Number);
            Near(path + ".badtideChance", expected.GetProperty("badtideChance"), actual.BadtideChance);
            Share(path + ".drought", expected.GetProperty("drought"), actual.Drought);
            Share(path + ".badtide", expected.GetProperty("badtide"), actual.Badtide);
            Near(path + ".temperateAvg", expected.GetProperty("temperateAvg"), actual.TemperateAvg);
            Near(path + ".hazardAvg", expected.GetProperty("hazardAvg"), actual.HazardAvg);
        }

        void LengthIs(string path, JsonElement expected, Length actual)
        {
            Near(path + ".min", expected.GetProperty("min"), actual.Min);
            Near(path + ".max", expected.GetProperty("max"), actual.Max);
            Near(path + ".avg", expected.GetProperty("avg"), actual.Avg);
        }

        void StreakIs(string path, JsonElement expected, StreakLimit actual)
        {
            if (expected.GetProperty("never").GetBoolean() != actual.Never) errors.Add(path + ".never differs");
            if (expected.GetProperty("endless").GetBoolean() != actual.Endless) errors.Add(path + ".endless differs");
            Whole(path + ".half", expected.GetProperty("half"), actual.Half);
            Whole(path + ".stop", expected.GetProperty("stop"), actual.Stop);
        }

        Near("longestDry", golden.GetProperty("longestDry"), stats.LongestDry);
        Near("longestDrought", golden.GetProperty("longestDrought"), stats.LongestDrought);
        Near("longestBadtide", golden.GetProperty("longestBadtide"), stats.LongestBadtide);
        Near("waterNeeded", golden.GetProperty("waterNeeded"), stats.WaterNeeded);
        Near("depth", golden.GetProperty("depth"), stats.Depth);
        CycleIs("firstCycle", golden.GetProperty("firstCycle"), stats.FirstCycle);
        Near("settledTemperateAvg", golden.GetProperty("settledTemperateAvg"), stats.SettledTemperateAvg);
        Near("settledHazardAvg", golden.GetProperty("settledHazardAvg"), stats.SettledHazardAvg);
        Whole("settledCycle", golden.GetProperty("settledCycle"), stats.SettledCycle);
        Near("longRunShare", golden.GetProperty("longRunShare"), stats.LongRunShare);
        Whole("firstBadtideCycle", golden.GetProperty("firstBadtideCycle"), stats.FirstBadtideCycle);
        Near("firstBadtideChance", golden.GetProperty("firstBadtideChance"), stats.FirstBadtideChance);
        LengthIs("firstBadtideLength", golden.GetProperty("firstBadtideLength"), stats.FirstBadtideLength);
        Near("safeMin", golden.GetProperty("safeMin"), stats.SafeMin);
        StreakIs("droughtStreak", golden.GetProperty("droughtStreak"), stats.DroughtStreak);
        StreakIs("badtideStreak", golden.GetProperty("badtideStreak"), stats.BadtideStreak);
        Whole("horizon", golden.GetProperty("horizon"), stats.Model.Horizon);
        errors.Equal("cycles.Count", stats.Model.Horizon, stats.Model.Cycles.Count);

        var timeline = golden.GetProperty("timeline").EnumerateArray().ToArray();
        if (timeline.Length != stats.Timeline.Count)
        {
            errors.Add($"timeline: mockup has {timeline.Length} cycles, C# {stats.Timeline.Count}");
        }
        for (int i = 0; i < Math.Min(timeline.Length, stats.Timeline.Count); i++)
        {
            var e = timeline[i];
            var a = stats.Timeline[i];
            var path = $"timeline[{i}]";
            CycleIs(path + ".cycle", e.GetProperty("cycle"), a.Cycle);
            Near(path + ".start", e.GetProperty("start"), a.Start);
            Near(path + ".hazardStart", e.GetProperty("hazardStart"), a.HazardStart);
            Near(path + ".end", e.GetProperty("end"), a.End);
            Near(path + ".hazardStartLo", e.GetProperty("hazardStartLo"), a.HazardStartLo);
            Near(path + ".hazardStartHi", e.GetProperty("hazardStartHi"), a.HazardStartHi);
            Near(path + ".endLo", e.GetProperty("endLo"), a.EndLo);
            Near(path + ".endHi", e.GetProperty("endHi"), a.EndHi);
        }

        foreach (var (hazard, key) in new[] { (Hazard.Drought, "drought"), (Hazard.Badtide, "badtide") })
        {
            var lengths = golden.GetProperty("lengths").GetProperty(key).EnumerateArray().ToArray();
            var whens = golden.GetProperty("when").GetProperty(key).EnumerateArray().ToArray();
            for (int k = 1; k <= 16; k++)
            {
                LengthIs($"lengths.{key}[{k}]", lengths[k - 1], stats.Model.LengthOf(hazard, k));
                var when = stats.Model.When(hazard, k);
                var w = whens[k - 1];
                Near($"when.{key}[{k}].mass", w.GetProperty("mass"), when.Mass);
                Whole($"when.{key}[{k}].lo", w.GetProperty("lo"), when.Lo);
                Whole($"when.{key}[{k}].med", w.GetProperty("med"), when.Med);
                Whole($"when.{key}[{k}].hi", w.GetProperty("hi"), when.Hi);
            }
        }
    }

    [Fact]
    public void StatsAreCachedByValue()
    {
        Assert.Same(WeatherStats.For(Presets.Normal), WeatherStats.For(Presets.Normal with { }));
    }
}
