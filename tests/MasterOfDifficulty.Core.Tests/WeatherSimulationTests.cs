using System;
using System.Collections.Generic;
using MasterOfDifficulty.Core;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

// Plays the game's weather rules many times and compares the outcome with the exact model.
// The rules below are written from the game's classes (HazardousWeatherRandomizer, HazardousWeatherHistory,
// HazardousWeatherHelper, DroughtWeather and BadtideWeather), not from the mockup.
public class WeatherSimulationTests
{
    private const int Games = 200_000;
    private const int CyclesPlayed = 30;

    public static IEnumerable<object[]> StockPresets() => new[]
    {
        new object[] { "Easy", 101UL },
        new object[] { "Normal", 202UL },
        new object[] { "Hard", 303UL },
    };

    [Theory, MemberData(nameof(StockPresets))]
    public void AgreesWithIndependentSimulation(string preset, ulong seed)
    {
        var values = preset switch
        {
            "Easy" => Presets.Easy,
            "Normal" => Presets.Normal,
            _ => Presets.Hard,
        };
        var model = WeatherStats.For(values).Model;
        int compared = Math.Min(CyclesPlayed, model.Cycles.Count);
        Assert.True(compared >= 12, $"model only covers {model.Cycles.Count} cycles");

        var badtides = new long[CyclesPlayed];
        var dryDays = new double[CyclesPlayed];
        var game = new SimulatedGame(values, new SmallRandom(seed));
        for (int g = 0; g < Games; g++)
        {
            game.Reset();
            for (int cycle = 1; cycle <= CyclesPlayed; cycle++)
            {
                var (isBadtide, days) = game.PlayCycle(cycle);
                if (isBadtide) badtides[cycle - 1]++;
                dryDays[cycle - 1] += days;
            }
        }

        for (int i = 0; i < compared; i++)
        {
            double share = (double)badtides[i] / Games;
            double average = dryDays[i] / Games;
            Assert.True(Math.Abs(share - model.Cycles[i].BadtideChance) <= 0.01,
                $"{preset} cycle {i + 1}: simulated badtide share {share:F4}, model {model.Cycles[i].BadtideChance:F4}");
            Assert.True(Math.Abs(average - model.Cycles[i].HazardAvg) <= 0.05,
                $"{preset} cycle {i + 1}: simulated dry length {average:F3}, model {model.Cycles[i].HazardAvg:F3}");
        }
    }

    // xorshift64* with a splitmix-style seed scramble; plenty for this purpose.
    private sealed class SmallRandom
    {
        private ulong _state;

        public SmallRandom(ulong seed)
        {
            _state = seed * 0x9E3779B97F4A7C15UL + 0xD1B54A32D192ED03UL;
            if (_state == 0) _state = 1;
        }

        // Uniform in [0, 1).
        public float NextFloat()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            ulong x = _state * 0x2545F4914F6CDD1DUL;
            return (x >> 40) / 16777216f;
        }

        public float Range(float min, float max) => min + NextFloat() * (max - min);
    }

    private sealed class SimulatedGame
    {
        private const float DecreaseThreshold = 0.05f;
        private const float ResetThreshold = 0.025f;
        private const float DecreaseRatio = 0.5f;

        private readonly GameModeValues _v;
        private readonly SmallRandom _random;
        private int _droughts;
        private int _badtides;
        private bool _lastWasBadtide;
        private int _streak;

        public SimulatedGame(GameModeValues values, SmallRandom random)
        {
            _v = values;
            _random = random;
        }

        public void Reset()
        {
            _droughts = 0;
            _badtides = 0;
            _streak = 0;
            _lastWasBadtide = false;
        }

        // Picks the weather of one cycle the way the game does, and returns it with its length in days.
        public (bool IsBadtide, int Days) PlayCycle(int cycle)
        {
            bool badtide = cycle > _v.CyclesBeforeRandomizingBadtide && CheckProbability(BadtideChance());
            int days;
            if (badtide)
            {
                days = Duration(_v.BadtideDuration, _v.BadtideDurationHandicapMultiplier, _v.BadtideDurationHandicapCycles, _badtides + 1);
                _badtides++;
            }
            else
            {
                days = Duration(_v.DroughtDuration, _v.DroughtDurationHandicapMultiplier, _v.DroughtDurationHandicapCycles, _droughts + 1);
                _droughts++;
            }
            _streak = _streak > 0 && _lastWasBadtide == badtide ? _streak + 1 : 1;
            _lastWasBadtide = badtide;
            return (badtide, days);
        }

        private float BadtideChance()
        {
            float baseChance = _v.ChanceForBadtide;
            if (_streak <= 0)
            {
                return baseChance;
            }
            float n = _lastWasBadtide ? baseChance : 1f - baseChance;
            float reach = (float)Math.Pow(n, _streak + 1);
            if (reach < ResetThreshold) n = 0f;
            else if (reach < DecreaseThreshold) n *= DecreaseRatio;
            return _lastWasBadtide ? n : 1f - n;
        }

        private bool CheckProbability(float probability)
        {
            // Unity's Mathf.Approximately: within a millionth of 1.
            if (Math.Abs(1f - probability) < 1e-6f)
            {
                return true;
            }
            return _random.NextFloat() < probability;
        }

        // The ordinal counts hazards of this kind only (1 = the first drought of the game).
        private int Duration(Range<int> range, float handicapMultiplier, int handicapCycles, int ordinal)
        {
            float multiplier = 1f;
            if (handicapCycles > 0f)
            {
                float t = Math.Min(1f, Math.Max(0f, (ordinal - 1) / (float)handicapCycles));
                multiplier = handicapMultiplier + (1f - handicapMultiplier) * t;
            }
            float value = _random.Range(multiplier * range.Min, multiplier * range.Max);
            int days = (int)Math.Round(value, MidpointRounding.AwayFromZero);
            return range.Min > 0 ? Math.Max(days, 1) : days;
        }
    }
}
