using System;
using System.Collections.Generic;

namespace MasterOfDifficulty.Core;

public enum Hazard { Drought = 1, Badtide = 2 }

// Shortest, longest and average length (in days) of one drought or badtide.
public readonly record struct Length(double Min, double Max, double Avg);

// How a hazard shows up in one cycle: its probability (Mass), average and likely length range,
// and which drought or badtide of the game it is (10th, 50th and 90th percentile occurrence).
// A hazard that cannot happen in the cycle has Mass 0 and zeros everywhere else.
public sealed record HazardShare(double Mass, double Avg, double Min, double Max, int OccLo, int OccMed, int OccHi);

public sealed record Cycle(int Number, double BadtideChance, HazardShare Drought, HazardShare Badtide, double TemperateAvg, double HazardAvg);

// When the k-th drought or badtide of the game happens: the share of games that get that far
// and the cycle at the 10th, 50th and 90th percentile. Null when there is no such cycle.
public readonly record struct Occurrence(double Mass, int? Lo, int? Med, int? Hi);

// The exact distribution of the game's weather, cycle by cycle. Takes the effective values
// (see DifficultyRules.Effective). Mirrors HazardousWeatherService, Randomizer, History and Helper.
public sealed class WeatherModel
{
    private const int CycleLimit = 200;
    private const int OccurrenceLimit = 64;
    private static readonly double[] Quantiles = { 0.01, 0.1, 0.5, 0.9, 0.99 };

    private readonly GameModeValues _v;
    private readonly Dictionary<int, Length>[] _lengths = { new(), new() };
    private readonly List<(int Cycle, double P)>?[][] _occurrences =
    {
        new List<(int, double)>?[OccurrenceLimit + 1],
        new List<(int, double)>?[OccurrenceLimit + 1],
    };

    // Where a hazard sits in the per-hazard arrays.
    private static int IndexOf(Hazard h) => h == Hazard.Drought ? 0 : 1;

    public WeatherModel(GameModeValues v)
    {
        _v = v;
        var cycles = new List<Cycle>();
        Build(cycles);
        Cycles = cycles;
        Horizon = cycles.Count;
    }

    public IReadOnlyList<Cycle> Cycles { get; }

    // Number of cycles the model ran for.
    public int Horizon { get; }

    // Length of the k-th drought or badtide of the game (k starts at 1). The early-length ramp counts each hazard on its own.
    public Length LengthOf(Hazard h, int k)
    {
        var cache = _lengths[IndexOf(h)];
        if (!cache.TryGetValue(k, out var length))
        {
            length = h == Hazard.Drought
                ? WeatherMath.LenAt(_v.DroughtDuration.Min, _v.DroughtDuration.Max,
                    WeatherMath.HandicapMultiplier(k, _v.DroughtDurationHandicapMultiplier, _v.DroughtDurationHandicapCycles))
                : WeatherMath.LenAt(_v.BadtideDuration.Min, _v.BadtideDuration.Max,
                    WeatherMath.HandicapMultiplier(k, _v.BadtideDurationHandicapMultiplier, _v.BadtideDurationHandicapCycles));
            cache[k] = length;
        }
        return length;
    }

    public Occurrence When(Hazard h, int k) => When(h, (long)k);

    // Same, for counts past int range. Only the first 64 are tracked: later ones report Mass 0.
    internal Occurrence When(Hazard h, long k)
    {
        if (k < 1 || k > OccurrenceLimit)
        {
            return new Occurrence(0, null, null, null);
        }
        var list = _occurrences[IndexOf(h)][k];
        double mass = 0;
        int? lo = null, med = null, hi = null;
        if (list != null)
        {
            foreach (var (cycle, p) in list)
            {
                mass += p;
                if (lo == null && mass >= 0.1 - 1e-9) lo = cycle;
                if (med == null && mass >= 0.5 - 1e-9) med = cycle;
                if (hi == null && mass >= 0.9 - 1e-9) hi = cycle;
            }
        }
        return new Occurrence(mass, lo, med, hi);
    }

    // One way the game can have gone so far: badtides seen, the last hazard (null before the first) and its run, and the probability.
    private sealed class State
    {
        public State(int badtides, Hazard? hazard, int run, double p)
        {
            Badtides = badtides;
            Hazard = hazard;
            Run = run;
            P = p;
        }

        public int Badtides { get; }
        public Hazard? Hazard { get; }
        public int Run { get; }
        public double P { get; set; }
    }

