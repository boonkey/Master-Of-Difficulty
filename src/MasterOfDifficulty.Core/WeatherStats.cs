using System;
using System.Collections.Generic;
using System.Linq;

namespace MasterOfDifficulty.Core;

// How long a run of one hazard can get before the game halves, then rules out, another one.
public readonly record struct StreakLimit(bool Never, bool Endless, int? Half, int? Stop);

// One cycle placed on the day axis. Lo and Hi are the earliest and latest possible start of that season.
public sealed record TimelineCycle(Cycle Cycle, double Start, double HazardStart, double End,
    double HazardStartLo, double HazardStartHi, double EndLo, double EndHi);

// Everything the screen shows about one set of effective values. Day counts and averages are doubles
// so int.MaxValue inputs cannot overflow.
public sealed class WeatherStats
{
    public const int Days = 300;

    private const int CacheSize = 40;
    // Work cap for the early-length ramp when summing days before the first badtide, see SafeDays.
    private const long RampSumLimit = 1_000_000;

    // Water constants from the game's WaterSimulator / SoilMoistureSimulator / DayNightCycle blueprints.
    private const double SecondsPerDay = 768 * 0.6;
    private const double NormalEvaporation = 0.0001;
    private const double FastEvaporation = 0.001;
    private const double FastBelow = 0.02;
    private static readonly double PondModifier = (5 * Evaporation(2) + 4 * Evaporation(5)) / 9;
    private static readonly double SlowRate = NormalEvaporation * PondModifier * SecondsPerDay;
    private static readonly double FastRate = FastEvaporation * PondModifier * SecondsPerDay;

    private static readonly object CacheLock = new();
    private static readonly Dictionary<GameModeValues, WeatherStats> Cache = new();
    private static readonly Queue<GameModeValues> CacheOrder = new();

    private readonly GameModeValues _values;

    private WeatherStats(GameModeValues values)
    {
        _values = values;
        Model = new WeatherModel(values);
        Timeline = BuildTimeline(values.TemperateWeatherDuration, Model);
        LongestDrought = DroughtsHappen ? values.Of(Hazard.Drought).FullLength.Max : 0;
        LongestBadtide = BadtidesHappen ? values.Of(Hazard.Badtide).FullLength.Max : 0;
        SettledCycle = FindSettledCycle();
        LongRunShare = WeatherMath.LongRunShare(values);
        SettledHazardAvg = (1 - LongRunShare) * values.Of(Hazard.Drought).FullLength.Avg
            + LongRunShare * values.Of(Hazard.Badtide).FullLength.Avg;
        FirstBadtideChance = FindFirstBadtideChance();
        SafeMin = FirstBadtideCycle is { } cycle ? SafeDays(values, cycle) : null;
        (DroughtStreak, BadtideStreak) = WeatherMath.StreakLimits(values);
    }

    private bool DroughtsHappen => _values.ChanceForBadtide < 1 || _values.CyclesBeforeRandomizingBadtide > 0;
    private bool BadtidesHappen => _values.ChanceForBadtide > 0;

    public WeatherModel Model { get; }
    public IReadOnlyList<TimelineCycle> Timeline { get; }
    // Longest possible dry spell in days, and the two hazards it is picked from.
    // The early multiplier is never above 100%, so it is the full maximum.
    public double LongestDry => Math.Max(LongestDrought, LongestBadtide);
    public double LongestDrought { get; }
    public double LongestBadtide { get; }
    // Water depth (in blocks, exact) a 3x3 pool needs to outlast LongestDry, and that depth rounded up.
    public double WaterNeeded => WaterFor(LongestDry);
    public double Depth => Math.Ceiling(WaterNeeded - 1e-9);
    public Cycle FirstCycle => Model.Cycles[0];
    // Long-run average temperate and dry season, in days.
    public double SettledTemperateAvg => WeatherMath.Middle(_values.TemperateWeatherDuration);
    public double SettledHazardAvg { get; }
    // Cycle by which 9 in 10 games have all hazards at full length. Null when that is never so within the model's reach.
    public long? SettledCycle { get; }
    // Long-run share of dry seasons that are badtides.
    public double LongRunShare { get; }
    // First cycle that can have a badtide (the gate plus one, as a long, so it never wraps), its chance, and the length of the 1st badtide.
    public long? FirstBadtideCycle => BadtidesHappen ? _values.CyclesBeforeRandomizingBadtide + 1L : null;
    public double FirstBadtideChance { get; }
    public Length FirstBadtideLength => Model.LengthOf(Hazard.Badtide, 1);
    // Days before the dry season of the first cycle that can have a badtide (the minimum). Null when badtides never happen.
    public double? SafeMin { get; }
    public StreakLimit DroughtStreak { get; }
    public StreakLimit BadtideStreak { get; }

    // Takes the effective values (DifficultyRules.Effective). Keeps the last 40 results.
    public static WeatherStats For(GameModeValues effective)
    {
        lock (CacheLock)
        {
            if (Cache.TryGetValue(effective, out var cached))
            {
                return cached;
            }
        }
        var stats = new WeatherStats(effective);
        lock (CacheLock)
        {
            Remember(effective, stats);
            return Cache[effective];
        }
    }

