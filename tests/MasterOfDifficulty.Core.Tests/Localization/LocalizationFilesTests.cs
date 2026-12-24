using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace MasterOfDifficulty.Core.Tests.Localization;

public class LocalizationFilesTests
{
    // Every language of the game, with the number of plural forms it needs.
    private static readonly Dictionary<string, int> PluralForms = new()
    {
        ["enUS"] = 2, ["deDE"] = 2, ["esES"] = 2, ["frFR"] = 2, ["itIT"] = 2, ["ptBR"] = 2,
        ["plPL"] = 4, ["ruRU"] = 4, ["ukUA"] = 4,
        ["jaJP"] = 1, ["koKR"] = 1, ["zhCN"] = 1, ["zhTW"] = 1, ["thTH"] = 1, ["trTR"] = 1,
    };

    // Plural texts whose wording is the same for every count; any other one needs all the forms of its language.
    private static bool SameForEveryCount(string language, string id) => id.Substring("MasterOfDifficulty.".Length) switch
    {
        "Streak.AlwaysAfterDroughts" or "Streak.AlwaysAfterBadtides" => true,
        // "file" does not change in Italian; the Slavic texts put the count after a colon.
        "Side.Unreadable" => language is "itIT" or "plPL" or "ruRU" or "ukUA",
        // "siccità" is the same for one and for many.
        "Streak.Gate" or "Streak.GateNot" or "Streak.HalvedDrought" => language == "itIT",
        _ => false,
    };

    private static readonly string[] Markers = { "[temperate]", "[drought]", "[badtide]", "[mix]" };

    public static IEnumerable<object[]> Languages() =>
        Directory.GetFiles(CsvFile.Folder, "*.csv").Select(f => new object[] { Path.GetFileNameWithoutExtension(f) });

    private static string PathOf(string language) => Path.Combine(CsvFile.Folder, language + ".csv");

    private static List<(string Id, string Text, string Comment)> Read(string language) => CsvFile.Read(PathOf(language));

    // The rows of a language beside the English row of the same key, which says what kind of text it is.
    private static IEnumerable<(string Id, string Text, string English, string Comment)> Pairs(string language)
    {
        var english = Read("enUS").ToDictionary(r => r.Id);
        return Read(language).Select(r => (r.Id, r.Text, english[r.Id].Text, english[r.Id].Comment));
    }

    private static HashSet<string> Placeholders(string text) =>
        Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).ToHashSet();

    [Fact]
    public void AllLanguagesAreThere() =>
        Assert.Equal(PluralForms.Keys.OrderBy(k => k, StringComparer.Ordinal),
            Languages().Select(l => (string)l[0]).OrderBy(k => k, StringComparer.Ordinal));

    [Theory, MemberData(nameof(Languages))]
    public void FollowsTheGamesFormat(string language)
    {
        var bytes = File.ReadAllBytes(PathOf(language));
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "BOM");
        var lines = CsvFile.Lines(PathOf(language));
        Assert.Equal("ID,Text,Comment", lines[0]);
        foreach (var line in lines)
        {
            Assert.True(line.Length > 0, "empty line");
            var plain = line.Replace("\"\"", "");
            Assert.False(plain.Contains(", \"") || plain.Contains("\" ,"), line);
            Assert.False(line.EndsWith(' '), line);
        }
        var rows = Read(language);
        foreach (var (id, text, comment) in rows)
        {
            Assert.StartsWith("MasterOfDifficulty.", id);
            Assert.False(id.EndsWith(' ') || text.EndsWith(' ') || comment.EndsWith(' '), "a cell ends with a space: " + id);
        }
        Assert.Empty(rows.GroupBy(r => r.Id).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    [Theory, MemberData(nameof(Languages))]
    public void HasOnlyKnownLanguages(string language) => Assert.Contains(language, PluralForms.Keys);

    [Theory, MemberData(nameof(Languages))]
    public void HasExactlyTheEnglishKeys(string language)
    {
        var rows = Read(language);
        Assert.Equal(Read("enUS").Select(r => r.Id), rows.Select(r => r.Id));
        Assert.All(rows, r => Assert.True(r.Text.Trim().Length > 0, "empty text: " + r.Id));
    }

    [Theory, MemberData(nameof(Languages))]
    public void KeepsPlaceholders(string language)
    {
        foreach (var (id, text, english, comment) in Pairs(language))
        {
            var expected = Placeholders(english);
            var forms = text.Split('|');
            Assert.True(expected.SetEquals(Placeholders(text)), id + ": " + text);
            // Which placeholder shows the number that picks the form.
            var named = Regex.Match(comment, @"The count is (\{\d\})|(\{\d\}) length");
            var counted = !named.Success ? "{0}" : named.Groups[1].Success ? named.Groups[1].Value : named.Groups[2].Value;
            var arguments = expected.Count == 0 ? 0 : expected.Max(p => int.Parse(p.Trim('{', '}'))) + 1;
            // Numbered from 0 without gaps, or the code would have no value for one (this also checks English).
            Assert.True(arguments == expected.Count, id + ": " + text);
            for (var i = 0; i < forms.Length; i++)
            {
                if (comment.StartsWith("[plural]"))
                {
                    var missing = expected.Except(Placeholders(forms[i])).ToList();
                    // Only the "one" form can spell its number out instead.
                    Assert.True(missing.Count == 0 || (i == 0 && forms.Length > 1 && missing.SequenceEqual(new[] { counted })),
                        id + ": " + forms[i]);
                }
                var form = forms[i];
                var error = Record.Exception(() => string.Format(form, new object[arguments]));
                Assert.True(error is null, id + ": " + form);
            }
        }
    }

    [Theory, MemberData(nameof(Languages))]
    public void HasTheRightNumberOfForms(string language)
    {
        foreach (var (id, text, _, comment) in Pairs(language))
        {
            var forms = text.Split('|');
            Assert.All(forms, f => Assert.True(f.Trim().Length > 0, "empty form: " + id));
            if (comment.StartsWith("[plural]"))
            {
                Assert.True(forms.Length == PluralForms[language] || (forms.Length == 1 && SameForEveryCount(language, id)), id + ": " + text);
            }
            else if (comment.StartsWith("[ordinal]"))
            {
                Assert.True(language == "enUS" ? forms.Length == 4 : forms.Length is 1 or 2, id + ": " + text);
            }
            else
            {
                Assert.True(forms.Length == 1, id + ": " + text);
            }
        }
    }

    [Theory, MemberData(nameof(Languages))]
    public void KeepsColourMarkers(string language)
    {
        foreach (var (id, text, english, _) in Pairs(language))
        {
            foreach (var marker in Markers)
            {
                Assert.True(Regex.Matches(english, Regex.Escape(marker)).Count == Regex.Matches(text, Regex.Escape(marker)).Count,
                    id + ": " + marker);
            }
        }
    }
}
