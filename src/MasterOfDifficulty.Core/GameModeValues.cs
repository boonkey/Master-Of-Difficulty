namespace MasterOfDifficulty.Core;

public readonly record struct Range<T>(T Min, T Max);

// The 19 values of a new game, named and typed as the game's GameModeSpec.
public sealed record GameModeValues
{
    public int StartingAdults { get; init; }
    public Range<float> AdultAgeProgress { get; init; }
    public int StartingChildren { get; init; }
    public Range<float> ChildAgeProgress { get; init; }
    public float FoodConsumption { get; init; }
    public float WaterConsumption { get; init; }
    public int StartingFood { get; init; }
    public int StartingWater { get; init; }
    public Range<int> TemperateWeatherDuration { get; init; }
    public Range<int> DroughtDuration { get; init; }
    public float DroughtDurationHandicapMultiplier { get; init; }
    public int DroughtDurationHandicapCycles { get; init; }
    public int CyclesBeforeRandomizingBadtide { get; init; }
    public float ChanceForBadtide { get; init; }
    public Range<int> BadtideDuration { get; init; }
    public float BadtideDurationHandicapMultiplier { get; init; }
    public int BadtideDurationHandicapCycles { get; init; }
    public float InjuryChance { get; init; }
    public float DemolishableRecoveryRate { get; init; }

    // Whether the hazard comes up at all. A 100% badtide chance still leaves droughts before the first badtide.
    internal bool DroughtsHappen => ChanceForBadtide < 1 || CyclesBeforeRandomizingBadtide > 0;
    internal bool BadtidesHappen => ChanceForBadtide > 0;

    public HazardValues Of(Hazard hazard) => hazard == Hazard.Drought
        ? new HazardValues(DroughtDuration, DroughtDurationHandicapMultiplier, DroughtDurationHandicapCycles)
        : new HazardValues(BadtideDuration, BadtideDurationHandicapMultiplier, BadtideDurationHandicapCycles);
}

// The values droughts and badtides both have. The first EarlyCycles of a hazard are shorter, starting at EarlyMultiplier.
public readonly record struct HazardValues(Range<int> Duration, float EarlyMultiplier, int EarlyCycles)
{
    internal bool StartsShorter => EarlyCycles > 0 && EarlyMultiplier < 1;

    internal Length FullLength => WeatherMath.LenAt(Duration.Min, Duration.Max, 1);

    // k starts at 1: the first one of the game.
    internal Length LengthOf(double k) =>
        WeatherMath.LenAt(Duration.Min, Duration.Max, WeatherMath.HandicapMultiplier(k, EarlyMultiplier, EarlyCycles));
}

// A player's choice of values plus the two hazard switches. The switches are part of
// the choice, not of the values: a switched-off hazard is zeroed by DifficultyRules.Effective.
public sealed record Difficulty(bool DroughtsOn, bool BadtidesOn, GameModeValues Values)
{
    // Settings that belong to neither hazard are always on.
    public bool IsOn(HazardSwitch hazard) => hazard switch
    {
        HazardSwitch.Drought => DroughtsOn,
        HazardSwitch.Badtide => BadtidesOn,
        _ => true,
    };
}
