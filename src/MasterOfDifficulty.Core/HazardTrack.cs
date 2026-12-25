using System;
using System.Collections.Generic;
using System.Linq;

namespace MasterOfDifficulty.Core;

// What WeatherModel knows about one hazard: its lengths, and in which cycles its 1st, 2nd, ... can happen.
internal sealed class HazardTrack
{
    private const int OccurrenceLimit = 64;
    // Allows for rounding when probabilities that add up to a share are compared with it.
    private const double Slack = 1e-9;

    private readonly HazardValues _values;
    private readonly Dictionary<int, Length> _lengths = new();
    // By occurrence, then the cycles it can happen in with their probabilities.
    private readonly List<(int Cycle, double P)>[] _occurrences =
        Enumerable.Range(0, OccurrenceLimit + 1).Select(_ => new List<(int, double)>()).ToArray();

    public HazardTrack(HazardValues values) => _values = values;

    public Length LengthOf(int k)
    {
        if (!_lengths.TryGetValue(k, out var length))
        {
            length = _values.LengthOf(k);
            _lengths[k] = length;
        }
        return length;
    }

    // chances: for each occurrence, the probability that it happens in this cycle.
    public void Record(int cycle, Dictionary<int, double> chances)
    {
        foreach (var (k, p) in chances.Where(c => c.Key <= OccurrenceLimit))
        {
            _occurrences[k].Add((cycle, p));
        }
    }

    // Only the first 64 are tracked: later ones report Mass 0.
    public Occurrence When(long k)
    {
        if (k is < 1 or > OccurrenceLimit)
        {
            return new Occurrence(0, null, null, null);
        }
        var cycles = _occurrences[k];
        return new Occurrence(cycles.Sum(c => c.P), CycleAt(cycles, 0.1), CycleAt(cycles, 0.5), CycleAt(cycles, 0.9));
    }

    // The cycle by which this share of all games has had it.
    private static int? CycleAt(List<(int Cycle, double P)> cycles, double share)
    {
        double sum = 0;
        foreach (var (cycle, p) in cycles)
        {
            sum += p;
            if (sum >= share - Slack)
            {
                return cycle;
            }
        }
        return null;
    }

    // True when nearly every game has reached the last occurrence that the charts and notes need.
    public bool IsComplete()
    {
        var needed = Math.Min(OccurrenceLimit, Math.Max(16L, _values.EarlyCycles + 1L));
        return _occurrences[needed].Sum(c => c.P) >= 0.995;
    }

    public HazardShare ShareOf(Dictionary<int, double> chances)
    {
        double mass = 0, avg = 0;
        foreach (var (k, p) in chances)
        {
            mass += p;
            avg += p * LengthOf(k).Avg;
        }
        if (mass < 1e-12)
        {
            return new HazardShare(0, 0, 0, 0, 0, 0, 0);
        }
        var sorted = chances.OrderBy(c => c.Key).ToList();
        int At(double share) => OccurrenceAt(sorted, mass, share);
        // Lengths never shrink with k, so the 1st and 99th percentile occurrences bound the likely lengths.
        return new HazardShare(mass, avg / mass, LengthOf(At(0.01)).Min, LengthOf(At(0.99)).Max, At(0.1), At(0.5), At(0.9));
    }

    private static int OccurrenceAt(List<KeyValuePair<int, double>> sorted, double mass, double share)
    {
        double sum = 0;
        foreach (var (k, p) in sorted)
        {
            sum += p / mass;
            if (sum >= share - Slack)
            {
                return k;
            }
        }
        return sorted[^1].Key;
    }
}
