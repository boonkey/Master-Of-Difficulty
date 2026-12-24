using System;
using System.Linq;
using System.Text.Json;
using MasterOfDifficulty.Core;

namespace MasterOfDifficulty.Core.Tests;

// Compares every number of one mode in weather.json with the C# stats.
internal sealed class MockupNumbers
{
    private const double Tolerance = 1e-6;

    private readonly Differences _errors;

    public MockupNumbers(Differences errors) => _errors = errors;

    public void Compare(JsonElement golden, WeatherStats stats)
    {
        Summary(golden, stats);
        Timeline(golden, stats);
        Occurrences(golden, stats, Hazard.Drought, "drought");
        Occurrences(golden, stats, Hazard.Badtide, "badtide");
    }

    private void Summary(JsonElement golden, WeatherStats stats)
    {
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
        Badtides(golden, stats);
        Whole("horizon", golden.GetProperty("horizon"), stats.Model.Horizon);
        _errors.Equal("cycles.Count", stats.Model.Horizon, stats.Model.Cycles.Count);
    }

    private void Badtides(JsonElement golden, WeatherStats stats)
    {
        Whole("firstBadtideCycle", golden.GetProperty("firstBadtideCycle"), stats.FirstBadtideCycle);
        Near("firstBadtideChance", golden.GetProperty("firstBadtideChance"), stats.FirstBadtideChance);
        LengthIs("firstBadtideLength", golden.GetProperty("firstBadtideLength"), stats.FirstBadtideLength);
        Near("safeMin", golden.GetProperty("safeMin"), stats.SafeMin);
        StreakIs("droughtStreak", golden.GetProperty("droughtStreak"), stats.DroughtStreak);
        StreakIs("badtideStreak", golden.GetProperty("badtideStreak"), stats.BadtideStreak);
    }

    private void Timeline(JsonElement golden, WeatherStats stats)
    {
        var timeline = golden.GetProperty("timeline").EnumerateArray().ToArray();
        _errors.Equal("timeline.Count", timeline.Length, stats.Timeline.Count);
        for (int i = 0; i < Math.Min(timeline.Length, stats.Timeline.Count); i++)
        {
            TimelineCycleIs($"timeline[{i}]", timeline[i], stats.Timeline[i]);
        }
    }

    private void TimelineCycleIs(string path, JsonElement e, TimelineCycle a)
    {
        CycleIs(path + ".cycle", e.GetProperty("cycle"), a.Cycle);
        Near(path + ".start", e.GetProperty("start"), a.Start);
        Near(path + ".hazardStart", e.GetProperty("hazardStart"), a.HazardStart);
        Near(path + ".end", e.GetProperty("end"), a.End);
        Near(path + ".hazardStartLo", e.GetProperty("hazardStartLo"), a.HazardStartLo);
        Near(path + ".hazardStartHi", e.GetProperty("hazardStartHi"), a.HazardStartHi);
        Near(path + ".endLo", e.GetProperty("endLo"), a.EndLo);
        Near(path + ".endHi", e.GetProperty("endHi"), a.EndHi);
    }

    // The lengths and likely cycles of the 1st to 16th drought or badtide.
    private void Occurrences(JsonElement golden, WeatherStats stats, Hazard hazard, string key)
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

    private void Near(string path, JsonElement expected, double? actual)
    {
        if (expected.ValueKind == JsonValueKind.Null)
        {
            if (actual is { } got && double.IsFinite(got))
            {
                _errors.Add($"{path}: mockup has no finite value, C# has {got}");
            }
        }
        else if (actual is not { } value || !double.IsFinite(value) || Math.Abs(value - expected.GetDouble()) > Tolerance)
        {
            _errors.Add($"{path}: mockup {expected.GetDouble():R}, C# {actual?.ToString("R") ?? "null"}");
        }
    }

    private void Whole(string path, JsonElement expected, long? actual) =>
        _errors.Equal(path, expected.ValueKind == JsonValueKind.Null ? (long?)null : expected.GetInt64(), actual);

    private void Share(string path, JsonElement expected, HazardShare actual)
    {
        Near(path + ".mass", expected.GetProperty("mass"), actual.Mass);
        if (expected.GetProperty("mass").GetDouble() == 0)
        {
            // A hazard that cannot happen carries no other numbers.
            _errors.Equal(path + " is empty", true, actual.Mass == 0 && actual.Avg == 0 && actual.Min == 0 && actual.Max == 0);
            return;
        }
        Near(path + ".avg", expected.GetProperty("avg"), actual.Avg);
        Near(path + ".min", expected.GetProperty("min"), actual.Min);
        Near(path + ".max", expected.GetProperty("max"), actual.Max);
        Whole(path + ".occLo", expected.GetProperty("occLo"), actual.OccLo);
        Whole(path + ".occMed", expected.GetProperty("occMed"), actual.OccMed);
        Whole(path + ".occHi", expected.GetProperty("occHi"), actual.OccHi);
    }

    private void CycleIs(string path, JsonElement expected, Cycle actual)
    {
        Whole(path + ".number", expected.GetProperty("number"), actual.Number);
        Near(path + ".badtideChance", expected.GetProperty("badtideChance"), actual.BadtideChance);
        Share(path + ".drought", expected.GetProperty("drought"), actual.Drought);
        Share(path + ".badtide", expected.GetProperty("badtide"), actual.Badtide);
        Near(path + ".temperateAvg", expected.GetProperty("temperateAvg"), actual.TemperateAvg);
        Near(path + ".hazardAvg", expected.GetProperty("hazardAvg"), actual.HazardAvg);
    }

    private void LengthIs(string path, JsonElement expected, Length actual)
    {
        Near(path + ".min", expected.GetProperty("min"), actual.Min);
        Near(path + ".max", expected.GetProperty("max"), actual.Max);
        Near(path + ".avg", expected.GetProperty("avg"), actual.Avg);
    }

    private void StreakIs(string path, JsonElement expected, StreakLimit actual)
    {
        _errors.Equal(path + ".never", expected.GetProperty("never").GetBoolean(), actual.Never);
        _errors.Equal(path + ".endless", expected.GetProperty("endless").GetBoolean(), actual.Endless);
        Whole(path + ".half", expected.GetProperty("half"), actual.Half);
        Whole(path + ".stop", expected.GetProperty("stop"), actual.Stop);
    }
}
