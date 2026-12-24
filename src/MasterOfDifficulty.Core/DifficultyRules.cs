using System;
using System.Collections.Generic;
using System.Linq;

namespace MasterOfDifficulty.Core;

public static class DifficultyRules
{
    // Same zeroing rules as the game's CustomNewGameModeController.
    public static GameModeValues Effective(Difficulty d)
    {
        var v = d.Values;
        if (!d.DroughtsOn)
        {
            v = v with
            {
                DroughtDuration = new Range<int>(0, 0),
                DroughtDurationHandicapMultiplier = 0f,
                DroughtDurationHandicapCycles = 0,
            };
        }
        if (!d.BadtidesOn)
        {
            v = v with
            {
                CyclesBeforeRandomizingBadtide = 0,
                BadtideDuration = new Range<int>(0, 0),
                BadtideDurationHandicapMultiplier = 0f,
                BadtideDurationHandicapCycles = 0,
                ChanceForBadtide = 0f,
            };
        }
        else if (!d.DroughtsOn)
        {
            v = v with { ChanceForBadtide = 1f };
        }
        return v;
    }

    public static IReadOnlyList<string> Errors(Difficulty d, Texts texts) =>
        Problems(d).Select(p => texts.T("Error.MinAboveMax", texts.T(p.LabelKey))).ToList();

    public static IReadOnlyCollection<string> InvalidInputs(Difficulty d) =>
        Problems(d).SelectMany(p => new[] { p.MinName, p.MaxName }).ToList();

    public static GameModeValues Clamp(GameModeValues v) => v with
    {
        StartingAdults = ClampInt(v.StartingAdults, "StartingAdults"),
        AdultAgeProgress = ClampFractionRange(v.AdultAgeProgress, "AdultAgeProgress"),
        StartingChildren = ClampInt(v.StartingChildren, "StartingChildren"),
        ChildAgeProgress = ClampFractionRange(v.ChildAgeProgress, "ChildAgeProgress"),
        FoodConsumption = ClampFraction(v.FoodConsumption, "FoodConsumption"),
        WaterConsumption = ClampFraction(v.WaterConsumption, "WaterConsumption"),
        StartingFood = ClampInt(v.StartingFood, "StartingFood"),
        StartingWater = ClampInt(v.StartingWater, "StartingWater"),
        TemperateWeatherDuration = ClampIntRange(v.TemperateWeatherDuration, "TemperateWeatherDuration"),
        DroughtDuration = ClampIntRange(v.DroughtDuration, "DroughtDuration"),
        DroughtDurationHandicapMultiplier = ClampFraction(v.DroughtDurationHandicapMultiplier, "DroughtDurationHandicapMultiplier"),
        DroughtDurationHandicapCycles = ClampInt(v.DroughtDurationHandicapCycles, "DroughtDurationHandicapCycles"),
        CyclesBeforeRandomizingBadtide = ClampInt(v.CyclesBeforeRandomizingBadtide, "CyclesBeforeRandomizingBadtide"),
        ChanceForBadtide = ClampFraction(v.ChanceForBadtide, "ChanceForBadtide"),
        BadtideDuration = ClampIntRange(v.BadtideDuration, "BadtideDuration"),
        BadtideDurationHandicapMultiplier = ClampFraction(v.BadtideDurationHandicapMultiplier, "BadtideDurationHandicapMultiplier"),
        BadtideDurationHandicapCycles = ClampInt(v.BadtideDurationHandicapCycles, "BadtideDurationHandicapCycles"),
        InjuryChance = ClampFraction(v.InjuryChance, "InjuryChance"),
        DemolishableRecoveryRate = ClampFraction(v.DemolishableRecoveryRate, "DemolishableRecoveryRate"),
    };

    // Mirrors the mockup's errors(): a range whose min is above its max, for each range that is in use.
    private static List<Problem> Problems(Difficulty d)
    {
        var v = d.Values;
        var problems = new List<Problem>();
        AddIfInverted(problems, "Setting.AdultAgeProgress", "AdultAgeProgress", v.AdultAgeProgress.Min > v.AdultAgeProgress.Max);
        AddIfInverted(problems, "Setting.ChildAgeProgress", "ChildAgeProgress", v.ChildAgeProgress.Min > v.ChildAgeProgress.Max);
        AddIfInverted(problems, "Error.TemperateSeason", "TemperateWeatherDuration", v.TemperateWeatherDuration.Min > v.TemperateWeatherDuration.Max);
        AddIfInverted(problems, "Error.DroughtLength", "DroughtDuration",
            d.DroughtsOn && v.DroughtDuration.Min > v.DroughtDuration.Max);
        AddIfInverted(problems, "Error.BadtideLength", "BadtideDuration",
            d.BadtidesOn && v.BadtideDuration.Min > v.BadtideDuration.Max);
        return problems;
    }

    private static void AddIfInverted(List<Problem> problems, string labelKey, string key, bool inverted)
    {
        if (inverted)
        {
            problems.Add(new Problem(labelKey, "Min" + key, "Max" + key));
        }
    }

    private static int ClampInt(int value, string name)
    {
        var input = InputCatalog.ByName(name);
        return Math.Clamp(value, input.Min, input.Max);
    }

    private static Range<int> ClampIntRange(Range<int> range, string key) =>
        new(ClampInt(range.Min, "Min" + key), ClampInt(range.Max, "Max" + key));

    // Stored fractions are compared with their percent limits. NaN counts as the minimum.
    private static float ClampFraction(float value, string name)
    {
        var input = InputCatalog.ByName(name);
        var min = InputCatalog.Fraction(input.Min);
        if (float.IsNaN(value))
        {
            return min;
        }
        return Math.Clamp(value, min, InputCatalog.Fraction(input.Max));
    }

    private static Range<float> ClampFractionRange(Range<float> range, string key) =>
        new(ClampFraction(range.Min, "Min" + key), ClampFraction(range.Max, "Max" + key));

    private sealed record Problem(string LabelKey, string MinName, string MaxName);
}
