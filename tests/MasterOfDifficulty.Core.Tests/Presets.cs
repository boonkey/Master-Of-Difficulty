using MasterOfDifficulty.Core;

namespace MasterOfDifficulty.Core.Tests;

// The stock presets, copied from the mockup's STOCK constant.
public static class Presets
{
    public static readonly GameModeValues Easy = new()
    {
        StartingAdults = 9,
        AdultAgeProgress = new Range<float>(0.1f, 0.7f),
        StartingChildren = 4,
        ChildAgeProgress = new Range<float>(0.1f, 0.8f),
        FoodConsumption = 0.4f,
        WaterConsumption = 0.4f,
        StartingFood = 300,
        StartingWater = 250,
        TemperateWeatherDuration = new Range<int>(16, 19),
        DroughtDuration = new Range<int>(2, 4),
        DroughtDurationHandicapMultiplier = 0.25f,
        DroughtDurationHandicapCycles = 8,
        CyclesBeforeRandomizingBadtide = 5,
        ChanceForBadtide = 0.4f,
        BadtideDuration = new Range<int>(1, 3),
        BadtideDurationHandicapMultiplier = 0.3f,
        BadtideDurationHandicapCycles = 6,
        InjuryChance = 0.3f,
        DemolishableRecoveryRate = 0.9f,
    };

    public static readonly GameModeValues Normal = new()
    {
        StartingAdults = 9,
        AdultAgeProgress = new Range<float>(0.1f, 0.7f),
        StartingChildren = 4,
        ChildAgeProgress = new Range<float>(0.1f, 0.8f),
        FoodConsumption = 1f,
        WaterConsumption = 1f,
        StartingFood = 130,
        StartingWater = 0,
        TemperateWeatherDuration = new Range<int>(13, 17),
        DroughtDuration = new Range<int>(5, 9),
        DroughtDurationHandicapMultiplier = 0.38f,
        DroughtDurationHandicapCycles = 5,
        CyclesBeforeRandomizingBadtide = 4,
        ChanceForBadtide = 0.4f,
        BadtideDuration = new Range<int>(4, 8),
        BadtideDurationHandicapMultiplier = 0.15f,
        BadtideDurationHandicapCycles = 5,
        InjuryChance = 1f,
        DemolishableRecoveryRate = 0.75f,
    };

    public static readonly GameModeValues Hard = new()
    {
        StartingAdults = 9,
        AdultAgeProgress = new Range<float>(0.1f, 0.7f),
        StartingChildren = 4,
        ChildAgeProgress = new Range<float>(0.1f, 0.8f),
        FoodConsumption = 1f,
        WaterConsumption = 1f,
        StartingFood = 90,
        StartingWater = 0,
        TemperateWeatherDuration = new Range<int>(5, 8),
        DroughtDuration = new Range<int>(15, 30),
        DroughtDurationHandicapMultiplier = 0.2f,
        DroughtDurationHandicapCycles = 12,
        CyclesBeforeRandomizingBadtide = 3,
        ChanceForBadtide = 0.4f,
        BadtideDuration = new Range<int>(15, 30),
        BadtideDurationHandicapMultiplier = 0.4f,
        BadtideDurationHandicapCycles = 9,
        InjuryChance = 1f,
        DemolishableRecoveryRate = 0.75f,
    };
}