    private void Build(List<Cycle> cycles)
    {
        var v = _v;
        double temperateAvg = ((double)v.TemperateWeatherDuration.Min + v.TemperateWeatherDuration.Max) / 2;
        int[] want =
        {
            (int)Math.Min(OccurrenceLimit, Math.Max(16L, (long)v.DroughtDurationHandicapCycles + 1)),
            (int)Math.Min(OccurrenceLimit, Math.Max(16L, (long)v.BadtideDurationHandicapCycles + 1)),
        };
        var states = new Dictionary<long, State> { [0] = new State(0, null, 0, 1) };
        double days = 0;
        int c = 0;
        while (c < CycleLimit)
        {
            c++;
            var next = new Dictionary<long, State>();
            var drought = new Dictionary<int, double>();
            var badtide = new Dictionary<int, double>();
            double badtideChance = 0;
            foreach (var x in states.Values)
            {
                double ch = WeatherMath.BadtideChance(v, c, x.Hazard, x.Run);
                if (ch < 1)
                {
                    double p = x.P * (1 - ch);
                    Add(drought, c - x.Badtides, p);
                    Put(next, x.Badtides, Hazard.Drought, x.Hazard == Hazard.Drought ? x.Run + 1 : 1, p);
                }
                if (ch > 0)
                {
                    double p = x.P * ch;
                    badtideChance += p;
                    Add(badtide, x.Badtides + 1, p);
                    Put(next, x.Badtides + 1, Hazard.Badtide, x.Hazard == Hazard.Badtide ? x.Run + 1 : 1, p);
                }
            }
            states = new Dictionary<long, State>();
            foreach (var entry in next)
            {
                if (entry.Value.P > 1e-10) states[entry.Key] = entry.Value;
            }
            Record(Hazard.Drought, drought, c);
            Record(Hazard.Badtide, badtide, c);
            var dr = Summary(Hazard.Drought, drought);
            var bd = Summary(Hazard.Badtide, badtide);
            double hazardAvg = (dr.Mass > 0 ? dr.Mass * dr.Avg : 0) + (bd.Mass > 0 ? bd.Mass * bd.Avg : 0);
            cycles.Add(new Cycle(c, badtideChance, dr, bd, temperateAvg, hazardAvg));
            days += temperateAvg + hazardAvg;
            if (days < WeatherStats.Days)
            {
                continue;
            }
            // Stop once each hazard that still happens has reached the occurrences the charts and notes need.
            if (Done(Hazard.Drought, dr.Mass) && Done(Hazard.Badtide, bd.Mass))
            {
                break;
            }
        }

        bool Done(Hazard hazard, double mass)
        {
            var list = _occurrences[IndexOf(hazard)][want[IndexOf(hazard)]];
            if (list != null)
            {
                double total = 0;
                foreach (var (_, p) in list) total += p;
                if (total >= 0.995) return true;
            }
            return c > v.CyclesBeforeRandomizingBadtide && mass == 0; // that hazard no longer happens
        }
    }

    private static void Add(Dictionary<int, double> map, int key, double p) =>
        map[key] = (map.TryGetValue(key, out var existing) ? existing : 0) + p;

    private static void Put(Dictionary<long, State> map, int badtides, Hazard hazard, int run, double p)
    {
        long key = ((long)badtides * 3 + (int)hazard) * 1024 + run;
        if (map.TryGetValue(key, out var existing))
        {
            existing.P += p;
        }
        else
        {
            map[key] = new State(badtides, hazard, run, p);
        }
    }

    private void Record(Hazard hazard, Dictionary<int, double> map, int cycle)
    {
        foreach (var (k, p) in map)
        {
            if (k <= OccurrenceLimit)
            {
                (_occurrences[IndexOf(hazard)][k] ??= new List<(int, double)>()).Add((cycle, p));
            }
        }
    }

    private HazardShare Summary(Hazard hazard, Dictionary<int, double> map)
    {
        double mass = 0, avg = 0;
        foreach (var (k, p) in map)
        {
            mass += p;
            avg += p * LengthOf(hazard, k).Avg;
        }
        if (mass < 1e-12)
        {
            return new HazardShare(0, 0, 0, 0, 0, 0, 0);
        }
        var keys = new List<int>(map.Keys);
        keys.Sort();
        var q = new int?[Quantiles.Length];
        double cum = 0;
        foreach (var k in keys)
        {
            cum += map[k] / mass;
            for (int i = 0; i < Quantiles.Length; i++)
            {
                if (q[i] == null && cum >= Quantiles[i] - 1e-9) q[i] = k;
            }
        }
        int Pick(int i) => q[i] ?? keys[keys.Count - 1];
        // Lengths never shrink with k, so the 1st and 99th percentile occurrences bound the likely lengths.
        return new HazardShare(mass, avg / mass,
            LengthOf(hazard, Pick(0)).Min, LengthOf(hazard, Pick(4)).Max,
            Pick(1), Pick(2), Pick(3));
    }
}

