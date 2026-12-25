using System;
using System.Collections.Generic;
using System.Globalization;

namespace MasterOfDifficulty.Core;

// The mod's texts in the player's language. Core does not know the game, so the lookup is passed in.
public sealed class Texts
{
    public const string Prefix = "MasterOfDifficulty.";

    private readonly Func<string, string> _lookup;
    private readonly string _language;
    private readonly Action<string> _log;
    private readonly HashSet<string> _broken = new();

    // lookup gets a full key and returns its text. language is the game's code, e.g. "plPL".
    public Texts(Func<string, string> lookup, string language, Action<string> log)
    {
        _lookup = lookup;
        _language = language;
        _log = log;
    }

    // Our own key, written without Prefix.
    public string T(string key, params object[] args) => Format(Prefix + key, _lookup(Prefix + key), args);

    // count only picks the form; pass it in args too if it is shown.
    public string Plural(string key, double count, params object[] args) =>
        Form(key, forms => PluralIndex(forms, count, _language), args);

    // Plural for a count shown as a range. "0–1" is plural in English and most languages of two forms, though its
    // end is 1; 0 as the count gives that, and keeps the singular for French and Portuguese.
    public string PluralRange(string key, double min, double max, params object[] args) =>
        Plural(key, min != max && max == 1 && _lookup(Prefix + key).Split('|').Length == 2 ? 0 : max, args);

    public string Ordinal(string key, int n) => Form(key, forms => OrdinalIndex(forms, n), new object[] { n });

    // The text has its forms separated by "|". indexOf picks one from their number.
    private string Form(string key, Func<int, int> indexOf, object[] args)
    {
        var forms = _lookup(Prefix + key).Split('|');
        return Format(Prefix + key, forms[Math.Min(forms.Length - 1, indexOf(forms.Length))], args);
    }

    // A complete key: one of the game's own, or an InputDef's.
    public string Full(string fullKey) => _lookup(fullKey);

    // The number of forms picks the rule, so that an English line used as a fallback stays right in any language.
    internal static int PluralIndex(int forms, double n, string language) => forms switch
    {
        <= 1 => 0,
        2 => IsOne(n, language) ? 0 : 1,
        _ => SlavicIndex(forms, n, language),
    };

    // French and Portuguese also say zero in the singular.
    private static bool IsOne(double n, string language) => language is "frFR" or "ptBR" ? n < 2 : n == 1;

    // Polish and East Slavic: one, few, many, and a fourth form for fractions.
    private static int SlavicIndex(int forms, double n, string language) => (Last: n % 10, LastTwo: n % 100) switch
    {
        _ when n != Math.Floor(n) => forms == 4 ? 3 : 1,
        _ when language == "plPL" && n == 1 => 0,
        (1, not 11) when language != "plPL" => 0,
        (>= 2 and <= 4, not (>= 12 and <= 14)) => 1,
        _ => 2,
    };

    internal static int OrdinalIndex(int forms, int n) => forms switch
    {
        <= 1 => 0,
        2 => n == 1 ? 0 : 1,
        _ => EnglishOrdinalIndex(n),
    };

    // 1st, 2nd, 3rd, 4th, but 11th to 13th.
    private static int EnglishOrdinalIndex(int n) => (Last: n % 10, LastTwo: n % 100) switch
    {
        (_, > 10 and < 14) => 3,
        (1, _) => 0,
        (2, _) => 1,
        (3, _) => 2,
        _ => 3,
    };

    // A broken translation shows its raw text and is reported once; it never throws.
    private string Format(string fullKey, string text, object[] args)
    {
        if (args.Length == 0)
        {
            return text;
        }
        try
        {
            return string.Format(CultureInfo.InvariantCulture, text, args);
        }
        catch (FormatException)
        {
            if (_broken.Add(fullKey))
            {
                _log("Bad placeholder in " + fullKey);
            }
            return text;
        }
    }
}
