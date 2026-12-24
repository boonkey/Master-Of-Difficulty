using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using MasterOfDifficulty.Core;
using Xunit;

namespace MasterOfDifficulty.Core.Tests.Localization;

// The source and the English file name the same keys. So a key is never built by joining strings.
public class KeyUsageTests
{
    private static readonly string Source = ReadSource();

    private static readonly HashSet<string> Ids =
        CsvFile.Read(Path.Combine(CsvFile.Folder, "enUS.csv")).Select(r => r.Id).ToHashSet();

    private static string ReadSource()
    {
        var src = Path.GetFullPath(Path.Combine(CsvFile.Folder, "..", ".."));
        var files = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(src, f).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));
        return string.Join("\n", files.Select(File.ReadAllText));
    }

    [Fact]
    public void EveryKeyInTheSourceExists()
    {
        var used = Regex.Matches(Source, @"\b(?:T|Plural|PluralRange|Ordinal)\(\s*""([^""]*)""").Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(used);
        Assert.Equal(Array.Empty<string>(), used.Where(k => !Ids.Contains(Texts.Prefix + k)).ToArray());
    }

    [Fact]
    public void EveryEnglishKeyIsUsed() =>
        Assert.Equal(Array.Empty<string>(), Ids.Where(id => !Source.Contains("\"" + id + "\"", StringComparison.Ordinal)
            && !Source.Contains("\"" + id.Substring(Texts.Prefix.Length) + "\"", StringComparison.Ordinal)).ToArray());

    [Fact]
    public void EveryInputLabelAndTipExists()
    {
        var game = typeof(GameKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (string)f.GetRawConstantValue()!).ToHashSet();
        var keys = InputCatalog.All.SelectMany(i => new[] { i.LabelKey, i.TipKey }).OfType<string>().ToList();
        Assert.Equal(Array.Empty<string>(), keys.Where(k => !Ids.Contains(k) && !game.Contains(k)).ToArray());
    }
}