// The mockup's number crunching for one hazard, with float rounding where the game uses float.
internal static class WeatherMath
{
    private static readonly double Low = F(0.025);
    private static readonly double Half = F(0.05);

    // Math.fround
    internal static double F(double x) => (float)x;

    // Halves go up, as JavaScript's Math.round does; for x >= 0 that is also Math.Round(x, AwayFromZero)
    internal static double Round(double x) => Math.Floor(x + 0.5);

    // Share of full length for the k-th hazard: Lerp(early, 1, (k-1)/cycles), full from the (cycles+1)-th.
    internal static double HandicapMultiplier(double k, float multiplier, int cycles)
    {
        if (!(cycles > 0))
        {
            return 1;
        }
        double m = F(multiplier);
        return F(m + (1 - m) * Math.Min(1, Math.Max(0, (k - 1) / cycles)));
    }

    // Length of one drought or badtide at multiplier m: a uniform float in [m*min, m*max], rounded, at least 1 if min > 0.
    internal static Length LenAt(int min, int max, double m)
    {
        double a = F(m * min), b = F(m * max);
        double Clamp(double v) => min > 0 ? Math.Max(1, v) : v;
        // integral of round(t) from 0 to x
        double G(double x)
        {
            double n = Round(x);
            return n < 1 ? 0 : n * (n - 1) / 2 + n * (x - n + 0.5);
        }
        double avg = Clamp(Round(a));
        if (b - a > 1e-9)
        {
            avg = (G(b) - G(a) + (min > 0 && a < 0.5 ? Math.Min(b, 0.5) - a : 0)) / (b - a);
        }
        return new Length(Clamp(Round(a)), Clamp(Round(b)), avg);
    }

    // HazardousWeatherRandomizer: chance that cycle c is a badtide, given the run so far
    // (hazard = the last one, null before the first; run = how many of that hazard in a row).
    // The cycle is a double so a gate of int.MaxValue can be passed a larger cycle number.
    internal static double BadtideChance(GameModeValues s, double cycle, Hazard? hazard, int run)
    {
        if (cycle <= s.CyclesBeforeRandomizingBadtide)
        {
            return 0;
        }
        double baseChance = F(s.ChanceForBadtide);
        if (run <= 0)
        {
            return baseChance;
        }
        bool bad = hazard == Hazard.Badtide;
        double n = bad ? baseChance : F(1 - baseChance);
        double q = F(Math.Pow(n, run + 1.0));
        if (q < Low) n = 0;
        else if (q < Half) n = F(n * 0.5);
        double ch = bad ? n : F(1 - n);
        return Math.Abs(ch - 1) < 1e-6 ? 1 : ch; // CheckProbability treats about 1 as certain
    }

    // Run length at which another of the same hazard is halved / ruled out, once badtides are possible.
    internal static (StreakLimit Drought, StreakLimit Badtide) StreakLimits(GameModeValues s)
    {
        double baseChance = F(s.ChanceForBadtide);
        return (Limit(F(1 - baseChance)), Limit(baseChance));

        static StreakLimit Limit(double n)
        {
            if (n <= 0) return new StreakLimit(true, false, null, null);
            if (n >= 1) return new StreakLimit(false, true, null, null);
            int? half = null;
            for (int k = 1; k < 1_000_000; k++)
            {
                double q = F(Math.Pow(n, k + 1.0));
                if (half == null && q < Half) half = k;
                if (q < Low) return new StreakLimit(false, false, half, k);
            }
            return new StreakLimit(false, true, null, null);
        }
    }

    // Long-run share of dry seasons that are badtides: runs of each hazard alternate,
    // so share = E[badtide run] / (E[drought run] + E[badtide run]). Each run sum stops after 1e6 terms.
    internal static double LongRunShare(GameModeValues s)
    {
        double p = s.ChanceForBadtide;
        if (p <= 0) return 0;
        if (p >= 1) return 1;
        double d = ExpectedRun(s, Hazard.Drought), b = ExpectedRun(s, Hazard.Badtide);
        return b / (d + b);

        static double ExpectedRun(GameModeValues s, Hazard hazard)
        {
            double e = 0, pr = 1;
            for (int k = 1; k < 1_000_000 && pr > 1e-12; k++)
            {
                e += pr;
                double ch = BadtideChance(s, double.PositiveInfinity, hazard, k);
                pr *= hazard == Hazard.Badtide ? ch : 1 - ch;
            }
            return e;
        }
    }
}
