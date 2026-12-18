using System;
using System.Collections.Generic;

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

    private WeatherStats(GameModeValues s)
    {
        var d = s.DroughtDuration;
        var b = s.BadtideDuration;
        int gate = s.CyclesBeforeRandomizingBadtide;
        double p = s.ChanceForBadtide;
        var model = new WeatherModel(s);
        var droughtFull = WeatherMath.LenAt(d.Min, d.Max, 1);
        var badtideFull = WeatherMath.LenAt(b.Min, b.Max, 1);

        // Longest possible dry spell (the early multiplier is never above 100%, so it is the full maximum).
        bool droughtCan = p < 1 || gate > 0;
        bool badtideCan = p > 0;
        LongestDrought = droughtCan ? droughtFull.Max : 0;
        LongestBadtide = badtideCan ? badtideFull.Max : 0;
        LongestDry = Math.Max(LongestDrought, LongestBadtide);
        WaterNeeded = WaterFor(LongestDry);
        Depth = Math.Ceiling(WaterNeeded - 1e-9);

        // "Settled": both hazards at full length in 9 of 10 games (a hazard whose 1st one is already full needs nothing).
        // With a 100% chance droughts stop at the gate, so they never need to reach full length.
        Occurrence? fullDrought = p < 1 && d.Max > 0 && Ramps(s.DroughtDurationHandicapMultiplier, s.DroughtDurationHandicapCycles)
            ? model.When(Hazard.Drought, (long)s.DroughtDurationHandicapCycles + 1) : null;
        Occurrence? fullBadtide = badtideCan && b.Max > 0 && Ramps(s.BadtideDurationHandicapMultiplier, s.BadtideDurationHandicapCycles)
            ? model.When(Hazard.Badtide, (long)s.BadtideDurationHandicapCycles + 1) : null;
        SettledCycle = SettledCycleOf(badtideCan ? gate + 1L : 1, fullDrought, fullBadtide);

        LongRunShare = WeatherMath.LongRunShare(s);
        SettledTemperateAvg = ((double)s.TemperateWeatherDuration.Min + s.TemperateWeatherDuration.Max) / 2;
        SettledHazardAvg = (1 - LongRunShare) * droughtFull.Avg + LongRunShare * badtideFull.Avg;
        FirstCycle = model.Cycles[0];
        Timeline = BuildTimeline(s, model);
        Model = model;

        long? firstBadtide = badtideCan ? gate + 1L : null;
        FirstBadtideCycle = firstBadtide.HasValue ? Saturate(firstBadtide.Value) : null;
        FirstBadtideChance = firstBadtide.HasValue
            ? WeatherMath.BadtideChance(s, firstBadtide.Value, gate > 0 ? 1 : 0, gate)
            : 0;
        FirstBadtideLength = model.LengthOf(Hazard.Badtide, 1);
        (SafeMin, SafeAvg) = SafeDays(s, firstBadtide);
        (DroughtStreak, BadtideStreak) = WeatherMath.StreakLimits(s);
    }

    public WeatherModel Model { get; }
    public IReadOnlyList<TimelineCycle> Timeline { get; }
    // Longest possible dry spell in days, and the two hazards it is picked from.
    public double LongestDry { get; }
    public double LongestDrought { get; }
    public double LongestBadtide { get; }
    // Water depth (in blocks, exact) a 3x3 pool needs to outlast LongestDry, and that depth rounded up.
    public double WaterNeeded { get; }
    public double Depth { get; }
    public Cycle FirstCycle { get; }
    // Long-run average temperate and dry season, in days.
    public double SettledTemperateAvg { get; }
    public double SettledHazardAvg { get; }
    // Cycle by which 9 in 10 games have all hazards at full length. Null when that is never so within the model's reach.
    // Saturates at int.MaxValue.
    public int? SettledCycle { get; }
    // Long-run share of dry seasons that are badtides.
    public double LongRunShare { get; }
    // First cycle that can have a badtide (saturates at int.MaxValue), its chance, and the length of the 1st badtide.
    public int? FirstBadtideCycle { get; }
    public double FirstBadtideChance { get; }
    public Length FirstBadtideLength { get; }
    // Days before the dry season of the first cycle that can have a badtide (minimum and average). Null when badtides never happen.
    public double? SafeMin { get; }
    public double? SafeAvg { get; }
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
            if (!Cache.ContainsKey(effective))
            {
                while (Cache.Count >= CacheSize)
                {
                    Cache.Remove(CacheOrder.Dequeue());
                }
                Cache[effective] = stats;
                CacheOrder.Enqueue(effective);
            }
            return Cache[effective];
        }
    }

    private static double Evaporation(double n) => 0.0595 * n * n + 0.101 * n + 0.72;

    // Water depth needed to outlast a dry spell of d days: fast evaporation while the pool is shallow, then slow.
    private static double WaterFor(double d)
    {
        if (d <= 0) return 0;
        return d * FastRate <= FastBelow ? d * FastRate : FastBelow + (d - FastBelow / FastRate) * SlowRate;
    }

    private static bool Ramps(float multiplier, int cycles) => cycles > 0 && multiplier < 1;

    private static int Saturate(long value) => value > int.MaxValue ? int.MaxValue : (int)value;

    private static int? SettledCycleOf(long gateCycle, Occurrence? drought, Occurrence? badtide)
    {
        long result = gateCycle;
        foreach (var o in new[] { drought, badtide })
        {
            if (o is null) continue;
            if (o.Value.Hi is null) return null;
            result = Math.Max(result, o.Value.Hi.Value);
        }
        return Saturate(result);
    }

    private static List<TimelineCycle> BuildTimeline(GameModeValues s, WeatherModel model)
    {
        var timeline = new List<TimelineCycle>();
        var t = s.TemperateWeatherDuration;
        double a = 0, lo = 0, hi = 0;
        foreach (var cycle in model.Cycles)
        {
            if (a >= Days)
            {
                break;
            }
            double hazardMin = Math.Min(
                cycle.Drought.Mass > 0 ? cycle.Drought.Min : double.PositiveInfinity,
                cycle.Badtide.Mass > 0 ? cycle.Badtide.Min : double.PositiveInfinity);
            double hazardMax = Math.Max(
                cycle.Drought.Mass > 0 ? cycle.Drought.Max : 0,
                cycle.Badtide.Mass > 0 ? cycle.Badtide.Max : 0);
            double hazardStartLo = lo + t.Min;
            double hazardStartHi = hi + t.Max;
            double end = a + cycle.TemperateAvg + cycle.HazardAvg;
            var entry = new TimelineCycle(cycle, a, a + cycle.TemperateAvg, end, hazardStartLo, hazardStartHi,
                hazardStartLo + hazardMin, hazardStartHi + hazardMax);
            timeline.Add(entry);
            a = entry.End;
            lo = entry.EndLo;
            hi = entry.EndHi;
        }
        return timeline;
    }

    // Days that pass before the dry season of the first cycle that may roll a badtide (every dry
    // season before it is a drought, so the n-th cycle has the n-th drought).
    // That is the sum over up to int.MaxValue cycles. Only the first DroughtDurationHandicapCycles droughts differ
    // in length (the early-length ramp); every later one has the same full length and is added as count * length.
    // The ramp part is summed term by term, exactly as the mockup does, for up to 1,000,000 droughts.
    // A longer ramp is summed in 1,000,000 equal blocks of cycles, each valued at its middle cycle,
    // which is an approximation (the lengths change by well under one part in a million per block).
    private static (double? Min, double? Avg) SafeDays(GameModeValues s, long? firstBadtideCycle)
    {
        if (firstBadtideCycle is null)
        {
            return (null, null);
        }
        long fc = firstBadtideCycle.Value;
        var t = s.TemperateWeatherDuration;
        var d = s.DroughtDuration;
        double lo = fc * (double)t.Min;
        double avg = fc * (((double)t.Min + t.Max) / 2);
        long droughts = fc - 1;
        long ramp = s.DroughtDurationHandicapCycles > 0 ? Math.Min(droughts, s.DroughtDurationHandicapCycles) : 0;

        Length LengthAt(long cycle) => WeatherMath.LenAt(d.Min, d.Max,
            WeatherMath.HandicapMultiplier(cycle, s.DroughtDurationHandicapMultiplier, s.DroughtDurationHandicapCycles));

        if (ramp <= RampSumLimit)
        {
            for (long c = 1; c <= ramp; c++)
            {
                var length = LengthAt(c);
                lo += length.Min;
                avg += length.Avg;
            }
        }
        else
        {
            for (long block = 0; block < RampSumLimit; block++)
            {
                long first = 1 + ramp * block / RampSumLimit;
                long next = 1 + ramp * (block + 1) / RampSumLimit;
                long count = next - first;
                if (count == 0) continue;
                var length = LengthAt(first + count / 2);
                lo += count * length.Min;
                avg += count * length.Avg;
            }
        }

        long tail = droughts - ramp;
        if (tail > 0)
        {
            var full = LengthAt(ramp + 1);
            lo += tail * full.Min;
            avg += tail * full.Avg;
        }
        return (lo, avg);
    }
}
