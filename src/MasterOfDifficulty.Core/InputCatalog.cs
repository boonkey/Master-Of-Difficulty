using System;
using System.Collections.Generic;
using System.Linq;

namespace MasterOfDifficulty.Core;

public enum InputGroup { Weather, Population, Resources, Other }

public enum HazardSwitch { None, Drought, Badtide }

// One number field. Percent inputs are shown as whole percents: 0.38 is 38.
public sealed class InputDef
{
    public InputDef(string name, string settingKey, string labelKey, string? tipKey, InputGroup group, int column,
        HazardSwitch hazardSwitch, bool isPercent, int min, int max,
        Func<GameModeValues, int> get, Func<GameModeValues, int, GameModeValues> with)
    {
        Name = name;
        SettingKey = settingKey;
        LabelKey = labelKey;
        TipKey = tipKey;
        Group = group;
        Column = column;
        Switch = hazardSwitch;
        IsPercent = isPercent;
        Min = min;
        Max = max;
        Get = get;
        With = with;
    }

    // Stock name, e.g. "StartingAdults" or "MinDroughtDuration".
    public string Name { get; }
    // GameModeSpec property, e.g. "DroughtDuration".
    public string SettingKey { get; }
    // Full keys of the label and of its tooltip: ours, or the game's own.
    public string LabelKey { get; }
    public string? TipKey { get; }
    public InputGroup Group { get; }
    // 0 or 1.
    public int Column { get; }
    public HazardSwitch Switch { get; }
    public bool IsPercent { get; }
    public int Min { get; }
    public int Max { get; }
    // Reads and writes the value in display units (whole percents for percent inputs).
    public Func<GameModeValues, int> Get { get; }
    public Func<GameModeValues, int, GameModeValues> With { get; }
}

public static class InputCatalog
{
    private const int NoMax = int.MaxValue;

    public static IReadOnlyList<InputDef> All { get; } = Build();

    public static InputDef ByName(string name) =>
        All.Single(input => input.Name == name);

    private static IReadOnlyList<InputDef> Build()
    {
        var list = new List<InputDef>();

        // Weather
        list.AddRange(IntRangeInputs("TemperateWeatherDuration", "MasterOfDifficulty.Setting.TemperateWeatherDuration",
            InputGroup.Weather, 0, 3, NoMax, HazardSwitch.None, null,
            v => v.TemperateWeatherDuration, (v, r) => v with { TemperateWeatherDuration = r }));
        list.AddRange(IntRangeInputs("DroughtDuration", "MasterOfDifficulty.Setting.DroughtDuration",
            InputGroup.Weather, 0, 0, NoMax, HazardSwitch.Drought, null,
            v => v.DroughtDuration, (v, r) => v with { DroughtDuration = r }));
        list.Add(Percent("DroughtDurationHandicapMultiplier", "MasterOfDifficulty.Setting.DroughtDurationHandicapMultiplier",
            InputGroup.Weather, 0, HazardSwitch.Drought,
            "MasterOfDifficulty.SettingTip.DroughtDurationHandicapMultiplier",
            v => v.DroughtDurationHandicapMultiplier, (v, x) => v with { DroughtDurationHandicapMultiplier = x }));
        list.Add(Int("DroughtDurationHandicapCycles", "MasterOfDifficulty.Setting.DroughtDurationHandicapCycles",
            InputGroup.Weather, 0, 0, NoMax, HazardSwitch.Drought,
            "MasterOfDifficulty.SettingTip.DroughtDurationHandicapCycles",
            v => v.DroughtDurationHandicapCycles, (v, x) => v with { DroughtDurationHandicapCycles = x }));

        list.Add(Int("CyclesBeforeRandomizingBadtide", "MasterOfDifficulty.Setting.CyclesBeforeRandomizingBadtide",
            InputGroup.Weather, 1, 0, NoMax, HazardSwitch.Badtide, null,
            v => v.CyclesBeforeRandomizingBadtide, (v, x) => v with { CyclesBeforeRandomizingBadtide = x }));
        list.Add(Percent("ChanceForBadtide", "MasterOfDifficulty.Setting.ChanceForBadtide",
            InputGroup.Weather, 1, HazardSwitch.Badtide,
            "MasterOfDifficulty.SettingTip.ChanceForBadtide",
            v => v.ChanceForBadtide, (v, x) => v with { ChanceForBadtide = x }));
        list.AddRange(IntRangeInputs("BadtideDuration", "MasterOfDifficulty.Setting.BadtideDuration",
            InputGroup.Weather, 1, 0, NoMax, HazardSwitch.Badtide, null,
            v => v.BadtideDuration, (v, r) => v with { BadtideDuration = r }));
        list.Add(Percent("BadtideDurationHandicapMultiplier", "MasterOfDifficulty.Setting.BadtideDurationHandicapMultiplier",
            InputGroup.Weather, 1, HazardSwitch.Badtide,
            "MasterOfDifficulty.SettingTip.BadtideDurationHandicapMultiplier",
            v => v.BadtideDurationHandicapMultiplier, (v, x) => v with { BadtideDurationHandicapMultiplier = x }));
        list.Add(Int("BadtideDurationHandicapCycles", "MasterOfDifficulty.Setting.BadtideDurationHandicapCycles",
            InputGroup.Weather, 1, 0, NoMax, HazardSwitch.Badtide,
            "MasterOfDifficulty.SettingTip.BadtideDurationHandicapCycles",
            v => v.BadtideDurationHandicapCycles, (v, x) => v with { BadtideDurationHandicapCycles = x }));

        // Population
        list.Add(Int("StartingAdults", GameKeys.StartingAdults, InputGroup.Population, 0, 1, 250, HazardSwitch.None, null,
            v => v.StartingAdults, (v, x) => v with { StartingAdults = x }));
        list.AddRange(PercentRangeInputs("AdultAgeProgress", "MasterOfDifficulty.Setting.AdultAgeProgress", InputGroup.Population, 0,
            v => v.AdultAgeProgress, (v, r) => v with { AdultAgeProgress = r }));
        list.Add(Int("StartingChildren", GameKeys.StartingChildren, InputGroup.Population, 1, 0, 250, HazardSwitch.None, null,
            v => v.StartingChildren, (v, x) => v with { StartingChildren = x }));
        list.AddRange(PercentRangeInputs("ChildAgeProgress", "MasterOfDifficulty.Setting.ChildAgeProgress", InputGroup.Population, 1,
            v => v.ChildAgeProgress, (v, r) => v with { ChildAgeProgress = r }));

        // Resources
        list.Add(Percent("FoodConsumption", GameKeys.FoodConsumption, InputGroup.Resources, 0, HazardSwitch.None, null,
            v => v.FoodConsumption, (v, x) => v with { FoodConsumption = x }, 10, 1000));
        list.Add(Int("StartingFood", GameKeys.StartingFood, InputGroup.Resources, 0, 0, 999999, HazardSwitch.None, null,
            v => v.StartingFood, (v, x) => v with { StartingFood = x }));
        list.Add(Percent("WaterConsumption", GameKeys.WaterConsumption, InputGroup.Resources, 1, HazardSwitch.None, null,
            v => v.WaterConsumption, (v, x) => v with { WaterConsumption = x }, 10, 1000));
        list.Add(Int("StartingWater", GameKeys.StartingWater, InputGroup.Resources, 1, 0, 999999, HazardSwitch.None, null,
            v => v.StartingWater, (v, x) => v with { StartingWater = x }));

        // Other
        list.Add(Percent("InjuryChance", GameKeys.InjuryChance, InputGroup.Other, 0, HazardSwitch.None, null,
            v => v.InjuryChance, (v, x) => v with { InjuryChance = x }, 0, 1000));
        list.Add(Percent("DemolishableRecoveryRate", "MasterOfDifficulty.Setting.DemolishableRecoveryRate", InputGroup.Other, 1, HazardSwitch.None, null,
            v => v.DemolishableRecoveryRate, (v, x) => v with { DemolishableRecoveryRate = x }, 0, 100));

        return list;
    }

