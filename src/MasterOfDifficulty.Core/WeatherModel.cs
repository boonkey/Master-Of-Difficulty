using System.Collections.Generic;
using System.Linq;

namespace MasterOfDifficulty.Core;

public enum Hazard { Drought = 1, Badtide = 2 }

// Shortest, longest and average length (in days) of one drought or badtide.
public readonly record struct Length(double Min, double Max, double Avg);

// How a hazard shows up in one cycle: its probability (Mass), average and likely length range,
// and which drought or badtide of the game it is (10th, 50th and 90th percentile occurrence).
// A hazard that cannot happen in the cycle has Mass 0 and zeros everywhere else.
public sealed record HazardShare(double Mass, double Avg, double Min, double Max, int OccLo, int OccMed, int OccHi);

public sealed record Cycle(int Number, double BadtideChance, HazardShare Drought, HazardShare Badtide, double TemperateAvg, double HazardAvg)
{
    // The hazards that can happen in it, the drought first.
    internal IEnumerable<(Hazard Hazard, HazardShare Share)> Possible() =>
        new[] { (Hazard: Hazard.Drought, Share: Drought), (Hazard: Hazard.Badtide, Share: Badtide) }
            .Where(hazard => hazard.Share.Mass > 0);
}

// When the k-th drought or badtide of the game happens: the share of games that get that far
// and the cycle at the 10th, 50th and 90th percentile. Null when there is no such cycle.
public readonly record struct Occurrence(double Mass, int? Lo, int? Med, int? Hi);

// The exact distribution of the game's weather, cycle by cycle. Takes the effective values
// (see DifficultyRules.Effective). Mirrors HazardousWeatherService, Randomizer, History and Helper.
public sealed class WeatherModel
{
    private const int CycleLimit = 200;
    // Ways the game can have gone that are less likely than this are dropped.
    private const double Negligible = 1e-10;

    private readonly GameModeValues _values;
    private readonly HazardTrack _drought;
    private readonly HazardTrack _badtide;

    public WeatherModel(GameModeValues values)
    {
        _values = values;
        _drought = new HazardTrack(values.Of(Hazard.Drought));
        _badtide = new HazardTrack(values.Of(Hazard.Badtide));
        Cycles = Build();
    }

    public IReadOnlyList<Cycle> Cycles { get; }

    // Number of cycles the model ran for.
    public int Horizon => Cycles.Count;

    // Length of the k-th drought or badtide of the game (k starts at 1). The early-length ramp counts each hazard on its own.
    public Length LengthOf(Hazard h, int k) => TrackOf(h).LengthOf(k);

    public Occurrence When(Hazard h, long k) => TrackOf(h).When(k);

    private HazardTrack TrackOf(Hazard h) => h == Hazard.Drought ? _drought : _badtide;

    private List<Cycle> Build()
    {
        var cycles = new List<Cycle>();
        var pasts = new Dictionary<Past, double> { [new Past(0, default, 0)] = 1 };
        double days = 0;
        while (cycles.Count < CycleLimit && !IsEnough(cycles, days))
        {
            var odds = OddsOf(cycles.Count + 1, pasts);
            var cycle = Describe(odds);
            cycles.Add(cycle);
            days += cycle.TemperateAvg + cycle.HazardAvg;
            pasts = odds.Pasts.Where(past => past.Value > Negligible).ToDictionary(past => past.Key, past => past.Value);
        }
        return cycles;
    }

    // One way the game can have gone so far: badtides seen, the last hazard (default before the first) and its run.
    // Not nullable: this is a dictionary key, and comparing a nullable enum allocates.
    private readonly record struct Past(int Badtides, Hazard Last, int Run)
    {
        public Past Then(Hazard hazard) =>
            new(Badtides + (hazard == Hazard.Badtide ? 1 : 0), hazard, hazard == Last ? Run + 1 : 1);
    }

    // The probabilities in one cycle: of every past that ends with it, and of it having the k-th drought or badtide.
    private sealed class Odds
    {
        public Odds(int cycle) => Cycle = cycle;

        public int Cycle { get; }
        public double BadtideChance { get; private set; }
        public Dictionary<Past, double> Pasts { get; } = new();
        public Dictionary<int, double> Droughts { get; } = new();
        public Dictionary<int, double> Badtides { get; } = new();

        public void AddDrought(Past past, double p)
        {
            var next = past.Then(Hazard.Drought);
            Add(Pasts, next, p);
            Add(Droughts, Cycle - next.Badtides, p);
        }

        public void AddBadtide(Past past, double p)
        {
            var next = past.Then(Hazard.Badtide);
            Add(Pasts, next, p);
            Add(Badtides, next.Badtides, p);
            BadtideChance += p;
        }

        private static void Add<T>(Dictionary<T, double> map, T key, double p) where T : notnull =>
            map[key] = map.GetValueOrDefault(key) + p;
    }

    private Odds OddsOf(int cycle, Dictionary<Past, double> pasts)
    {
        var odds = new Odds(cycle);
        foreach (var (past, p) in pasts)
        {
            double badtide = WeatherMath.BadtideChance(_values, cycle, past.Last, past.Run);
            if (badtide < 1)
            {
                odds.AddDrought(past, p * (1 - badtide));
            }
            if (badtide > 0)
            {
                odds.AddBadtide(past, p * badtide);
            }
        }
        return odds;
    }

    private Cycle Describe(Odds odds)
    {
        _drought.Record(odds.Cycle, odds.Droughts);
        _badtide.Record(odds.Cycle, odds.Badtides);
        var drought = _drought.ShareOf(odds.Droughts);
        var badtide = _badtide.ShareOf(odds.Badtides);
        return new Cycle(odds.Cycle, odds.BadtideChance, drought, badtide,
            WeatherMath.Middle(_values.TemperateWeatherDuration), drought.Mass * drought.Avg + badtide.Mass * badtide.Avg);
    }

    // The timeline is covered, and each hazard that still happens has reached the occurrences the charts and notes need.
    private bool IsEnough(List<Cycle> cycles, double days) =>
        days >= WeatherStats.Days
        && (_drought.IsComplete() || IsOver(cycles[^1], cycles[^1].Drought))
        && (_badtide.IsComplete() || IsOver(cycles[^1], cycles[^1].Badtide));

    // That hazard no longer happens.
    private bool IsOver(Cycle last, HazardShare hazard) =>
        last.Number > _values.CyclesBeforeRandomizingBadtide && hazard.Mass == 0;
}
