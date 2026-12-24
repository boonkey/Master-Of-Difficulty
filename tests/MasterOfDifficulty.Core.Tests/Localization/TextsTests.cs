using System;
using System.Collections.Generic;
using System.Globalization;
using MasterOfDifficulty.Core;
using Xunit;

namespace MasterOfDifficulty.Core.Tests.Localization;

public class TextsTests
{
    private static Texts Over(string key, string text, List<string>? log = null, string language = "enUS")
    {
        var table = new Dictionary<string, string> { [Texts.Prefix + key] = text };
        return new Texts(k => table[k], language, m => log?.Add(m));
    }

    [Theory]
    [InlineData(1, 5, "jaJP", 0)]
    [InlineData(2, 1, "enUS", 0)]
    [InlineData(2, 0, "enUS", 1)]
    [InlineData(2, 1.5, "enUS", 1)]
    [InlineData(2, 0, "frFR", 0)]
    [InlineData(2, 1.5, "ptBR", 0)]
    [InlineData(2, 2, "frFR", 1)]
    [InlineData(2, 21, "ruRU", 1)] // an English fallback line shown to a Russian player
    [InlineData(4, 1, "ruRU", 0)]
    [InlineData(4, 21, "ruRU", 0)]
    [InlineData(4, 11, "ruRU", 2)]
    [InlineData(4, 3, "ukUA", 1)]
    [InlineData(4, 13, "ukUA", 2)]
    [InlineData(4, 2.5, "ukUA", 3)]
    [InlineData(4, 1, "plPL", 0)]
    [InlineData(4, 21, "plPL", 2)]
    [InlineData(4, 22, "plPL", 1)]
    [InlineData(4, 12, "plPL", 2)]
    [InlineData(3, 2.5, "ruRU", 1)]
    [InlineData(4, 4294967296, "ruRU", 2)]
    public void PluralIndex(int forms, double n, string language, int expected) =>
        Assert.Equal(expected, Texts.PluralIndex(forms, n, language));

    [Theory]
    [InlineData(1, 3, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(2, 2, 1)]
    [InlineData(4, 1, 0)]
    [InlineData(4, 22, 1)]
    [InlineData(4, 3, 2)]
    [InlineData(4, 11, 3)]
    [InlineData(4, 113, 3)]
    public void OrdinalIndex(int forms, int n, int expected) => Assert.Equal(expected, Texts.OrdinalIndex(forms, n));

    [Fact]
    public void ABrokenPlaceholderShowsTheRawTextAndLogsOnce()
    {
        var log = new List<string>();
        var texts = Over("X", "A {3}", log);
        Assert.Equal("A {3}", texts.T("X", "one"));
        Assert.Equal("A {3}", texts.T("X", "one"));
        Assert.Equal(new[] { "Bad placeholder in MasterOfDifficulty.X" }, log);
    }

    [Fact]
    public void ArgumentsAreNeverInterpreted()
    {
        Assert.Equal("a {0}|[drought]", Over("X", "a {0}").T("X", "{0}|[drought]"));
        Assert.Equal("b {0}|[drought]", Over("X", "a {0}|b {0}").Plural("X", 2, "{0}|[drought]"));
    }

    [Fact]
    public void NumbersIgnoreTheSystemCulture()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("2.6", Over("X", "{0}").T("X", 2.6));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void ATextWithoutArgumentsIsNotFormatted() => Assert.Equal("{0} {", Over("X", "{0} {").T("X"));

    [Fact]
    public void OrdinalPicksTheFormAndFillsInTheNumber() =>
        Assert.Equal("22nd", Over("X", "{0}st|{0}nd|{0}rd|{0}th").Ordinal("X", 22));

    [Fact]
    public void FullLooksUpTheKeyAsGiven()
    {
        var texts = new Texts(k => k == "Core.OK" ? "OK" : "?", "enUS", _ => { });
        Assert.Equal("OK", texts.Full("Core.OK"));
    }
}
