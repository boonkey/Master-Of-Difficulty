using System;
using System.Globalization;
using MasterOfDifficulty.Core.Tests.Localization;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

public class NamesTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankNameNeedsAName(string name) =>
        Assert.Equal("Give it a name.", Names.Error(name, Array.Empty<string>(), TestTexts.English));

    [Fact]
    public void ControlCharactersAndLineBreaksBecomeSpaces()
    {
        Assert.Equal("a b  c d", Names.Clean("a\tb\r\nc\nd"));
        Assert.Equal("a b", Names.Clean("\na\u0001b\n"));
        Assert.Null(Names.Error("Hard\nMode", new[] { "Easy" }, TestTexts.English));
        Assert.Equal("Give it a name.", Names.Error("\n\u0007\t", Array.Empty<string>(), TestTexts.English));
    }

    [Fact]
    public void TakenIgnoresCase() =>
        Assert.Equal("That name is taken.", Names.Error("easy", new[] { "Easy" }, TestTexts.English));

    [Fact]
    public void FreeNameHasNoError() =>
        Assert.Null(Names.Error("Mine", new[] { "Easy" }, TestTexts.English));

    [Fact]
    public void FortyCharactersAllowedFortyOneCut()
    {
        Assert.Null(Names.Error(new string('a', 40), Array.Empty<string>(), TestTexts.English));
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
        // 37 + 2 + 1 = 40 units. Room for the suffix " 2" is 38 units, which would cut the emoji in half.
        var taken = new string('a', 37) + grin + "b";
        Assert.Equal(40, taken.Length);
        var result = Names.Unique(taken, new[] { taken });
        Assert.True(result.Length <= Names.MaxLength);
        Assert.Equal(new string('a', 37) + " 2", result);
        foreach (var ch in result)
        {
            Assert.False(char.IsSurrogate(ch));
        }
        // Clean keeps a whole emoji that fits and drops one that would be cut.
        Assert.Equal(new string('a', 38) + grin, Names.Clean(new string('a', 38) + grin));
        Assert.Equal(new string('a', 39), Names.Clean(new string('a', 39) + grin));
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
