using System;

namespace MasterOfDifficulty.Core;

// The mockup's number crunching for one hazard, with float rounding where the game uses float.
internal static class WeatherMath
{
    private static readonly double Low = F(0.025);
    private static readonly double Half = F(0.05);

    // Math.fround
    internal static double F(double x) => (float)x;

    // Halves go up, as JavaScript's Math.round does; for x >= 0 that is also Math.Round(x, AwayFromZero)
    internal static double Round(double x) => Math.Floor(x + 0.5);

    internal static double Middle(Range<int> range) => ((double)range.Min + range.Max) / 2;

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
        double same = AfterRun(bad ? baseChance : F(1 - baseChance), run);
        double chance = bad ? same : F(1 - same);
        return Math.Abs(chance - 1) < 1e-6 ? 1 : chance; // CheckProbability treats about 1 as certain
    }

    // Chance of one more of a hazard after a run of it: halved, then ruled out, as the run gets unlikely.
    private static double AfterRun(double chance, int run)
    {
        double unlikely = RunChance(chance, run);
        return unlikely switch
        {
            _ when unlikely < Low => 0,
            _ when unlikely < Half => F(chance * 0.5),
            _ => chance,
        };
    }

    private static double RunChance(double chance, int run) => F(Math.Pow(chance, run + 1.0));

    // Run length at which another of the same hazard is halved / ruled out, once badtides are possible.
    internal static (StreakLimit Drought, StreakLimit Badtide) StreakLimits(GameModeValues s)
    {
        double baseChance = F(s.ChanceForBadtide);
        return (LimitOf(F(1 - baseChance)), LimitOf(baseChance));
    }

    private static StreakLimit LimitOf(double chance) => chance switch
    {
        <= 0 => new StreakLimit(true, false, null, null),
        >= 1 => new StreakLimit(false, true, null, null),
        _ => FirstRunBelow(chance, Low) is { } stop
            ? new StreakLimit(false, false, FirstRunBelow(chance, Half), stop)
            : new StreakLimit(false, true, null, null),
    };

    // Null when even a run of a million is likelier than the limit.
    private static int? FirstRunBelow(double chance, double limit)
    {
        for (int run = 1; run < 1_000_000; run++)
        {
            if (RunChance(chance, run) < limit)
            {
                return run;
            }
        }
        return null;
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
