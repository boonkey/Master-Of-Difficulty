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
    public string Plural(string key, double count, params object[] args)
    {
        var forms = _lookup(Prefix + key).Split('|');
        return Format(Prefix + key, forms[Math.Min(forms.Length - 1, PluralIndex(forms.Length, count, _language))], args);
    }

    // Plural for a count shown as a range. "0–1" is plural in English and most languages of two forms, though its
    // end is 1; 0 as the count gives that, and keeps the singular for French and Portuguese.
    public string PluralRange(string key, double min, double max, params object[] args) =>
        Plural(key, min != max && max == 1 && _lookup(Prefix + key).Split('|').Length == 2 ? 0 : max, args);

    public string Ordinal(string key, int n)
    {
        var forms = _lookup(Prefix + key).Split('|');
        return Format(Prefix + key, forms[Math.Min(forms.Length - 1, OrdinalIndex(forms.Length, n))], new object[] { n });
    }

    // A complete key: one of the game's own, or an InputDef's.
    public string Full(string fullKey) => _lookup(fullKey);

    // The number of forms picks the rule, so that an English line used as a fallback stays right in any language.
    internal static int PluralIndex(int forms, double n, string language)
    {
        if (forms <= 1)
        {
            return 0;
        }
        if (forms == 2)
        {
            var one = language is "frFR" or "ptBR" ? n < 2 : n == 1;
            return one ? 0 : 1;
        }
        // Polish and East Slavic: one, few, many, and a fourth form for fractions.
        if (n != Math.Floor(n))
        {
            return forms == 4 ? 3 : 1;
        }
        double last = n % 10, lastTwo = n % 100;
        if (language == "plPL" ? n == 1 : last == 1 && lastTwo != 11)
        {
            return 0;
        }
        return last is >= 2 and <= 4 && !(lastTwo is >= 12 and <= 14) ? 1 : 2;
    }

    internal static int OrdinalIndex(int forms, int n)
    {
        if (forms <= 1)
        {
            return 0;
        }
        if (forms == 2)
        {
            return n == 1 ? 0 : 1;
        }
        // English: 1st, 2nd, 3rd, 4th, but 11th to 13th.
        int lastTwo = n % 100, last = n % 10;
        return lastTwo > 10 && lastTwo < 14 ? 3 : last switch { 1 => 0, 2 => 1, 3 => 2, _ => 3 };
    }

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
