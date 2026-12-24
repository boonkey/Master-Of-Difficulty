using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MasterOfDifficulty.Core;

// What a dry season can be, as the "Reading the timeline" table shows it: "60% · 4–8 d (2nd–3rd drought)".
public sealed record HazardText(Hazard Hazard, string Text);

// One row of the "Reading the timeline" table. A cycle without a dry season has the sentence in DryFrom
// and empty DryDays and Hazards.
public sealed record HelpRow(string Cycle, string From, string Days, string DryFrom, string DryDays, IReadOnlyList<HazardText> Hazards);

// Every generated sentence the screen shows about weather and water, as in the mockup (plain text, no markup).
// Numbers use the invariant culture and print as plain digits like JavaScript does, in every language.
public sealed class WeatherTexts
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // The text keys that come once per hazard. Whole sentences, because the word order and form differ by language.
    private sealed record HazardKeys(string Ordinal, string One, string Range, string ChartHeading, string TimelineTip,
        string Longest, string LongestOfBoth, string Halved, string AlwaysAfterOne, string AlwaysAfterMany,
        string EarlyLengths, string EarlyLengthsHere);

    private static readonly HazardKeys DroughtKeys = new("Ordinal.Drought", "Occurrence.Drought", "Occurrence.DroughtRange",
        "Chart.DroughtHeading", "Timeline.DryTipDrought", "Tile.LongestDrought", "Tile.LongestDroughtBoth",
        "Streak.HalvedDrought", "Streak.AlwaysAfterDrought", "Streak.AlwaysAfterDroughts",
        "EarlyLengths.Drought", "EarlyLengths.DroughtHere");

    private static readonly HazardKeys BadtideKeys = new("Ordinal.Badtide", "Occurrence.Badtide", "Occurrence.BadtideRange",
        "Chart.BadtideHeading", "Timeline.DryTipBadtide", "Tile.LongestBadtide", "Tile.LongestBadtideBoth",
        "Streak.HalvedBadtide", "Streak.AlwaysAfterBadtide", "Streak.AlwaysAfterBadtides",
        "EarlyLengths.Badtide", "EarlyLengths.BadtideHere");

    private readonly Texts _texts;

    public WeatherTexts(Texts texts) => _texts = texts;

    private static HazardKeys KeysOf(Hazard h) => h == Hazard.Drought ? DroughtKeys : BadtideKeys;

    // A whole or decimal number in plain digits: no exponent, no group separators (JavaScript below 1e21).
    private static string Plain(double d)
    {
        // Also for -0, which would print its sign.
        if (d == 0)
        {
            return "0";
        }
        var text = d.ToString("R", Inv);
        int e = text.IndexOf('E');
        return e < 0 ? text : MovePoint(text.Substring(0, e), int.Parse(text.Substring(e + 1), NumberStyles.AllowLeadingSign, Inv));
    }

    // "-1.25" with places 3 is "-1250"; with places -3 it is "-0.00125".
    private static string MovePoint(string number, int places)
    {
        string sign = number.StartsWith("-", StringComparison.Ordinal) ? "-" : "";
        var parts = number.TrimStart('-').Split('.');
        var digits = string.Concat(parts);
        int point = parts[0].Length + places;
        return sign + point switch
        {
            _ when point >= digits.Length => digits.PadRight(point, '0'),
            <= 0 => "0." + new string('0', -point) + digits,
            _ => digits.Insert(point, "."),
        };
    }

    // A day count rounded to one decimal; whole numbers have no ".0".
    public static string Number(double n) => Plain(Shown(n));

    // The number as Number prints it, to pick the plural form that goes with it.
    private static double Shown(double n) => WeatherMath.Round(n * 10) / 10;

    // "5" or "5–9".
    public static string Range(Length l) => l.Min == l.Max ? Plain(l.Min) : Plain(l.Min) + "–" + Plain(l.Max);

    public string Percent(double share) => _texts.T("Format.Percent", Plain(WeatherMath.Round(share * 100)));

    // "5–9 d"
    public string ShortDays(string range) => _texts.T("Format.ShortDays", range);

    // "9th": which drought or badtide of the game. The word differs by hazard in some languages.
    public string Ordinal(Hazard h, int n) => _texts.Ordinal(KeysOf(h).Ordinal, n);

    public string Blocks(double depth) => _texts.Plural("Tile.Blocks", depth, Plain(depth));

    // The words shown after a big number.
    public string BlocksUnit(double depth) => _texts.Plural("Unit.Blocks", depth);

    public string DaysUnit(double days) => _texts.Plural("Unit.Days", Shown(days));

    public string Wet(double days) => _texts.T("Tile.Wet", Number(days));

    public string Dry(double days) => _texts.T("Tile.Dry", Number(days));

    // "Dry season: 60% drought, 40% badtide"
    public string DryTip(double badtideShare) => _texts.T("Tile.DryTip", HazardMix(badtideShare));

    // "Longest drought: 9 days (badtide 8)."
    public string LongestDry(WeatherStats s)
    {
        if (s.LongestDry == 0)
        {
            return _texts.T("Tile.NoDry");
        }
        var keys = KeysOf(s.LongestDrought >= s.LongestBadtide ? Hazard.Drought : Hazard.Badtide);
        double other = Math.Min(s.LongestDrought, s.LongestBadtide);
        return other != 0
            ? _texts.Plural(keys.LongestOfBoth, s.LongestDry, Plain(s.LongestDry), Plain(other))
            : _texts.Plural(keys.Longest, s.LongestDry, Plain(s.LongestDry));
    }

    public string DepthCompared(WeatherStats s, WeatherStats b, string baselineName) =>
        s.Depth == b.Depth ? Same(baselineName) : _texts.T("Compare.Value", baselineName, Blocks(b.Depth));

    private string Same(string name) => _texts.T("Compare.Same", name);

    // Title of the later-cycles tile.
    public string SettledTitle(WeatherStats s) =>
        s.SettledCycle is > 0
            ? _texts.T("Tile.CycleOnward", s.SettledCycle.Value.ToString(Inv))
            : _texts.T("Tile.LaterCycles");

    public string SettledTip(WeatherStats s) =>
        s.SettledCycle is > 0
            ? _texts.T("Tile.LaterTipCycle", s.SettledCycle.Value.ToString(Inv))
            : _texts.T("Tile.LaterTip");

    // What a dry season is: "drought", "badtide" or "60% drought, 40% badtide".
    public string HazardMix(double badtideShare) => badtideShare switch
    {
        >= 1 - 1e-9 => _texts.T("Mix.Badtide"),
        <= 1e-9 => _texts.T("Mix.Drought"),
        _ => _texts.T("Mix.Both", Percent(1 - badtideShare), Percent(badtideShare)),
    };

    // "15 wet | 2.6 dry", or "15 wet" when there is no dry season.
    public string CycleSplit(double wet, double dry) => Wet(wet) + (dry > 0 ? " | " + Dry(dry) : "");

    // ("77", "days"), or ("Never", "") when badtides never happen.
    public (string Number, string Unit) SafeDaysValue(WeatherStats s) =>
        s.SafeMin is { } days ? (Plain(days), DaysUnit(days)) : (_texts.T("Tile.Never"), "");

    public string CycleCompared(double wet, double dry, double baseWet, double baseDry, string baselineName)
    {
        string w = Number(wet), d = Number(dry), bw = Number(baseWet), bd = Number(baseDry);
        return bw == w && bd == d ? Same(baselineName) : _texts.T("Compare.Cycle", baselineName, bw, bd);
    }

    // "First one 4–8 days. 40% chance in cycle 5." Empty when badtides never happen (the tile shows no line then).
    public string SafeDaysDetail(WeatherStats s)
    {
        if (s.FirstBadtideCycle is not { } cycle)
        {
            return "";
        }
        var length = s.FirstBadtideLength;
        return _texts.PluralRange("Tile.FirstBadtide", length.Min, length.Max, Range(length), Percent(s.FirstBadtideChance), cycle.ToString(Inv));
    }

    public string SafeDaysCompared(WeatherStats s, WeatherStats b, string baselineName)
    {
        if (s.SafeMin == b.SafeMin)
        {
            return Same(baselineName);
        }
        return b.SafeMin is { } days
            ? _texts.Plural("Compare.SafeDays", Shown(days), baselineName, Plain(days))
            : _texts.T("Compare.Never", baselineName);
    }

    private static string Day(double x) => Plain(WeatherMath.Round(x) + 1);

    public string TemperateTip(TimelineCycle c) =>
        _texts.Plural("Timeline.TemperateTip", Shown(c.Cycle.TemperateAvg),
            c.Cycle.Number.ToString(Inv), Number(c.Cycle.TemperateAvg), Day(c.Start));

    public string HazardTip(TimelineCycle c)
    {
        var season = _texts.Plural("Timeline.DryTip", Shown(c.Cycle.HazardAvg),
            c.Cycle.Number.ToString(Inv), Number(c.Cycle.HazardAvg), Day(c.HazardStart));
        return Possible(c.Cycle).Aggregate(season, (text, hazard) => _texts.T("Format.List", text, HazardTip(hazard.Hazard, hazard.Share)));
    }

    private string HazardTip(Hazard h, HazardShare share) =>
        _texts.PluralRange(KeysOf(h).TimelineTip, share.Min, share.Max, Percent(share.Mass), Range(Span(share)), Occurrences(share, h));

    // The hazards that can happen in a cycle, the drought first.
    private static IEnumerable<(Hazard Hazard, HazardShare Share)> Possible(Cycle cycle) =>
        new[] { (Hazard.Drought, cycle.Drought), (Hazard.Badtide, cycle.Badtide) }.Where(hazard => hazard.Item2.Mass > 0);

    private static Length Span(HazardShare share) => new(share.Min, share.Max, share.Avg);

    // "9th–12th drought": which one of the game it is in most games.
    private string Occurrences(HazardShare share, Hazard h) =>
        share.OccHi == share.OccLo
            ? Occurrence(h, share.OccLo)
            : _texts.T(KeysOf(h).Range, Ordinal(h, share.OccLo), Ordinal(h, share.OccHi));

    // "6th drought"
    private string Occurrence(Hazard h, int n) => _texts.T(KeysOf(h).One, Ordinal(h, n));

    // Tooltip of one bar of a length chart: "6th drought: 1–3 days, usually cycle 7, most games 6–9".
    public string LengthTip(Hazard h, int k, WeatherStats s)
    {
        var length = s.Model.LengthOf(h, k);
        return _texts.PluralRange("Chart.BarTip", length.Min, length.Max,
            Occurrence(h, k), Range(length), When(s.Model.When(h, k), s.Model.Horizon));
    }

    private string When(Occurrence w, int horizon) => w switch
    {
        { Mass: < 0.1 } => _texts.T("When.Rarely", horizon.ToString(Inv)),
        { Med: null } => _texts.T("When.Sometimes", Cycle(w.Lo)),
        _ when w.Lo == w.Hi => _texts.T("When.At", Cycle(w.Med)),
        _ => _texts.T("When.Usually", Cycle(w.Med), Cycle(w.Lo), w.Hi is { } hi ? hi.ToString(Inv) : Cycle(w.Lo) + "+"),
    };

    private static string Cycle(int? n) => n?.ToString(Inv) ?? "null";

    public string ChartHeading(Hazard h) => _texts.T(KeysOf(h).ChartHeading);

    // Takes effective values (DifficultyRules.Effective). The sentence shown instead of the bars, or null when the chart has bars.
    public string? ChartOff(Hazard h, GameModeValues v) => (h, HasLength: v.Of(h).Duration.Max > 0) switch
    {
        (Hazard.Drought, true) => v.ChanceForBadtide < 1 || v.CyclesBeforeRandomizingBadtide > 0 ? null : _texts.T("Chart.AllBadtides"),
        (Hazard.Drought, false) => _texts.T("Chart.DroughtsOff"),
        (_, true) when v.ChanceForBadtide > 0 => null,
        _ => _texts.T("Chart.BadtidesOff"),
    };

    // The items under "With this difficulty" in the Tip dialog. Takes effective values (DifficultyRules.Effective).
    public IReadOnlyList<string> StreakTips(GameModeValues v, WeatherStats s) => v.ChanceForBadtide switch
    {
        <= 0 => new[] { _texts.T("Streak.BadtidesOff") },
        >= 1 => new[] { CertainTip(v.CyclesBeforeRandomizingBadtide) },
        _ => new[]
        {
            GateTip(v, s),
            RunTip(Hazard.Drought, s.DroughtStreak),
            RunTip(Hazard.Badtide, s.BadtideStreak),
            _texts.T("Streak.LongRun", Percent(s.LongRunShare)),
            GateIsShortTip(v, s),
        }.OfType<string>().ToList(),
    };

    private string CertainTip(int gate) =>
        gate > 0 ? _texts.T("Streak.CertainFrom", (gate + 1L).ToString(Inv)) : _texts.T("Streak.Certain");

    // The chance in the first cycle that can have a badtide. Null when every cycle can.
    private string? GateTip(GameModeValues v, WeatherStats s)
    {
        int gate = v.CyclesBeforeRandomizingBadtide;
        if (gate <= 0)
        {
            return null;
        }
        double p = v.ChanceForBadtide;
        string first = (gate + 1L).ToString(Inv), run = gate.ToString(Inv), chance = Percent(s.FirstBadtideChance);
        return Math.Abs(s.FirstBadtideChance - p) > 0.005
            ? _texts.Plural("Streak.GateNot", gate, first, run, chance, Percent(p))
            : _texts.Plural("Streak.Gate", gate, first, run, chance);
    }

    // What a run of one hazard does to the chance of another of the same. Null when no run changes it.
    private string? RunTip(Hazard h, StreakLimit limit)
    {
        if (limit.Stop is not { } stop)
        {
            return null;
        }
        var keys = KeysOf(h);
        var always = stop == 1 ? _texts.T(keys.AlwaysAfterOne) : _texts.Plural(keys.AlwaysAfterMany, stop, stop.ToString(Inv));
        return limit.Half is { } half && half < stop
            ? _texts.T("Format.Sentences", _texts.Plural(keys.Halved, half, half.ToString(Inv)), always)
            : always;
    }

    private string? GateIsShortTip(GameModeValues v, WeatherStats s) =>
        s.DroughtStreak.Stop is { } stop && v.CyclesBeforeRandomizingBadtide < stop
            ? _texts.T("Streak.Setting", stop.ToString(Inv))
            : null;

    // The last paragraph of the Tip dialog. Takes effective values (DifficultyRules.Effective).
    public string EarlyLengthsTip(GameModeValues v, WeatherStats s)
    {
        var drought = EarlyLength(Hazard.Drought, s, v.DroughtDuration.Max > 0);
        var badtide = EarlyLength(Hazard.Badtide, s, v.ChanceForBadtide > 0 && v.BadtideDuration.Max > 0);
        return _texts.T("Format.Sentences", _texts.T("Format.Sentences", drought, badtide), _texts.T("EarlyLengths.Runs"));
    }

    private string EarlyLength(Hazard h, WeatherStats s, bool happens) =>
        happens
            ? _texts.T(KeysOf(h).EarlyLengthsHere, ShortDays(Range(s.Model.LengthOf(h, 1))))
            : _texts.T(KeysOf(h).EarlyLengths);

    // Rows of the "Reading the timeline" table: the cycles that start within the 300 days shown.
    public IReadOnlyList<HelpRow> HelpRows(WeatherStats s) =>
        s.Timeline.Where(c => c.Start < WeatherStats.Days).Select(Row).ToList();

    private HelpRow Row(TimelineCycle c)
    {
        var cycle = c.Cycle;
        string number = cycle.Number.ToString(Inv), from = Day(c.Start), days = Number(cycle.TemperateAvg);
        if (cycle.HazardAvg == 0)
        {
            return new HelpRow(number, from, days, _texts.T("Table.NoDry"), "", Array.Empty<HazardText>());
        }
        return new HelpRow(number, from, days,
            $"{Day(c.HazardStart)} ({Day(c.HazardStartLo)}–{Day(c.HazardStartHi)})",
            Number(cycle.HazardAvg),
            Possible(cycle).Select(hazard => new HazardText(hazard.Hazard, HazardCell(hazard.Hazard, hazard.Share))).ToList());
    }

    private string HazardCell(Hazard h, HazardShare share) =>
        _texts.T("Table.Hazard", Percent(share.Mass), ShortDays(Range(Span(share))), Occurrences(share, h));
}
