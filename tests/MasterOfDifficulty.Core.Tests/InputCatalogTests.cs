using System.Linq;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

public class InputCatalogTests
{
    // Every box in the order of the screen: name, setting, label key, tip key, group, column, switch, percent, limits.
    private static readonly string[] Expected =
    {
        "MinTemperateWeatherDuration|TemperateWeatherDuration|MasterOfDifficulty.Setting.TemperateWeatherDuration||Weather|0|None|False|3|2147483647",
        "MaxTemperateWeatherDuration|TemperateWeatherDuration|MasterOfDifficulty.Setting.TemperateWeatherDuration||Weather|0|None|False|3|2147483647",
        "MinDroughtDuration|DroughtDuration|MasterOfDifficulty.Setting.DroughtDuration||Weather|0|Drought|False|0|2147483647",
        "MaxDroughtDuration|DroughtDuration|MasterOfDifficulty.Setting.DroughtDuration||Weather|0|Drought|False|0|2147483647",
        "DroughtDurationHandicapMultiplier|DroughtDurationHandicapMultiplier|MasterOfDifficulty.Setting.DroughtDurationHandicapMultiplier|MasterOfDifficulty.SettingTip.DroughtDurationHandicapMultiplier|Weather|0|Drought|True|0|100",
        "DroughtDurationHandicapCycles|DroughtDurationHandicapCycles|MasterOfDifficulty.Setting.DroughtDurationHandicapCycles|MasterOfDifficulty.SettingTip.DroughtDurationHandicapCycles|Weather|0|Drought|False|0|2147483647",
        "CyclesBeforeRandomizingBadtide|CyclesBeforeRandomizingBadtide|MasterOfDifficulty.Setting.CyclesBeforeRandomizingBadtide||Weather|1|Badtide|False|0|2147483647",
        "ChanceForBadtide|ChanceForBadtide|MasterOfDifficulty.Setting.ChanceForBadtide|MasterOfDifficulty.SettingTip.ChanceForBadtide|Weather|1|Badtide|True|0|100",
        "MinBadtideDuration|BadtideDuration|MasterOfDifficulty.Setting.BadtideDuration||Weather|1|Badtide|False|0|2147483647",
        "MaxBadtideDuration|BadtideDuration|MasterOfDifficulty.Setting.BadtideDuration||Weather|1|Badtide|False|0|2147483647",
        "BadtideDurationHandicapMultiplier|BadtideDurationHandicapMultiplier|MasterOfDifficulty.Setting.BadtideDurationHandicapMultiplier|MasterOfDifficulty.SettingTip.BadtideDurationHandicapMultiplier|Weather|1|Badtide|True|0|100",
        "BadtideDurationHandicapCycles|BadtideDurationHandicapCycles|MasterOfDifficulty.Setting.BadtideDurationHandicapCycles|MasterOfDifficulty.SettingTip.BadtideDurationHandicapCycles|Weather|1|Badtide|False|0|2147483647",
        "StartingAdults|StartingAdults|NewGameConfigurationPanel.StartingAdults||Population|0|None|False|1|250",
        "MinAdultAgeProgress|AdultAgeProgress|MasterOfDifficulty.Setting.AdultAgeProgress||Population|0|None|True|0|100",
        "MaxAdultAgeProgress|AdultAgeProgress|MasterOfDifficulty.Setting.AdultAgeProgress||Population|0|None|True|0|100",
        "StartingChildren|StartingChildren|NewGameConfigurationPanel.StartingChildren||Population|1|None|False|0|250",
        "MinChildAgeProgress|ChildAgeProgress|MasterOfDifficulty.Setting.ChildAgeProgress||Population|1|None|True|0|100",
        "MaxChildAgeProgress|ChildAgeProgress|MasterOfDifficulty.Setting.ChildAgeProgress||Population|1|None|True|0|100",
        "FoodConsumption|FoodConsumption|NewGameConfigurationPanel.FoodConsumption||Resources|0|None|True|10|1000",
        "StartingFood|StartingFood|NewGameConfigurationPanel.StartingFood||Resources|0|None|False|0|999999",
        "WaterConsumption|WaterConsumption|NewGameConfigurationPanel.WaterConsumption||Resources|1|None|True|10|1000",
        "StartingWater|StartingWater|NewGameConfigurationPanel.StartingWater||Resources|1|None|False|0|999999",
        "InjuryChance|InjuryChance|NewGameConfigurationPanel.InjuryChance||Other|0|None|True|0|1000",
        "DemolishableRecoveryRate|DemolishableRecoveryRate|MasterOfDifficulty.Setting.DemolishableRecoveryRate||Other|1|None|True|0|100",
    };

    [Fact]
    public void EveryInputIsAsExpectedAndInOrder() =>
        Assert.Equal(Expected, InputCatalog.All.Select(i => string.Join("|",
            i.Name, i.SettingKey, i.LabelKey, i.TipKey, i.Group, i.Column, i.Switch, i.IsPercent, i.Min, i.Max)));

    // A setting that is missing from the list would not be saved, clamped or shown.
    [Fact]
    public void EveryValueHasASettingInTheOrderOfTheFile() =>
        Assert.Equal(typeof(GameModeValues).GetProperties().Select(p => p.Name), GameModeSettings.All.Select(s => s.Name));

    // Setting one box changes that value and nothing else.
    [Fact]
    public void EveryInputReadsAndWritesItsOwnValue()
    {
        foreach (var input in InputCatalog.All)
        {
            var changed = input.With(Presets.Normal, 77);
            Assert.Equal(77, input.Get(changed));
            Assert.All(InputCatalog.All.Where(other => other != input),
                other => Assert.Equal(other.Get(Presets.Normal), other.Get(changed)));
        }
    }

    [Fact]
    public void EveryPercentRoundTrips()
    {
        var input = InputCatalog.ByName("InjuryChance");
        for (var p = input.Min; p <= input.Max; p++)
        {
            Assert.Equal(p, input.Get(input.With(Presets.Normal, p)));
        }
    }
}
