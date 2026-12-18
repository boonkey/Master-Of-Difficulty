using System;
using System.Collections.Generic;
using System.Globalization;

namespace MasterOfDifficulty.Core;

public static class Names
{
    public const int MaxLength = 40;

    // Null when the name is fine. Judged the way it would be stored: trimmed and cut to MaxLength.
    public static string? Error(string name, IEnumerable<string> others)
    {
        var clean = Clean(name);
        if (clean.Length == 0)
        {
            return "Give it a name.";
        }
        foreach (var other in others)
        {
            if (string.Equals(other, clean, StringComparison.OrdinalIgnoreCase))
            {
                return "That name is taken.";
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

    // Trimmed and cut to MaxLength characters.
    public static string Clean(string? name) => Cut((name ?? "").Trim(), MaxLength).TrimEnd();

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
