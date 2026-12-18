using System;
using System.Collections.Generic;
using System.Linq;

namespace MasterOfDifficulty.Core;

public enum InputGroup { Weather, Population, Resources, Other }

public enum HazardSwitch { None, Drought, Badtide }

// One number field. Percent inputs are shown as whole percents: 0.38 is 38.
public sealed class InputDef
{
    public InputDef(string name, string settingKey, string label, string? tip, InputGroup group, int column,
        HazardSwitch hazardSwitch, bool isPercent, int min, int max,
        Func<GameModeValues, int> get, Func<GameModeValues, int, GameModeValues> with)
    {
        Name = name;
        SettingKey = settingKey;
        Label = label;
        Tip = tip;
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
    public string Label { get; }
    public string? Tip { get; }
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
        list.AddRange(IntRangeInputs("TemperateWeatherDuration", "Temperate season (days)",
            InputGroup.Weather, 0, 3, NoMax, HazardSwitch.None, null,
            v => v.TemperateWeatherDuration, (v, r) => v with { TemperateWeatherDuration = r }));
        list.AddRange(IntRangeInputs("DroughtDuration", "Drought length (days)",
            InputGroup.Weather, 0, 0, NoMax, HazardSwitch.Drought, null,
            v => v.DroughtDuration, (v, r) => v with { DroughtDuration = r }));
        list.Add(Percent("DroughtDurationHandicapMultiplier", "First drought length",
            InputGroup.Weather, 0, HazardSwitch.Drought,
            "Length of the 1st drought of the game, as a share of full length.",
            v => v.DroughtDurationHandicapMultiplier, (v, x) => v with { DroughtDurationHandicapMultiplier = x }));
        list.Add(Int("DroughtDurationHandicapCycles", "Droughts before full length",
            InputGroup.Weather, 0, 0, NoMax, HazardSwitch.Drought,
            "Droughts are counted, not cycles: with 5, droughts grow step by step and the 6th drought is full length. Badtides do not count.",
            v => v.DroughtDurationHandicapCycles, (v, x) => v with { DroughtDurationHandicapCycles = x }));

        list.Add(Int("CyclesBeforeRandomizingBadtide", "Cycles before badtides can start",
            InputGroup.Weather, 1, 0, NoMax, HazardSwitch.Badtide, null,
            v => v.CyclesBeforeRandomizingBadtide, (v, x) => v with { CyclesBeforeRandomizingBadtide = x }));
        list.Add(Percent("ChanceForBadtide", "Chance of badtide",
            InputGroup.Weather, 1, HazardSwitch.Badtide,
            "The starting chance for each dry season. The game raises or lowers it to break up long runs of the same weather (see Tip by the timeline).",
            v => v.ChanceForBadtide, (v, x) => v with { ChanceForBadtide = x }));
        list.AddRange(IntRangeInputs("BadtideDuration", "Badtide length (days)",
            InputGroup.Weather, 1, 0, NoMax, HazardSwitch.Badtide, null,
            v => v.BadtideDuration, (v, r) => v with { BadtideDuration = r }));
        list.Add(Percent("BadtideDurationHandicapMultiplier", "First badtide length",
            InputGroup.Weather, 1, HazardSwitch.Badtide,
            "Length of the 1st badtide of the game, as a share of full length, however late it comes.",
            v => v.BadtideDurationHandicapMultiplier, (v, x) => v with { BadtideDurationHandicapMultiplier = x }));
        list.Add(Int("BadtideDurationHandicapCycles", "Badtides before full length",
            InputGroup.Weather, 1, 0, NoMax, HazardSwitch.Badtide,
            "Badtides are counted, not cycles: with 5, badtides grow step by step and the 6th badtide is full length. Droughts do not count.",
            v => v.BadtideDurationHandicapCycles, (v, x) => v with { BadtideDurationHandicapCycles = x }));

        // Population
        list.Add(Int("StartingAdults", "Starting adults", InputGroup.Population, 0, 1, 250, HazardSwitch.None, null,
            v => v.StartingAdults, (v, x) => v with { StartingAdults = x }));
        list.AddRange(PercentRangeInputs("AdultAgeProgress", "Adult age progress", InputGroup.Population, 0,
            v => v.AdultAgeProgress, (v, r) => v with { AdultAgeProgress = r }));
        list.Add(Int("StartingChildren", "Starting children", InputGroup.Population, 1, 0, 250, HazardSwitch.None, null,
            v => v.StartingChildren, (v, x) => v with { StartingChildren = x }));
        list.AddRange(PercentRangeInputs("ChildAgeProgress", "Child age progress", InputGroup.Population, 1,
            v => v.ChildAgeProgress, (v, r) => v with { ChildAgeProgress = r }));

        // Resources
        list.Add(Percent("FoodConsumption", "Food consumption", InputGroup.Resources, 0, HazardSwitch.None, null,
            v => v.FoodConsumption, (v, x) => v with { FoodConsumption = x }, 10, 1000));
        list.Add(Int("StartingFood", "Starting food", InputGroup.Resources, 0, 0, 999999, HazardSwitch.None, null,
            v => v.StartingFood, (v, x) => v with { StartingFood = x }));
        list.Add(Percent("WaterConsumption", "Water consumption", InputGroup.Resources, 1, HazardSwitch.None, null,
            v => v.WaterConsumption, (v, x) => v with { WaterConsumption = x }, 10, 1000));
        list.Add(Int("StartingWater", "Starting water", InputGroup.Resources, 1, 0, 999999, HazardSwitch.None, null,
            v => v.StartingWater, (v, x) => v with { StartingWater = x }));

        // Other
        list.Add(Percent("InjuryChance", "Injury chance", InputGroup.Other, 0, HazardSwitch.None, null,
            v => v.InjuryChance, (v, x) => v with { InjuryChance = x }, 0, 1000));
        list.Add(Percent("DemolishableRecoveryRate", "Recovered from demolishing", InputGroup.Other, 1, HazardSwitch.None, null,
            v => v.DemolishableRecoveryRate, (v, x) => v with { DemolishableRecoveryRate = x }, 0, 100));

        return list;
    }

