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
}

// A player's choice of values plus the two hazard switches. The switches are part of
// the choice, not of the values: a switched-off hazard is zeroed by DifficultyRules.Effective.
public sealed record Difficulty(bool DroughtsOn, bool BadtidesOn, GameModeValues Values);