    // Does nothing when another caller was first.
    private static void Remember(GameModeValues effective, WeatherStats stats)
    {
        if (!Cache.TryAdd(effective, stats))
        {
            return;
        }
        CacheOrder.Enqueue(effective);
        if (Cache.Count > CacheSize)
        {
            Cache.Remove(CacheOrder.Dequeue());
        }
    }

    private static double Evaporation(double n) => 0.0595 * n * n + 0.101 * n + 0.72;

    // Water depth needed to outlast a dry spell of d days: fast evaporation while the pool is shallow, then slow.
    private static double WaterFor(double d)
    {
        if (d <= 0) return 0;
        return d * FastRate <= FastBelow ? d * FastRate : FastBelow + (d - FastBelow / FastRate) * SlowRate;
    }

    // "Settled": both hazards at full length in 9 of 10 games (a hazard whose 1st one is already full needs nothing).
    // With a 100% chance droughts stop at the gate, so they never need to reach full length.
    private long? FindSettledCycle()
    {
        var full = new List<Occurrence>();
        if (_values.ChanceForBadtide < 1)
        {
            AddFirstFull(full, Hazard.Drought);
        }
        if (BadtidesHappen)
        {
            AddFirstFull(full, Hazard.Badtide);
        }
        return full.All(o => o.Hi.HasValue)
            ? full.Select(o => (long)o.Hi!.Value).Append(FirstBadtideCycle ?? 1).Max()
            : null;
    }

    private void AddFirstFull(List<Occurrence> full, Hazard hazard)
    {
        var values = _values.Of(hazard);
        if (values.StartsShorter && values.Duration.Max > 0)
        {
            full.Add(Model.When(hazard, values.EarlyCycles + 1L));
        }
    }

    private double FindFirstBadtideChance()
    {
        int gate = _values.CyclesBeforeRandomizingBadtide;
        return FirstBadtideCycle is { } cycle
            ? WeatherMath.BadtideChance(_values, cycle, gate > 0 ? Hazard.Drought : null, gate)
            : 0;
    }

    private static List<TimelineCycle> BuildTimeline(Range<int> temperate, WeatherModel model)
    {
        var timeline = new List<TimelineCycle>();
        double start = 0, startLo = 0, startHi = 0;
        foreach (var cycle in model.Cycles.TakeWhile(_ => start < Days))
        {
            var (hazardMin, hazardMax) = HazardLimits(cycle);
            double hazardStart = start + cycle.TemperateAvg;
            double hazardStartLo = startLo + temperate.Min;
            double hazardStartHi = startHi + temperate.Max;
            var entry = new TimelineCycle(cycle, start, hazardStart, hazardStart + cycle.HazardAvg,
                hazardStartLo, hazardStartHi, hazardStartLo + hazardMin, hazardStartHi + hazardMax);
            timeline.Add(entry);
            (start, startLo, startHi) = (entry.End, entry.EndLo, entry.EndHi);
        }
        return timeline;
    }

    // Shortest and longest dry season of a cycle, over the hazards that can happen in it.
    private static (double Min, double Max) HazardLimits(Cycle cycle)
    {
        var possible = new[] { cycle.Drought, cycle.Badtide }.Where(share => share.Mass > 0).ToList();
        return (possible.Select(share => share.Min).DefaultIfEmpty(double.PositiveInfinity).Min(),
            possible.Select(share => share.Max).DefaultIfEmpty(0).Max());
    }

    // Days that pass before the dry season of the first cycle that may roll a badtide (every dry
    // season before it is a drought, so the n-th cycle has the n-th drought).
    // That is the sum over up to int.MaxValue cycles. Only the first EarlyCycles droughts differ
    // in length (the early-length ramp); every later one has the same full length and is added as count * length.
    private static double SafeDays(GameModeValues values, long firstBadtideCycle)
    {
        var drought = values.Of(Hazard.Drought);
        long droughts = firstBadtideCycle - 1;
        long ramp = Math.Min(droughts, Math.Max(0, drought.EarlyCycles));
        double days = firstBadtideCycle * (double)values.TemperateWeatherDuration.Min;
        foreach (var (count, middle) in RampBlocks(ramp))
        {
            days += count * drought.LengthOf(middle).Min;
        }
        return days + (droughts - ramp) * drought.LengthOf(ramp + 1).Min;
    }

    // The ramp part is summed term by term, exactly as the mockup does, for up to 1,000,000 droughts.
    // A longer ramp is summed in 1,000,000 equal blocks of cycles, each valued at its middle cycle,
    // which is an approximation (the lengths change by well under one part in a million per block).
    private static IEnumerable<(long Count, long Middle)> RampBlocks(long ramp)
    {
        long blocks = Math.Min(ramp, RampSumLimit);
        for (long block = 0; block < blocks; block++)
        {
            long first = 1 + ramp * block / blocks;
            long count = 1 + ramp * (block + 1) / blocks - first;
            yield return (count, first + count / 2);
        }
    }
}
