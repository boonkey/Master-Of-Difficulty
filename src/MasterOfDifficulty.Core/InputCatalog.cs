using System;
using System.Collections.Generic;
using System.Linq;

namespace MasterOfDifficulty.Core;

// One number box. Name is the stock one, e.g. "StartingAdults" or "MinDroughtDuration".
// Get and With use display units: 0.38 is 38 in a percent box.
public sealed record InputDef(string Name, Setting Setting, bool IsPercent,
    Func<GameModeValues, int> Get, Func<GameModeValues, int, GameModeValues> With)
{
    public string SettingKey => Setting.Name;
    public string LabelKey => Setting.LabelKey;
    public string? TipKey => Setting.TipKey;
    public InputGroup Group => Setting.Group;
    public int Column => Setting.Column;
    public HazardSwitch Switch => Setting.Switch;
    public int Min => Setting.Limits.Min;
    public int Max => Setting.Limits.Max;
}

// The 24 number boxes in the order of the screen.
public static class InputCatalog
{
    public static IReadOnlyList<InputDef> All { get; } = GameModeSettings.All
        .OrderBy(setting => setting.Group)
        .ThenBy(setting => setting.Column)
        .SelectMany(setting => setting.Inputs)
        .ToList();

    public static InputDef ByName(string name) =>
        All.Single(input => input.Name == name);

    internal static float Fraction(int percent) => percent / 100f;
}