    private static InputDef Int(string name, string labelKey, InputGroup group, int column, int min, int max,
        HazardSwitch hazardSwitch, string? tipKey, Func<GameModeValues, int> get, Func<GameModeValues, int, GameModeValues> with) =>
        new(name, name, labelKey, tipKey, group, column, hazardSwitch, false, min, max, get, with);

    private static InputDef Percent(string name, string labelKey, InputGroup group, int column, HazardSwitch hazardSwitch,
        string? tipKey, Func<GameModeValues, float> get, Func<GameModeValues, float, GameModeValues> with,
        int min = 0, int max = 100) =>
        new(name, name, labelKey, tipKey, group, column, hazardSwitch, true, min, max,
            v => ToPercent(get(v)), (v, p) => with(v, Fraction(p)));

    private static IEnumerable<InputDef> IntRangeInputs(string key, string labelKey, InputGroup group, int column,
        int min, int max, HazardSwitch hazardSwitch, string? tipKey,
        Func<GameModeValues, Range<int>> getRange, Func<GameModeValues, Range<int>, GameModeValues> setRange)
    {
        yield return new InputDef("Min" + key, key, labelKey, tipKey, group, column, hazardSwitch, false, min, max,
            v => getRange(v).Min, (v, x) => setRange(v, getRange(v) with { Min = x }));
        yield return new InputDef("Max" + key, key, labelKey, tipKey, group, column, hazardSwitch, false, min, max,
            v => getRange(v).Max, (v, x) => setRange(v, getRange(v) with { Max = x }));
    }

    private static IEnumerable<InputDef> PercentRangeInputs(string key, string labelKey, InputGroup group, int column,
        Func<GameModeValues, Range<float>> getRange, Func<GameModeValues, Range<float>, GameModeValues> setRange)
    {
        yield return new InputDef("Min" + key, key, labelKey, null, group, column, HazardSwitch.None, true, 0, 100,
            v => ToPercent(getRange(v).Min), (v, x) => setRange(v, getRange(v) with { Min = Fraction(x) }));
        yield return new InputDef("Max" + key, key, labelKey, null, group, column, HazardSwitch.None, true, 0, 100,
            v => ToPercent(getRange(v).Max), (v, x) => setRange(v, getRange(v) with { Max = Fraction(x) }));
    }

    // Same conversion as the game's controller: round to the nearest whole percent.
    internal static int ToPercent(float fraction) => (int)Math.Round(fraction * 100f);

    internal static float Fraction(int percent) => percent / 100f;
}
