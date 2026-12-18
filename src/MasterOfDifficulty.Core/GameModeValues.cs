namespace MasterOfDifficulty.Core;

public readonly record struct IntRange(int Min, int Max);

public readonly record struct FloatRange(float Min, float Max);

// The 19 values of a new game, named and typed as the game's GameModeSpec.
public sealed record GameModeValues
{
    public int StartingAdults { get; init; }
    public FloatRange AdultAgeProgress { get; init; }
    public int StartingChildren { get; init; }
    public FloatRange ChildAgeProgress { get; init; }
    public float FoodConsumption { get; init; }
    public float WaterConsumption { get; init; }
    public int StartingFood { get; init; }
    public int StartingWater { get; init; }
    public IntRange TemperateWeatherDuration { get; init; }
    public IntRange DroughtDuration { get; init; }
    public float DroughtDurationHandicapMultiplier { get; init; }
    public int DroughtDurationHandicapCycles { get; init; }
    public int CyclesBeforeRandomizingBadtide { get; init; }
    public float ChanceForBadtide { get; init; }
    public IntRange BadtideDuration { get; init; }
    public float BadtideDurationHandicapMultiplier { get; init; }
    public int BadtideDurationHandicapCycles { get; init; }
    public float InjuryChance { get; init; }
    public float DemolishableRecoveryRate { get; init; }
}

// A player's choice of values plus the two hazard switches. The switches are part of
// the choice, not of the values: a switched-off hazard is zeroed by DifficultyRules.Effective.
public sealed record Difficulty(bool DroughtsOn, bool BadtidesOn, GameModeValues Values);