    private static InputDef Int(string name, string label, InputGroup group, int column, int min, int max,
        HazardSwitch hazardSwitch, string? tip, Func<GameModeValues, int> get, Func<GameModeValues, int, GameModeValues> with) =>
        new(name, name, label, tip, group, column, hazardSwitch, false, min, max, get, with);

    private static InputDef Percent(string name, string label, InputGroup group, int column, HazardSwitch hazardSwitch,
        string? tip, Func<GameModeValues, float> get, Func<GameModeValues, float, GameModeValues> with,
        int min = 0, int max = 100) =>
        new(name, name, label, tip, group, column, hazardSwitch, true, min, max,
            v => ToPercent(get(v)), (v, p) => with(v, Fraction(p)));

    private static IEnumerable<InputDef> IntRangeInputs(string key, string label, InputGroup group, int column,
        int min, int max, HazardSwitch hazardSwitch, string? tip,
        Func<GameModeValues, IntRange> getRange, Func<GameModeValues, IntRange, GameModeValues> setRange)
    {
        yield return new InputDef("Min" + key, key, label, tip, group, column, hazardSwitch, false, min, max,
            v => getRange(v).Min, (v, x) => setRange(v, getRange(v) with { Min = x }));
        yield return new InputDef("Max" + key, key, label, tip, group, column, hazardSwitch, false, min, max,
            v => getRange(v).Max, (v, x) => setRange(v, getRange(v) with { Max = x }));
    }

    private static IEnumerable<InputDef> PercentRangeInputs(string key, string label, InputGroup group, int column,
        Func<GameModeValues, FloatRange> getRange, Func<GameModeValues, FloatRange, GameModeValues> setRange)
    {
        yield return new InputDef("Min" + key, key, label, null, group, column, HazardSwitch.None, true, 0, 100,
            v => ToPercent(getRange(v).Min), (v, x) => setRange(v, getRange(v) with { Min = Fraction(x) }));
        yield return new InputDef("Max" + key, key, label, null, group, column, HazardSwitch.None, true, 0, 100,
            v => ToPercent(getRange(v).Max), (v, x) => setRange(v, getRange(v) with { Max = Fraction(x) }));
    }

    // Same conversion as the game's controller: round to the nearest whole percent.
    internal static int ToPercent(float fraction) => (int)Math.Round(fraction * 100f);

    internal static float Fraction(int percent) => percent / 100f;
}
