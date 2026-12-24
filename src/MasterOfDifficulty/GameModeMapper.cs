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
        AdultAgeProgress = ToRange(s.AdultAgeProgress),
        StartingChildren = s.StartingChildren,
        ChildAgeProgress = ToRange(s.ChildAgeProgress),
        FoodConsumption = s.FoodConsumption,
        WaterConsumption = s.WaterConsumption,
        StartingFood = s.StartingFood,
        StartingWater = s.StartingWater,
        TemperateWeatherDuration = ToRange(s.TemperateWeatherDuration),
        DroughtDuration = ToRange(s.DroughtDuration),
        DroughtDurationHandicapMultiplier = s.DroughtDurationHandicapMultiplier,
        DroughtDurationHandicapCycles = s.DroughtDurationHandicapCycles,
        CyclesBeforeRandomizingBadtide = s.CyclesBeforeRandomizingBadtide,
        ChanceForBadtide = s.ChanceForBadtide,
        BadtideDuration = ToRange(s.BadtideDuration),
        BadtideDurationHandicapMultiplier = s.BadtideDurationHandicapMultiplier,
        BadtideDurationHandicapCycles = s.BadtideDurationHandicapCycles,
        InjuryChance = s.InjuryChance,
        DemolishableRecoveryRate = s.DemolishableRecoveryRate,
    };

    // The game's own custom mode leaves Order, IsDefault and the loc keys unset too.
    public static GameModeSpec ToSpec(GameModeValues v) => new()
    {
        StartingAdults = v.StartingAdults,
        AdultAgeProgress = ToMinMax(v.AdultAgeProgress),
        StartingChildren = v.StartingChildren,
        ChildAgeProgress = ToMinMax(v.ChildAgeProgress),
        FoodConsumption = v.FoodConsumption,
        WaterConsumption = v.WaterConsumption,
        StartingFood = v.StartingFood,
        StartingWater = v.StartingWater,
        TemperateWeatherDuration = ToMinMax(v.TemperateWeatherDuration),
        DroughtDuration = ToMinMax(v.DroughtDuration),
        DroughtDurationHandicapMultiplier = v.DroughtDurationHandicapMultiplier,
        DroughtDurationHandicapCycles = v.DroughtDurationHandicapCycles,
        CyclesBeforeRandomizingBadtide = v.CyclesBeforeRandomizingBadtide,
        ChanceForBadtide = v.ChanceForBadtide,
        BadtideDuration = ToMinMax(v.BadtideDuration),
        BadtideDurationHandicapMultiplier = v.BadtideDurationHandicapMultiplier,
        BadtideDurationHandicapCycles = v.BadtideDurationHandicapCycles,
        InjuryChance = v.InjuryChance,
        DemolishableRecoveryRate = v.DemolishableRecoveryRate,
    };

    private static Range<T> ToRange<T>(MinMaxSpec<T> spec) => new(spec.Min, spec.Max);

    private static MinMaxSpec<T> ToMinMax<T>(Range<T> range) => new() { Min = range.Min, Max = range.Max };
}
