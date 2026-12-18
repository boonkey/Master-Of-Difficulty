using System;
using System.Globalization;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

public class NamesTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankNameNeedsAName(string name) =>
        Assert.Equal("Give it a name.", Names.Error(name, Array.Empty<string>()));

    [Fact]
    public void TakenIgnoresCase() =>
        Assert.Equal("That name is taken.", Names.Error("easy", new[] { "Easy" }));

    [Fact]
    public void FreeNameHasNoError() =>
        Assert.Null(Names.Error("Mine", new[] { "Easy" }));

    [Fact]
    public void FortyCharactersAllowedFortyOneCut()
    {
        Assert.Null(Names.Error(new string('a', 40), Array.Empty<string>()));
        Assert.Equal(40, Names.Clean(new string('a', 41)).Length);
        Assert.Equal(new string('a', 40), Names.Clean("  " + new string('a', 45)));
    }

    [Fact]
    public void UniqueAddsNumber()
    {
        Assert.Equal("Copy of Normal 2", Names.Unique("Copy of Normal", new[] { "Copy of Normal" }));
        Assert.Equal("copy of normal 3",
            Names.Unique("copy of normal", new[] { "Copy of Normal", "Copy of Normal 2" }));
        Assert.Equal("Free", Names.Unique("Free", new[] { "Other" }));
    }

    [Fact]
    public void UniqueStaysWithin40WhenLongNamesCollide()
    {
        var a40 = new string('a', 40);
        var first = Names.Unique(a40, new[] { a40 });
        Assert.Equal(new string('a', 38) + " 2", first);
        var second = Names.Unique(a40, new[] { a40, first });
        Assert.Equal(new string('a', 38) + " 3", second);
        Assert.True(second.Length <= Names.MaxLength);
    }

    [Fact]
    public void UniqueNeverSplitsAnEmoji()
    {
        var grin = "\U0001F600";
        var name = new string('a', 37) + grin; // 39 UTF-16 units, the last two are one emoji
        var longer = new string('a', 38) + grin; // 40 units
        var result = Names.Unique(longer, new[] { longer });
        Assert.True(result.Length <= Names.MaxLength);
        Assert.Equal(new string('a', 38) + " 2", result);
        Assert.False(char.IsHighSurrogate(result[result.Length - 1]));
        Assert.Equal(name, Names.Clean(name));
        // 41 units cut inside the emoji drops all of it
        var cut = Names.Clean(new string('a', 39) + grin);
        Assert.Equal(new string('a', 39), cut);
    }

    [Fact]
    public void NumberSuffixIgnoresCulture()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
            Assert.Equal("A 2", Names.Unique("A", new[] { "A" }));
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
    }
}
