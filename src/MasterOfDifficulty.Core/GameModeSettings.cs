using System.Collections.Generic;
using static MasterOfDifficulty.Core.InputGroup;
using static MasterOfDifficulty.Core.ValueKinds;

namespace MasterOfDifficulty.Core;

// The 19 settings, each defined here once: how it is read and written, its limits, its texts and its place on the screen.
// The order is that of the JSON. The screen sorts by group and column and otherwise keeps this order.
public static class GameModeSettings
{
    private const int NoMax = int.MaxValue;

    public static IReadOnlyList<Setting> All { get; } = new Setting[]
    {
        new Setting<int>("StartingAdults", Whole, v => v.StartingAdults, (v, x) => v with { StartingAdults = x })
            { Group = Population, Column = 0, Limits = new(1, 250), LabelKey = GameKeys.StartingAdults },
        new Setting<Range<float>>("AdultAgeProgress", PercentRange, v => v.AdultAgeProgress, (v, x) => v with { AdultAgeProgress = x })
            { Group = Population, Column = 0, Limits = new(0, 100) },
        new Setting<int>("StartingChildren", Whole, v => v.StartingChildren, (v, x) => v with { StartingChildren = x })
            { Group = Population, Column = 1, Limits = new(0, 250), LabelKey = GameKeys.StartingChildren },
        new Setting<Range<float>>("ChildAgeProgress", PercentRange, v => v.ChildAgeProgress, (v, x) => v with { ChildAgeProgress = x })
            { Group = Population, Column = 1, Limits = new(0, 100) },
        new Setting<float>("FoodConsumption", Percent, v => v.FoodConsumption, (v, x) => v with { FoodConsumption = x })
            { Group = Resources, Column = 0, Limits = new(10, 1000), LabelKey = GameKeys.FoodConsumption },
        new Setting<float>("WaterConsumption", Percent, v => v.WaterConsumption, (v, x) => v with { WaterConsumption = x })
            { Group = Resources, Column = 1, Limits = new(10, 1000), LabelKey = GameKeys.WaterConsumption },
        new Setting<int>("StartingFood", Whole, v => v.StartingFood, (v, x) => v with { StartingFood = x })
            { Group = Resources, Column = 0, Limits = new(0, 999999), LabelKey = GameKeys.StartingFood },
        new Setting<int>("StartingWater", Whole, v => v.StartingWater, (v, x) => v with { StartingWater = x })
            { Group = Resources, Column = 1, Limits = new(0, 999999), LabelKey = GameKeys.StartingWater },
        new Setting<Range<int>>("TemperateWeatherDuration", WholeRange, v => v.TemperateWeatherDuration, (v, x) => v with { TemperateWeatherDuration = x })
            { Group = Weather, Column = 0, Limits = new(3, NoMax) },
        new Setting<Range<int>>("DroughtDuration", WholeRange, v => v.DroughtDuration, (v, x) => v with { DroughtDuration = x })
            { Group = Weather, Column = 0, Limits = new(0, NoMax), Switch = HazardSwitch.Drought },
        new Setting<float>("DroughtDurationHandicapMultiplier", Percent, v => v.DroughtDurationHandicapMultiplier, (v, x) => v with { DroughtDurationHandicapMultiplier = x })
            { Group = Weather, Column = 0, Limits = new(0, 100), Switch = HazardSwitch.Drought, HasTip = true },
        new Setting<int>("DroughtDurationHandicapCycles", Whole, v => v.DroughtDurationHandicapCycles, (v, x) => v with { DroughtDurationHandicapCycles = x })
            { Group = Weather, Column = 0, Limits = new(0, NoMax), Switch = HazardSwitch.Drought, HasTip = true },
        new Setting<int>("CyclesBeforeRandomizingBadtide", Whole, v => v.CyclesBeforeRandomizingBadtide, (v, x) => v with { CyclesBeforeRandomizingBadtide = x })
            { Group = Weather, Column = 1, Limits = new(0, NoMax), Switch = HazardSwitch.Badtide },
        new Setting<float>("ChanceForBadtide", Percent, v => v.ChanceForBadtide, (v, x) => v with { ChanceForBadtide = x })
            { Group = Weather, Column = 1, Limits = new(0, 100), Switch = HazardSwitch.Badtide, HasTip = true },
        new Setting<Range<int>>("BadtideDuration", WholeRange, v => v.BadtideDuration, (v, x) => v with { BadtideDuration = x })
            { Group = Weather, Column = 1, Limits = new(0, NoMax), Switch = HazardSwitch.Badtide },
        new Setting<float>("BadtideDurationHandicapMultiplier", Percent, v => v.BadtideDurationHandicapMultiplier, (v, x) => v with { BadtideDurationHandicapMultiplier = x })
            { Group = Weather, Column = 1, Limits = new(0, 100), Switch = HazardSwitch.Badtide, HasTip = true },
        new Setting<int>("BadtideDurationHandicapCycles", Whole, v => v.BadtideDurationHandicapCycles, (v, x) => v with { BadtideDurationHandicapCycles = x })
            { Group = Weather, Column = 1, Limits = new(0, NoMax), Switch = HazardSwitch.Badtide, HasTip = true },
        new Setting<float>("InjuryChance", Percent, v => v.InjuryChance, (v, x) => v with { InjuryChance = x })
            { Group = Other, Column = 0, Limits = new(0, 1000), LabelKey = GameKeys.InjuryChance },
        new Setting<float>("DemolishableRecoveryRate", Percent, v => v.DemolishableRecoveryRate, (v, x) => v with { DemolishableRecoveryRate = x })
            { Group = Other, Column = 1, Limits = new(0, 100) },
    };
}
