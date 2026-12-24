using System.Linq;
using MasterOfDifficulty.Core.Tests.Localization;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

public class DifficultyRulesTests
{
    private static Difficulty On(GameModeValues values) => new(true, true, values);

    [Fact]
    public void DroughtsOffZeroesThree()
    {
        var effective = DifficultyRules.Effective(new Difficulty(false, true, Presets.Normal));
        Assert.Equal(new Range<int>(0, 0), effective.DroughtDuration);
        Assert.Equal(0f, effective.DroughtDurationHandicapMultiplier);
        Assert.Equal(0, effective.DroughtDurationHandicapCycles);
        Assert.Equal(1f, effective.ChanceForBadtide);
    }

    [Fact]
    public void BadtidesOffZeroesFive()
    {
        var effective = DifficultyRules.Effective(new Difficulty(true, false, Presets.Normal));
        Assert.Equal(new Range<int>(0, 0), effective.BadtideDuration);
        Assert.Equal(0f, effective.BadtideDurationHandicapMultiplier);
        Assert.Equal(0, effective.BadtideDurationHandicapCycles);
        Assert.Equal(0, effective.CyclesBeforeRandomizingBadtide);
        Assert.Equal(0f, effective.ChanceForBadtide);
    }

    [Fact]
    public void BothOff()
    {
        var effective = DifficultyRules.Effective(new Difficulty(false, false, Presets.Normal));
        Assert.Equal(0f, effective.ChanceForBadtide);
        Assert.Equal(new Range<int>(0, 0), effective.DroughtDuration);
        Assert.Equal(new Range<int>(0, 0), effective.BadtideDuration);
    }

    [Fact]
    public void MinAboveMaxIsAnErrorForAllFiveRanges()
    {
        var values = Presets.Normal with
        {
            AdultAgeProgress = new Range<float>(0.8f, 0.2f),
            ChildAgeProgress = new Range<float>(0.9f, 0.1f),
            TemperateWeatherDuration = new Range<int>(20, 10),
            DroughtDuration = new Range<int>(20, 10),
            BadtideDuration = new Range<int>(20, 10),
        };
        var errors = DifficultyRules.Errors(On(values), TestTexts.English);
        Assert.Equal(
            new[]
            {
                "Adult age progress: min is above max",
                "Child age progress: min is above max",
                "Temperate season: min is above max",
                "Drought length: min is above max",
                "Badtide length: min is above max",
            },
            errors);
    }

    [Fact]
    public void EqualMinAndMaxIsFine()
    {
        var values = Presets.Normal with
        {
            TemperateWeatherDuration = new Range<int>(12, 12),
            DroughtDuration = new Range<int>(7, 7),
            BadtideDuration = new Range<int>(5, 5),
            AdultAgeProgress = new Range<float>(0.5f, 0.5f),
            ChildAgeProgress = new Range<float>(0.5f, 0.5f),
        };
        Assert.Empty(DifficultyRules.Errors(On(values), TestTexts.English));
    }

    [Fact]
    public void SwitchedOffRangeIsNotAnError()
    {
        var noDroughts = Presets.Normal with { DroughtDuration = new Range<int>(20, 10) };
        Assert.Empty(DifficultyRules.Errors(new Difficulty(false, true, noDroughts), TestTexts.English));

        var noBadtides = Presets.Normal with { BadtideDuration = new Range<int>(20, 10) };
        Assert.Empty(DifficultyRules.Errors(new Difficulty(true, false, noBadtides), TestTexts.English));
    }

