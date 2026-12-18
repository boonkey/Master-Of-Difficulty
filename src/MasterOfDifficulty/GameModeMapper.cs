using System;
using System.Linq;
using System.Reflection;
using MasterOfDifficulty.Core;
using Timberborn.NewGameConfigurationSystem;

namespace MasterOfDifficulty;

// Converts between the game's GameModeSpec and our plain GameModeValues.
internal static class GameModeMapper
{
    // Every [Serialize] property of GameModeSpec in game 1.1.2.9. A game update that adds or renames one must be noticed,
    // because ToSpec would silently leave it at its default.
    private static readonly string[] KnownProperties =
    {
        "Order", "IsDefault", "DisplayNameLocKey", "DescriptionLocKey",
        "StartingAdults", "AdultAgeProgress", "StartingChildren", "ChildAgeProgress",
        "FoodConsumption", "WaterConsumption", "StartingFood", "StartingWater",
        "TemperateWeatherDuration", "DroughtDuration", "DroughtDurationHandicapMultiplier",
        "DroughtDurationHandicapCycles", "CyclesBeforeRandomizingBadtide", "ChanceForBadtide",
        "BadtideDuration", "BadtideDurationHandicapMultiplier", "BadtideDurationHandicapCycles",
        "InjuryChance", "DemolishableRecoveryRate",
    };

    public static void VerifyFields()
    {
        var actual = typeof(GameModeSpec)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(p => p.GetCustomAttributes(false).Any(a => a.GetType().Name == "SerializeAttribute"))
            .Select(p => p.Name)
            .ToList();
        var missing = KnownProperties.Except(actual).ToList();
        var added = actual.Except(KnownProperties).ToList();
        if (missing.Count > 0 || added.Count > 0)
        {
            throw new InvalidOperationException(
                "GameModeSpec is not what this version expects. Missing: [" + string.Join(", ", missing) +
                "]. New: [" + string.Join(", ", added) + "].");
        }
    }

    public static GameModeValues FromSpec(GameModeSpec s) => new()
    {
        StartingAdults = s.StartingAdults,
        AdultAgeProgress = new FloatRange(s.AdultAgeProgress.Min, s.AdultAgeProgress.Max),
        StartingChildren = s.StartingChildren,
        ChildAgeProgress = new FloatRange(s.ChildAgeProgress.Min, s.ChildAgeProgress.Max),
        FoodConsumption = s.FoodConsumption,
        WaterConsumption = s.WaterConsumption,
        StartingFood = s.StartingFood,
        StartingWater = s.StartingWater,
        TemperateWeatherDuration = new IntRange(s.TemperateWeatherDuration.Min, s.TemperateWeatherDuration.Max),
        DroughtDuration = new IntRange(s.DroughtDuration.Min, s.DroughtDuration.Max),
        DroughtDurationHandicapMultiplier = s.DroughtDurationHandicapMultiplier,
        DroughtDurationHandicapCycles = s.DroughtDurationHandicapCycles,
        CyclesBeforeRandomizingBadtide = s.CyclesBeforeRandomizingBadtide,
        ChanceForBadtide = s.ChanceForBadtide,
        BadtideDuration = new IntRange(s.BadtideDuration.Min, s.BadtideDuration.Max),
        BadtideDurationHandicapMultiplier = s.BadtideDurationHandicapMultiplier,
        BadtideDurationHandicapCycles = s.BadtideDurationHandicapCycles,
        InjuryChance = s.InjuryChance,
        DemolishableRecoveryRate = s.DemolishableRecoveryRate,
    };

    // The game's own custom mode leaves Order, IsDefault and the loc keys unset too.
    public static GameModeSpec ToSpec(GameModeValues v) => new()
    {
        StartingAdults = v.StartingAdults,
        AdultAgeProgress = new MinMaxSpec<float> { Min = v.AdultAgeProgress.Min, Max = v.AdultAgeProgress.Max },
        StartingChildren = v.StartingChildren,
        ChildAgeProgress = new MinMaxSpec<float> { Min = v.ChildAgeProgress.Min, Max = v.ChildAgeProgress.Max },
        FoodConsumption = v.FoodConsumption,
        WaterConsumption = v.WaterConsumption,
        StartingFood = v.StartingFood,
        StartingWater = v.StartingWater,
        TemperateWeatherDuration = new MinMaxSpec<int> { Min = v.TemperateWeatherDuration.Min, Max = v.TemperateWeatherDuration.Max },
        DroughtDuration = new MinMaxSpec<int> { Min = v.DroughtDuration.Min, Max = v.DroughtDuration.Max },
        DroughtDurationHandicapMultiplier = v.DroughtDurationHandicapMultiplier,
        DroughtDurationHandicapCycles = v.DroughtDurationHandicapCycles,
        CyclesBeforeRandomizingBadtide = v.CyclesBeforeRandomizingBadtide,
        ChanceForBadtide = v.ChanceForBadtide,
        BadtideDuration = new MinMaxSpec<int> { Min = v.BadtideDuration.Min, Max = v.BadtideDuration.Max },
        BadtideDurationHandicapMultiplier = v.BadtideDurationHandicapMultiplier,
        BadtideDurationHandicapCycles = v.BadtideDurationHandicapCycles,
        InjuryChance = v.InjuryChance,
        DemolishableRecoveryRate = v.DemolishableRecoveryRate,
    };
}
