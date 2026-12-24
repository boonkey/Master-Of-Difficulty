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

    private readonly Texts _texts;

    public WeatherTexts(Texts texts) => _texts = texts;

    // A whole or decimal number in plain digits: no exponent, no group separators (JavaScript below 1e21).
    private static string Plain(double d)
    {
        if (d == 0)
        {
            return "0";
        }
        var r = d.ToString("R", Inv);
        int e = r.IndexOf('E');
        if (e < 0)
        {
            return r;
        }
        int exponent = int.Parse(r.Substring(e + 1), NumberStyles.AllowLeadingSign, Inv);
        var mantissa = r.Substring(0, e);
        string sign = mantissa.StartsWith("-", StringComparison.Ordinal) ? "-" : "";
        mantissa = mantissa.TrimStart('-');
        int point = mantissa.IndexOf('.');
        var digits = mantissa.Replace(".", "");
        point = (point < 0 ? mantissa.Length : point) + exponent;
        if (point >= digits.Length)
        {
            return sign + digits + new string('0', point - digits.Length);
        }
        return point <= 0
            ? sign + "0." + new string('0', -point) + digits
            : sign + digits.Substring(0, point) + "." + digits.Substring(point);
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
    public string Ordinal(Hazard h, int n) =>
        h == Hazard.Drought ? _texts.Ordinal("Ordinal.Drought", n) : _texts.Ordinal("Ordinal.Badtide", n);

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
        string drought = Plain(s.LongestDrought), badtide = Plain(s.LongestBadtide);
        if (s.LongestDrought >= s.LongestBadtide)
        {
            return s.LongestBadtide != 0
                ? _texts.Plural("Tile.LongestDroughtBoth", s.LongestDrought, drought, badtide)
                : _texts.Plural("Tile.LongestDrought", s.LongestDrought, drought);
        }
        return s.LongestDrought != 0
            ? _texts.Plural("Tile.LongestBadtideBoth", s.LongestBadtide, badtide, drought)
            : _texts.Plural("Tile.LongestBadtide", s.LongestBadtide, badtide);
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
    public string HazardMix(double badtideShare)
    {
        if (badtideShare >= 1 - 1e-9) return _texts.T("Mix.Badtide");
        if (badtideShare <= 1e-9) return _texts.T("Mix.Drought");
        return _texts.T("Mix.Both", Percent(1 - badtideShare), Percent(badtideShare));
    }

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
        var text = _texts.Plural("Timeline.DryTip", Shown(c.Cycle.HazardAvg),
            c.Cycle.Number.ToString(Inv), Number(c.Cycle.HazardAvg), Day(c.HazardStart));
        var drought = c.Cycle.Drought;
        if (drought.Mass > 0)
        {
            text = _texts.T("Format.List", text, _texts.PluralRange("Timeline.DryTipDrought", drought.Min, drought.Max,
                Percent(drought.Mass), Range(Span(drought)), Occurrences(drought, Hazard.Drought)));
        }
        var badtide = c.Cycle.Badtide;
        if (badtide.Mass > 0)
        {
            text = _texts.T("Format.List", text, _texts.PluralRange("Timeline.DryTipBadtide", badtide.Min, badtide.Max,
                Percent(badtide.Mass), Range(Span(badtide)), Occurrences(badtide, Hazard.Badtide)));
        }
        return text;
    }

    private static Length Span(HazardShare share) => new(share.Min, share.Max, share.Avg);

    // "9th–12th drought": which one of the game it is in most games.
    private string Occurrences(HazardShare share, Hazard h) =>
        share.OccHi == share.OccLo ? Occurrence(h, share.OccLo)
        : h == Hazard.Drought
            ? _texts.T("Occurrence.DroughtRange", Ordinal(h, share.OccLo), Ordinal(h, share.OccHi))
            : _texts.T("Occurrence.BadtideRange", Ordinal(h, share.OccLo), Ordinal(h, share.OccHi));

    // "6th drought"
    private string Occurrence(Hazard h, int n) =>
        h == Hazard.Drought
            ? _texts.T("Occurrence.Drought", Ordinal(h, n))
            : _texts.T("Occurrence.Badtide", Ordinal(h, n));

    // Tooltip of one bar of a length chart: "6th drought: 1–3 days, usually cycle 7, most games 6–9".
    public string LengthTip(Hazard h, int k, WeatherStats s)
    {
        var length = s.Model.LengthOf(h, k);
        return _texts.PluralRange("Chart.BarTip", length.Min, length.Max,
            Occurrence(h, k), Range(length), When(s.Model.When(h, k), s.Model.Horizon));
    }

    private string When(Occurrence w, int horizon)
    {
        if (w.Mass < 0.1)
        {
            return _texts.T("When.Rarely", horizon.ToString(Inv));
        }
        if (w.Med is null)
        {
            return _texts.T("When.Sometimes", Cycle(w.Lo));
        }
        if (w.Lo == w.Hi)
        {
            return _texts.T("When.At", Cycle(w.Med));
        }
        return _texts.T("When.Usually", Cycle(w.Med), Cycle(w.Lo), w.Hi is { } hi ? hi.ToString(Inv) : Cycle(w.Lo) + "+");
    }

    private static string Cycle(int? n) => n?.ToString(Inv) ?? "null";

    public string ChartHeading(Hazard h) =>
        h == Hazard.Drought ? _texts.T("Chart.DroughtHeading") : _texts.T("Chart.BadtideHeading");

    // Takes effective values (DifficultyRules.Effective). The sentence shown instead of the bars, or null when the chart has bars.
    public string? ChartOff(Hazard h, GameModeValues v)
    {
        double p = v.ChanceForBadtide;
        if (h == Hazard.Drought)
        {
            if (v.DroughtDuration.Max > 0 && (p < 1 || v.CyclesBeforeRandomizingBadtide > 0))
            {
                return null;
            }
            return v.DroughtDuration.Max > 0 ? _texts.T("Chart.AllBadtides") : _texts.T("Chart.DroughtsOff");
        }
        return v.BadtideDuration.Max > 0 && p > 0 ? null : _texts.T("Chart.BadtidesOff");
    }

    // The items under "With this difficulty" in the Tip dialog. Takes effective values (DifficultyRules.Effective).
    public IReadOnlyList<string> StreakTips(GameModeValues v, WeatherStats s)
    {
        double p = v.ChanceForBadtide;
        int gate = v.CyclesBeforeRandomizingBadtide;
        if (p <= 0)
        {
            return new[] { _texts.T("Streak.BadtidesOff") };
        }
        if (p >= 1)
        {
            return new[] { gate > 0 ? _texts.T("Streak.CertainFrom", (gate + 1L).ToString(Inv)) : _texts.T("Streak.Certain") };
        }
        var items = new List<string>();
        if (gate > 0)
        {
            string first = (gate + 1L).ToString(Inv), run = gate.ToString(Inv), chance = Percent(s.FirstBadtideChance);
            items.Add(Math.Abs(s.FirstBadtideChance - p) > 0.005
                ? _texts.Plural("Streak.GateNot", gate, first, run, chance, Percent(p))
                : _texts.Plural("Streak.Gate", gate, first, run, chance));
        }
        AddRun(items, s.DroughtStreak, Hazard.Drought);
        AddRun(items, s.BadtideStreak, Hazard.Badtide);
        items.Add(_texts.T("Streak.LongRun", Percent(s.LongRunShare)));
        if (s.DroughtStreak.Stop is { } stop && gate < stop)
        {
            items.Add(_texts.T("Streak.Setting", stop.ToString(Inv)));
        }
        return items;
    }

    // What a run of one hazard does to the chance of another of the same.
    private void AddRun(List<string> items, StreakLimit limit, Hazard h)
    {
        if (limit.Never || limit.Endless || limit.Stop is not { } stop)
        {
            return;
        }
        var drought = h == Hazard.Drought;
        var always = stop == 1
            ? drought ? _texts.T("Streak.AlwaysAfterDrought") : _texts.T("Streak.AlwaysAfterBadtide")
            : drought ? _texts.Plural("Streak.AlwaysAfterDroughts", stop, stop.ToString(Inv))
                : _texts.Plural("Streak.AlwaysAfterBadtides", stop, stop.ToString(Inv));
        if (limit.Half is { } half && half < stop)
        {
            var halved = drought ? _texts.Plural("Streak.HalvedDrought", half, half.ToString(Inv))
                : _texts.Plural("Streak.HalvedBadtide", half, half.ToString(Inv));
            always = _texts.T("Format.Sentences", halved, always);
        }
        items.Add(always);
    }

    // The last paragraph of the Tip dialog. Takes effective values (DifficultyRules.Effective).
    public string EarlyLengthsTip(GameModeValues v, WeatherStats s)
    {
        var drought = v.DroughtDuration.Max > 0
            ? _texts.T("EarlyLengths.DroughtHere", ShortDays(Range(s.Model.LengthOf(Hazard.Drought, 1))))
            : _texts.T("EarlyLengths.Drought");
        var badtide = v.ChanceForBadtide > 0 && v.BadtideDuration.Max > 0
            ? _texts.T("EarlyLengths.BadtideHere", ShortDays(Range(s.Model.LengthOf(Hazard.Badtide, 1))))
            : _texts.T("EarlyLengths.Badtide");
        return _texts.T("Format.Sentences", _texts.T("Format.Sentences", drought, badtide), _texts.T("EarlyLengths.Runs"));
    }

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
        var hazards = new List<HazardText>();
        AddHazard(hazards, Hazard.Drought, cycle.Drought);
        AddHazard(hazards, Hazard.Badtide, cycle.Badtide);
        return new HelpRow(number, from, days,
            $"{Day(c.HazardStart)} ({Day(c.HazardStartLo)}–{Day(c.HazardStartHi)})",
            Number(cycle.HazardAvg),
            hazards);
    }

    private void AddHazard(List<HazardText> hazards, Hazard hazard, HazardShare share)
    {
        if (share.Mass > 0)
        {
            hazards.Add(new HazardText(hazard, _texts.T("Table.Hazard", Percent(share.Mass), ShortDays(Range(Span(share))), Occurrences(share, hazard))));
        }
    }
}