    [Fact]
    public void ClampPullsEveryValueIntoItsLimits()
    {
        var extreme = Presets.Normal with
        {
            StartingAdults = -3,
            AdultAgeProgress = new Range<float>(-1f, 7f),
            StartingChildren = 999,
            ChildAgeProgress = new Range<float>(-0.5f, 2f),
            FoodConsumption = 0.01f,
            WaterConsumption = 50f,
            StartingFood = -10,
            StartingWater = 2_000_000,
            TemperateWeatherDuration = new Range<int>(-2, 5),
            InjuryChance = 20f,
            DemolishableRecoveryRate = 3f,
        };
        var clamped = DifficultyRules.Clamp(extreme);
        Assert.Equal(1, clamped.StartingAdults);
        Assert.Equal(new Range<float>(0f, 1f), clamped.AdultAgeProgress);
        Assert.Equal(250, clamped.StartingChildren);
        Assert.Equal(new Range<float>(0f, 1f), clamped.ChildAgeProgress);
        Assert.Equal(0.1f, clamped.FoodConsumption);
        Assert.Equal(10f, clamped.WaterConsumption);
        Assert.Equal(0, clamped.StartingFood);
        Assert.Equal(999999, clamped.StartingWater);
        Assert.Equal(new Range<int>(3, 5), clamped.TemperateWeatherDuration);
        Assert.Equal(10f, clamped.InjuryChance);
        Assert.Equal(1f, clamped.DemolishableRecoveryRate);
    }

    private static GameModeValues Everywhere(int whole, float fraction) => new()
    {
        StartingAdults = whole,
        AdultAgeProgress = new Range<float>(fraction, fraction),
        StartingChildren = whole,
        ChildAgeProgress = new Range<float>(fraction, fraction),
        FoodConsumption = fraction,
        WaterConsumption = fraction,
        StartingFood = whole,
        StartingWater = whole,
        TemperateWeatherDuration = new Range<int>(whole, whole),
        DroughtDuration = new Range<int>(whole, whole),
        DroughtDurationHandicapMultiplier = fraction,
        DroughtDurationHandicapCycles = whole,
        CyclesBeforeRandomizingBadtide = whole,
        ChanceForBadtide = fraction,
        BadtideDuration = new Range<int>(whole, whole),
        BadtideDurationHandicapMultiplier = fraction,
        BadtideDurationHandicapCycles = whole,
        InjuryChance = fraction,
        DemolishableRecoveryRate = fraction,
    };

    private static readonly GameModeValues Lowest = Everywhere(0, 0f) with
    {
        StartingAdults = 1,
        FoodConsumption = 0.1f,
        WaterConsumption = 0.1f,
        TemperateWeatherDuration = new Range<int>(3, 3),
    };

    private static readonly GameModeValues Highest = Everywhere(int.MaxValue, 1f) with
    {
        StartingAdults = 250,
        StartingChildren = 250,
        FoodConsumption = 10f,
        WaterConsumption = 10f,
        StartingFood = 999999,
        StartingWater = 999999,
        InjuryChance = 10f,
    };

    [Fact]
    public void ClampHasTheRightLimitsForAllNineteen()
    {
        Assert.Equal(Lowest, DifficultyRules.Clamp(Everywhere(int.MinValue, float.NegativeInfinity)));
        Assert.Equal(Lowest, DifficultyRules.Clamp(Everywhere(int.MinValue, float.NaN)));
        Assert.Equal(Highest, DifficultyRules.Clamp(Everywhere(int.MaxValue, float.PositiveInfinity)));
    }

    [Fact]
    public void ClampLeavesTheThreePresetsUnchanged()
    {
        foreach (var preset in new[] { Presets.Easy, Presets.Normal, Presets.Hard })
        {
            Assert.Equal(preset, DifficultyRules.Clamp(preset));
        }
    }

    [Fact]
    public void ClampLeavesAnInvertedRangeAlone()
    {
        // Min above max is a problem the screen reports, not something to repair silently.
        var inverted = Presets.Normal with { DroughtDuration = new Range<int>(20, 10) };
        Assert.Equal(new Range<int>(20, 10), DifficultyRules.Clamp(inverted).DroughtDuration);
    }

    [Fact]
    public void ClampTreatsNaNAsMinimum()
    {
        var broken = Presets.Normal with
        {
            AdultAgeProgress = new Range<float>(float.NaN, 0.7f),
            FoodConsumption = float.NaN,
            InjuryChance = float.NaN,
            DemolishableRecoveryRate = float.NaN,
        };
        var clamped = DifficultyRules.Clamp(broken);
        Assert.Equal(0f, clamped.AdultAgeProgress.Min);
        Assert.Equal(0.1f, clamped.FoodConsumption);
        Assert.Equal(0f, clamped.InjuryChance);
        Assert.Equal(0f, clamped.DemolishableRecoveryRate);
    }
}
