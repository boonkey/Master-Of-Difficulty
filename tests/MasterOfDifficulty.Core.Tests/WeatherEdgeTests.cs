using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using MasterOfDifficulty.Core;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

public class WeatherEdgeTests
{
    private const int Big = int.MaxValue;

    private static readonly GameModeValues Normal = Presets.Normal;

    public static IEnumerable<object[]> Edges()
    {
        object[] Case(string name, GameModeValues v) => new object[] { name, v };

        foreach (var chance in new[] { 0f, 0.01f, 0.99f, 1f })
        {
            yield return Case($"chance {chance}", Normal with { ChanceForBadtide = chance });
            yield return Case($"chance {chance}, no gate", Normal with { ChanceForBadtide = chance, CyclesBeforeRandomizingBadtide = 0 });
            yield return Case($"chance {chance}, no handicap", Normal with
            {
                ChanceForBadtide = chance,
                DroughtDurationHandicapCycles = 0,
                BadtideDurationHandicapCycles = 0,
            });
        }
        yield return Case("zero-length droughts", Normal with { DroughtDuration = new IntRange(0, 0) });
        yield return Case("zero-length badtides", Normal with { BadtideDuration = new IntRange(0, 0) });
        yield return Case("zero-length hazards", Normal with { DroughtDuration = new IntRange(0, 0), BadtideDuration = new IntRange(0, 0) });
        yield return Case("min 0 droughts", Normal with { DroughtDuration = new IntRange(0, 9) });
        yield return Case("handicap cycles 0", Normal with { DroughtDurationHandicapCycles = 0, BadtideDurationHandicapCycles = 0 });
        yield return Case("handicap cycles int.MaxValue", Normal with { DroughtDurationHandicapCycles = Big, BadtideDurationHandicapCycles = Big });
        yield return Case("handicap multiplier 0", Normal with { DroughtDurationHandicapMultiplier = 0f, BadtideDurationHandicapMultiplier = 0f });
        yield return Case("gate 0", Normal with { CyclesBeforeRandomizingBadtide = 0 });
        yield return Case("gate int.MaxValue", Normal with { CyclesBeforeRandomizingBadtide = Big });
        yield return Case("gate int.MaxValue, chance 1", Normal with { CyclesBeforeRandomizingBadtide = Big, ChanceForBadtide = 1f });
        yield return Case("drought length int.MaxValue", Normal with { DroughtDuration = new IntRange(Big, Big) });
        yield return Case("badtide length int.MaxValue", Normal with { BadtideDuration = new IntRange(Big, Big) });
        yield return Case("lengths 0 to int.MaxValue", Normal with { DroughtDuration = new IntRange(0, Big), BadtideDuration = new IntRange(0, Big) });
        yield return Case("temperate int.MaxValue", Normal with { TemperateWeatherDuration = new IntRange(Big, Big) });
        yield return Case("everything int.MaxValue", Normal with
        {
            TemperateWeatherDuration = new IntRange(Big, Big),
            DroughtDuration = new IntRange(Big, Big),
            BadtideDuration = new IntRange(Big, Big),
            DroughtDurationHandicapCycles = Big,
            BadtideDurationHandicapCycles = Big,
            CyclesBeforeRandomizingBadtide = Big,
        });
        yield return Case("everything int.MaxValue, early lengths 0", Normal with
        {
            TemperateWeatherDuration = new IntRange(Big, Big),
            DroughtDuration = new IntRange(0, Big),
            BadtideDuration = new IntRange(0, Big),
            DroughtDurationHandicapMultiplier = 0f,
            BadtideDurationHandicapMultiplier = 0f,
            DroughtDurationHandicapCycles = Big,
            BadtideDurationHandicapCycles = Big,
            CyclesBeforeRandomizingBadtide = Big,
        });
        yield return Case("stock rules, both hazards off", DifficultyRules.Effective(new Difficulty(false, false, Normal)));
        yield return Case("stock rules, droughts off", DifficultyRules.Effective(new Difficulty(false, true, Normal)));
        yield return Case("stock rules, badtides off", DifficultyRules.Effective(new Difficulty(true, false, Normal)));
    }

    [Theory, MemberData(nameof(Edges))]
    public void EdgesFinishWithFiniteNumbers(string name, GameModeValues values)
    {
        var timer = Stopwatch.StartNew();
        var stats = WeatherStats.For(values);
        var numbers = Numbers(stats).ToList();
        timer.Stop();

        Assert.True(timer.ElapsedMilliseconds < 1000, $"{name}: took {timer.ElapsedMilliseconds} ms");
        Assert.NotEmpty(stats.Timeline);
        Assert.All(numbers, n => Assert.True(double.IsFinite(n.Value), $"{name}: {n.Path} is {n.Value}"));
    }

