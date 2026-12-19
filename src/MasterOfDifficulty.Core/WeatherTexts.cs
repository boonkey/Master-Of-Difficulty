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
// Numbers use the invariant culture and print as plain digits like JavaScript does.
public static class WeatherTexts
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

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
    public static string Number(double n) => Plain(WeatherMath.Round(n * 10) / 10);

    public static string Percent(double share) => Plain(WeatherMath.Round(share * 100)) + "%";

    public static string Ordinal(int n)
    {
        string s = n.ToString(Inv);
        int last2 = n % 100, last = n % 10;
        return s + (last2 > 10 && last2 < 14 ? "th" : last switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    }

    // "5" or "5–9".
    public static string Range(Length l) => l.Min == l.Max ? Plain(l.Min) : Plain(l.Min) + "–" + Plain(l.Max);

    public static string Blocks(double depth) => Plain(depth) + (depth == 1 ? " block" : " blocks");

    // "Longest drought: 9 days (badtide 8)."
    public static string LongestDry(WeatherStats s)
    {
        if (s.LongestDry == 0)
        {
            return "No dry seasons at all.";
        }
        return s.LongestDrought >= s.LongestBadtide
            ? $"Longest drought: {Plain(s.LongestDrought)} days{(s.LongestBadtide != 0 ? $" (badtide {Plain(s.LongestBadtide)})" : "")}."
            : $"Longest badtide: {Plain(s.LongestBadtide)} days{(s.LongestDrought != 0 ? $" (drought {Plain(s.LongestDrought)})" : "")}.";
    }

    public static string DepthCompared(WeatherStats s, WeatherStats b, string baselineName) =>
        s.Depth == b.Depth ? "Same as " + baselineName : baselineName + ": " + Blocks(b.Depth);

    // Title of the later-cycles tile.
    public static string SettledTitle(WeatherStats s) =>
        s.SettledCycle is > 0 ? $"Cycle {s.SettledCycle.Value.ToString(Inv)} onward" : "Later cycles";

    public static string SettledTip(WeatherStats s) =>
        "Full-length weather, long-run average." + (s.SettledCycle is > 0
            ? $" 9 in 10 games are there by cycle {s.SettledCycle.Value.ToString(Inv)}: droughts and badtides each count their own occurrences."
            : "");

    // What a dry season is: "drought", "badtide" or "60% drought, 40% badtide".
    public static string HazardMix(double badtideShare)
    {
        if (badtideShare >= 1 - 1e-9) return "badtide";
        if (badtideShare <= 1e-9) return "drought";
        return $"{Plain(WeatherMath.Round((1 - badtideShare) * 100))}% drought, {Plain(WeatherMath.Round(badtideShare * 100))}% badtide";
    }

    // "15 wet | 2.6 dry", or "15 wet" when there is no dry season.
    public static string CycleSplit(double wet, double dry) =>
        Number(wet) + " wet" + (dry > 0 ? " | " + Number(dry) + " dry" : "");

    // ("77", "days"), or ("Never", "") when badtides never happen.
    public static (string Number, string Unit) SafeDaysValue(WeatherStats s) =>
        s.SafeMin is { } days ? (Plain(days), "days") : ("Never", "");

    public static string CycleCompared(double wet, double dry, double baseWet, double baseDry, string baselineName)
    {
        string w = Number(wet), d = Number(dry), bw = Number(baseWet), bd = Number(baseDry);
        return bw == w && bd == d ? "Same as " + baselineName : $"{baselineName}: {bw} wet, {bd} dry";
    }

    // "First one 4–8 days. 40% chance in cycle 5." Empty when badtides never happen (the tile shows no line then).
    public static string SafeDaysDetail(WeatherStats s)
    {
        if (s.FirstBadtideCycle is not { } cycle)
        {
            return "";
        }
        var length = s.FirstBadtideLength;
        return $"First one {Range(length)} {(length.Max == 1 ? "day" : "days")}. {Percent(s.FirstBadtideChance)} chance in cycle {cycle.ToString(Inv)}.";
    }

    public static string SafeDaysCompared(WeatherStats s, WeatherStats b, string baselineName)
    {
        if (s.SafeMin == b.SafeMin)
        {
            return "Same as " + baselineName;
        }
        return baselineName + ": " + (b.SafeMin is { } days ? Plain(days) + " days" : "never");
    }

    private static string Day(double x) => Plain(WeatherMath.Round(x) + 1);

    public static string TemperateTip(TimelineCycle c) =>
        $"Cycle {c.Cycle.Number.ToString(Inv)} temperate: {Number(c.Cycle.TemperateAvg)} days from about day {Day(c.Start)}";

    public static string HazardTip(TimelineCycle c)
    {
        var text = $"Cycle {c.Cycle.Number.ToString(Inv)} dry season: {Number(c.Cycle.HazardAvg)} days from about day {Day(c.HazardStart)}";
        if (c.Cycle.Drought.Mass > 0)
        {
            text += $", {Percent(c.Cycle.Drought.Mass)} drought {Range(Span(c.Cycle.Drought))} days ({Occurrences(c.Cycle.Drought, "drought")})";
        }
        if (c.Cycle.Badtide.Mass > 0)
        {
            text += $", {Percent(c.Cycle.Badtide.Mass)} badtide {Range(Span(c.Cycle.Badtide))} days ({Occurrences(c.Cycle.Badtide, "badtide")})";
        }
        return text;
    }

    private static Length Span(HazardShare share) => new(share.Min, share.Max, share.Avg);

    // "9th–12th drought": which one of the game it is in most games.
    private static string Occurrences(HazardShare share, string name) =>
        Ordinal(share.OccLo) + (share.OccHi != share.OccLo ? "–" + Ordinal(share.OccHi) : "") + " " + name;

    // Tooltip of one bar of a length chart: "6th drought: 1–3 days, usually cycle 7, most games 6–9".
    public static string LengthTip(Hazard h, int k, WeatherStats s) =>
        $"{Ordinal(k)} {Name(h)}: {Range(s.Model.LengthOf(h, k))} days, {When(s.Model.When(h, k), s.Model.Horizon)}";

    private static string Name(Hazard h) => h == Hazard.Drought ? "drought" : "badtide";

    private static string When(Occurrence w, int horizon)
    {
        if (w.Mass < 0.1)
        {
            return $"rarely within {horizon.ToString(Inv)} cycles";
        }
        if (w.Med is null)
        {
            return $"in some games, from about cycle {Cycle(w.Lo)}";
        }
        if (w.Lo == w.Hi)
        {
            return $"at cycle {Cycle(w.Med)}";
        }
        return $"usually cycle {Cycle(w.Med)}, most games {Cycle(w.Lo)}–{(w.Hi is { } hi ? hi.ToString(Inv) : Cycle(w.Lo) + "+")}";
    }

    private static string Cycle(int? n) => n?.ToString(Inv) ?? "null";

    public static string ChartHeading(Hazard h) =>
        h == Hazard.Drought ? "Length of each drought: 1st, 2nd, 3rd…" : "Length of each badtide, by earliest game cycle";

    // Takes effective values (DifficultyRules.Effective). The sentence shown instead of the bars, or null when the chart has bars.
    public static string? ChartOff(Hazard h, GameModeValues v)
    {
        double p = v.ChanceForBadtide;
        if (h == Hazard.Drought)
        {
            if (v.DroughtDuration.Max > 0 && (p < 1 || v.CyclesBeforeRandomizingBadtide > 0))
            {
                return null;
            }
            return v.DroughtDuration.Max > 0 ? "Every dry season is a badtide, so there are no droughts." : "Droughts are switched off.";
        }
        return v.BadtideDuration.Max > 0 && p > 0 ? null : "Badtides are switched off.";
    }

    // The items under "With this difficulty" in the Tip dialog. Takes effective values (DifficultyRules.Effective).
    public static IReadOnlyList<string> StreakTips(GameModeValues v, WeatherStats s)
    {
        double p = v.ChanceForBadtide;
        int gate = v.CyclesBeforeRandomizingBadtide;
        if (p <= 0)
        {
            return new[] { "Badtides are off, so every dry season is a drought and this rule never comes into play." };
        }
        if (p >= 1)
        {
            return new[] { $"The chance is 100%: every dry season{(gate > 0 ? $" from cycle {(gate + 1L).ToString(Inv)}" : "")} is a badtide." };
        }
        var items = new List<string>();
        if (gate > 0)
        {
            items.Add($"Cycle {(gate + 1L).ToString(Inv)}, the first that can have a badtide, follows {gate.ToString(Inv)} drought{(gate == 1 ? "" : "s")} in a row: "
                + $"{Percent(s.FirstBadtideChance)} chance of a badtide{(Math.Abs(s.FirstBadtideChance - p) > 0.005 ? $", not {Percent(p)}" : "")}.");
        }
        AddRun(items, s.DroughtStreak, "drought", "badtide");
        AddRun(items, s.BadtideStreak, "badtide", "drought");
        items.Add($"In the long run about {Percent(s.LongRunShare)} of dry seasons are badtides.");
        if (s.DroughtStreak.Stop is { } stop && gate < stop)
        {
            items.Add($"Setting “Cycles before badtides can start” to {stop.ToString(Inv)} or more makes that first possible cycle a sure badtide.");
        }
        return items;
    }

    private static void AddRun(List<string> items, StreakLimit limit, string name, string other)
    {
        if (limit.Never || limit.Endless || limit.Stop is not { } stop)
        {
            return;
        }
        string halved = limit.Half is { } half && half < stop
            ? $"After {half.ToString(Inv)} {name}{(half == 1 ? "" : "s")} in a row, the chance of another is halved. "
            : "";
        items.Add(halved + (stop == 1
            ? $"A {name} is always followed by a {other}."
            : $"After {stop.ToString(Inv)} in a row, the next is always a {other}."));
    }

    // The last paragraph of the Tip dialog. Takes effective values (DifficultyRules.Effective).
    public static string EarlyLengthsTip(GameModeValues v, WeatherStats s)
    {
        var drought = s.Model.LengthOf(Hazard.Drought, 1);
        var badtide = s.Model.LengthOf(Hazard.Badtide, 1);
        return $"“First drought length” is the 1st drought of the game{(v.DroughtDuration.Max > 0 ? $" ({Range(drought)} d here)" : "")}, "
            + "and each drought steps up until full length. Badtides keep their own count, so the 1st badtide is short"
            + $"{(v.ChanceForBadtide > 0 && v.BadtideDuration.Max > 0 ? $" ({Range(badtide)} d here)" : "")} however late it comes. "
            + "A run of badtides does not move droughts closer to full length.";
    }

    // Rows of the "Reading the timeline" table: the cycles that start within the 300 days shown.
    public static IReadOnlyList<HelpRow> HelpRows(WeatherStats s) =>
        s.Timeline.Where(c => c.Start < WeatherStats.Days).Select(Row).ToList();

    private static HelpRow Row(TimelineCycle c)
    {
        var cycle = c.Cycle;
        string number = cycle.Number.ToString(Inv), from = Day(c.Start), days = Number(cycle.TemperateAvg);
        if (cycle.HazardAvg == 0)
        {
            return new HelpRow(number, from, days, "No dry season this cycle", "", Array.Empty<HazardText>());
        }
        var hazards = new List<HazardText>();
        AddHazard(hazards, Hazard.Drought, cycle.Drought);
        AddHazard(hazards, Hazard.Badtide, cycle.Badtide);
        return new HelpRow(number, from, days,
            $"{Day(c.HazardStart)} ({Day(c.HazardStartLo)}–{Day(c.HazardStartHi)})",
            Number(cycle.HazardAvg),
            hazards);
    }

    private static void AddHazard(List<HazardText> hazards, Hazard hazard, HazardShare share)
    {
        if (share.Mass > 0)
        {
            hazards.Add(new HazardText(hazard, $"{Percent(share.Mass)} · {Range(Span(share))} d ({Occurrences(share, Name(hazard))})"));
        }
    }
}
