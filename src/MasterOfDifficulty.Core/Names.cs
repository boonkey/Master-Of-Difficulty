using System;
using System.Collections.Generic;
using System.Globalization;

namespace MasterOfDifficulty.Core;

public static class Names
{
    public const int MaxLength = 40;

    // Null when the name is fine. Judged the way it would be stored: trimmed and cut to MaxLength.
    public static string? Error(string name, IEnumerable<string> others, Texts texts)
    {
        var clean = Clean(name);
        if (clean.Length == 0)
        {
            return texts.T("Name.Empty");
        }
        foreach (var other in others)
        {
            if (string.Equals(other, clean, StringComparison.OrdinalIgnoreCase))
            {
                return texts.T("Name.Taken");
            }
        }
        return null;
    }

    // The wanted name, or the wanted name plus " 2", " 3", ... that is not taken (ignoring case).
    // The base is shortened so the result never exceeds MaxLength.
    public static string Unique(string wanted, IEnumerable<string> taken)
    {
        var set = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        var clean = Clean(wanted);
        if (!set.Contains(clean))
        {
            return clean;
        }
        for (var n = 2; ; n++)
        {
            var suffix = " " + n.ToString(CultureInfo.InvariantCulture);
            var candidate = Cut(clean, MaxLength - suffix.Length).TrimEnd() + suffix;
            if (!set.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    // Control characters (line breaks and tabs too) become spaces, then trimmed and cut to MaxLength characters.
    public static string Clean(string? name) => Cut(NoControls(name ?? "").Trim(), MaxLength).TrimEnd();

    private static string NoControls(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (char.IsControl(chars[i]))
            {
                chars[i] = ' ';
            }
        }
        return new string(chars);
    }

    // Cuts to at most max UTF-16 units, never between the two halves of a surrogate pair.
    private static string Cut(string text, int max)
    {
        if (text.Length <= max)
        {
            return text;
        }
        var length = max;
        if (length > 0 && char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }
        return text.Substring(0, length);
    }
}