    [Fact]
    public void HugeGateKeepsTheSafeDaysExact()
    {
        // Every dry season before the gate is a full-length drought: (gate + 1) temperate seasons and `gate` droughts.
        var values = Normal with
        {
            CyclesBeforeRandomizingBadtide = Big,
            DroughtDurationHandicapCycles = 0,
            TemperateWeatherDuration = new IntRange(10, 10),
            DroughtDuration = new IntRange(5, 5),
        };
        var stats = WeatherStats.For(values);
        double cycles = Big + 1.0;
        Assert.Equal(cycles * 10 + (cycles - 1) * 5, stats.SafeMin);
        Assert.Equal(cycles * 10 + (cycles - 1) * 5, stats.SafeAvg);
        Assert.Equal(int.MaxValue, stats.FirstBadtideCycle);
    }

    [Fact]
    public void BadtidesOffHasNoFirstBadtide()
    {
        var stats = WeatherStats.For(DifficultyRules.Effective(new Difficulty(true, false, Normal)));
        Assert.Null(stats.FirstBadtideCycle);
        Assert.Null(stats.SafeMin);
        Assert.Null(stats.SafeAvg);
        Assert.Equal(0, stats.FirstBadtideChance);
        Assert.Equal(0, stats.LongestBadtide);
    }

    [Fact]
    public void NoHazardsMeansNoDryWeather()
    {
        var stats = WeatherStats.For(DifficultyRules.Effective(new Difficulty(false, false, Normal)));
        Assert.Equal(0, stats.LongestDry);
        Assert.Equal(0, stats.Depth);
        Assert.Equal(0, stats.WaterNeeded);
    }

    [Fact]
    public void CacheKeepsWorkingPastFortyEntries()
    {
        var results = Enumerable.Range(3, 60)
            .Select(days => WeatherStats.For(Normal with { TemperateWeatherDuration = new IntRange(days, days + 1) }))
            .ToList();
        Assert.Equal(60, results.Select(r => r.SettledTemperateAvg).Distinct().Count());
        Assert.Equal(results[59].SettledTemperateAvg, WeatherStats.For(Normal with { TemperateWeatherDuration = new IntRange(62, 63) }).SettledTemperateAvg);
    }

    private static IEnumerable<(string Path, double Value)> Numbers(WeatherStats s)
    {
        yield return (nameof(s.LongestDry), s.LongestDry);
        yield return (nameof(s.LongestDrought), s.LongestDrought);
        yield return (nameof(s.LongestBadtide), s.LongestBadtide);
        yield return (nameof(s.WaterNeeded), s.WaterNeeded);
        yield return (nameof(s.Depth), s.Depth);
        yield return (nameof(s.SettledTemperateAvg), s.SettledTemperateAvg);
        yield return (nameof(s.SettledHazardAvg), s.SettledHazardAvg);
        yield return (nameof(s.LongRunShare), s.LongRunShare);
        yield return (nameof(s.FirstBadtideChance), s.FirstBadtideChance);
        yield return (nameof(s.FirstBadtideLength) + ".Min", s.FirstBadtideLength.Min);
        yield return (nameof(s.FirstBadtideLength) + ".Max", s.FirstBadtideLength.Max);
        yield return (nameof(s.FirstBadtideLength) + ".Avg", s.FirstBadtideLength.Avg);
        if (s.SafeMin is { } safeMin) yield return (nameof(s.SafeMin), safeMin);
        if (s.SafeAvg is { } safeAvg) yield return (nameof(s.SafeAvg), safeAvg);
        foreach (var n in CycleNumbers(nameof(s.FirstCycle), s.FirstCycle)) yield return n;
        foreach (var t in s.Timeline)
        {
            var p = $"Timeline[{t.Cycle.Number}]";
            foreach (var n in CycleNumbers(p, t.Cycle)) yield return n;
            yield return (p + ".Start", t.Start);
            yield return (p + ".HazardStart", t.HazardStart);
            yield return (p + ".End", t.End);
            yield return (p + ".HazardStartLo", t.HazardStartLo);
            yield return (p + ".HazardStartHi", t.HazardStartHi);
            yield return (p + ".EndLo", t.EndLo);
            yield return (p + ".EndHi", t.EndHi);
        }
        for (int k = 1; k <= 16; k++)
        {
            foreach (var hazard in new[] { Hazard.Drought, Hazard.Badtide })
            {
                var length = s.Model.LengthOf(hazard, k);
                yield return ($"{hazard} length {k}.Min", length.Min);
                yield return ($"{hazard} length {k}.Max", length.Max);
                yield return ($"{hazard} length {k}.Avg", length.Avg);
                yield return ($"{hazard} when {k}.Mass", s.Model.When(hazard, k).Mass);
            }
        }
    }

    private static IEnumerable<(string Path, double Value)> CycleNumbers(string path, Cycle c)
    {
        yield return (path + ".BadtideChance", c.BadtideChance);
        yield return (path + ".TemperateAvg", c.TemperateAvg);
        yield return (path + ".HazardAvg", c.HazardAvg);
        foreach (var (name, share) in new[] { ("Drought", c.Drought), ("Badtide", c.Badtide) })
        {
            yield return ($"{path}.{name}.Mass", share.Mass);
            yield return ($"{path}.{name}.Avg", share.Avg);
            yield return ($"{path}.{name}.Min", share.Min);
            yield return ($"{path}.{name}.Max", share.Max);
        }
    }
}
