using System;
using System.Collections.Generic;
using System.Linq;

namespace MasterOfDifficulty.Core;

public static class DifficultyRules
{
    // Ranges that must not have a min above their max, as in the mockup's errors(). A switched-off hazard is not checked.
    private static readonly RangeRule[] RangeRules =
    {
        new("Setting.AdultAgeProgress", "AdultAgeProgress", d => d.Values.AdultAgeProgress.Min > d.Values.AdultAgeProgress.Max),
        new("Setting.ChildAgeProgress", "ChildAgeProgress", d => d.Values.ChildAgeProgress.Min > d.Values.ChildAgeProgress.Max),
        new("Error.TemperateSeason", "TemperateWeatherDuration", d => d.Values.TemperateWeatherDuration.Min > d.Values.TemperateWeatherDuration.Max),
        new("Error.DroughtLength", "DroughtDuration", d => d.DroughtsOn && d.Values.DroughtDuration.Min > d.Values.DroughtDuration.Max),
        new("Error.BadtideLength", "BadtideDuration", d => d.BadtidesOn && d.Values.BadtideDuration.Min > d.Values.BadtideDuration.Max),
    };

    // Same zeroing rules as the game's CustomNewGameModeController.
    public static GameModeValues Effective(Difficulty d) => (d.DroughtsOn, d.BadtidesOn) switch
    {
        (true, true) => d.Values,
        (true, false) => WithoutBadtides(d.Values),
        (false, true) => WithoutDroughts(d.Values) with { ChanceForBadtide = 1f },
        (false, false) => WithoutBadtides(WithoutDroughts(d.Values)),
    };

    private static GameModeValues WithoutDroughts(GameModeValues v) => v with
    {
        DroughtDuration = new Range<int>(0, 0),
        DroughtDurationHandicapMultiplier = 0f,
        DroughtDurationHandicapCycles = 0,
    };

    private static GameModeValues WithoutBadtides(GameModeValues v) => v with
    {
        CyclesBeforeRandomizingBadtide = 0,
        BadtideDuration = new Range<int>(0, 0),
        BadtideDurationHandicapMultiplier = 0f,
        BadtideDurationHandicapCycles = 0,
        ChanceForBadtide = 0f,
    };

    public static IReadOnlyList<string> Errors(Difficulty d, Texts texts) =>
        Broken(d).Select(rule => texts.T("Error.MinAboveMax", texts.T(rule.LabelKey))).ToList();

    public static IReadOnlyCollection<string> InvalidInputs(Difficulty d) =>
        Broken(d).SelectMany(rule => new[] { "Min" + rule.SettingKey, "Max" + rule.SettingKey }).ToList();

    public static GameModeValues Clamp(GameModeValues values) =>
        GameModeSettings.All.Aggregate(values, (v, setting) => setting.Clamp(v));

    private static IEnumerable<RangeRule> Broken(Difficulty d) => RangeRules.Where(rule => rule.IsBroken(d));

    private sealed record RangeRule(string LabelKey, string SettingKey, Func<Difficulty, bool> IsBroken);
}
