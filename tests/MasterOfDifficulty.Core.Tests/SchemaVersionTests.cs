using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

// Guards the "schema" key of every JSON the mod writes. See docs/json-versions.md.
public sealed class SchemaVersionTests : IDisposable
{
    // Change this only together with docs/json-versions.md and a new frozen sample in tests/golden.
    private const int ExpectedSchema = 1;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mod-schema-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _log = new();

    private string Folder => Path.Combine(_root, "MasterOfDifficulty");

    private DifficultyStore NewStore() => new(Folder, _log.Add);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    private static string Golden(string file)
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "tests", "golden", file)))
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!, "tests", "golden", file));
    }

    [Fact]
    public void CurrentSchemaIsPinned() => Assert.Equal(ExpectedSchema, DifficultyJson.Schema);

    [Fact]
    public void EveryWriterStampsTheCurrentSchema()
    {
        var c = new CustomDifficulty("a", "A", new Difficulty(true, true, Presets.Normal));
        Assert.Equal(DifficultyJson.Schema, (int)JObject.Parse(DifficultyJson.ToFile(c))["schema"]!);
        Assert.Equal(DifficultyJson.Schema, (int)JObject.Parse(DifficultyJson.Export("A", c.Difficulty))["schema"]!);

        var store = NewStore();
        store.Save(c);
        var index = JObject.Parse(File.ReadAllText(Path.Combine(Folder, "_index.json")));
        Assert.Equal(DifficultyJson.Schema, (int)index["schema"]!);
    }

    [Fact]
    public void SchemaIsTheFirstKey()
    {
        var c = new CustomDifficulty("a", "A", new Difficulty(true, true, Presets.Normal));
        Assert.Equal("schema", JObject.Parse(DifficultyJson.ToFile(c)).Properties().First().Name);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("2", false)]
    [InlineData("0", false)]
    [InlineData("1.0", false)]
    [InlineData("\"1\"", false)]
    [InlineData("null", false)]
    public void OnlyAnIntegerOfTheCurrentSchemaIsAccepted(string value, bool accepted)
    {
        var root = JObject.Parse("{\"schema\": " + value + "}");
        Assert.Equal(accepted, DifficultyJson.IsCurrentSchema(root["schema"]));
        Assert.False(DifficultyJson.IsCurrentSchema(new JObject()["schema"]));
    }

    [Theory]
    [InlineData("{\"order\":[\"a\"],\"starred\":null}")]
    [InlineData("{\"schema\":2,\"order\":[\"a\"],\"starred\":null}")]
    [InlineData("{\"schema\":1.0,\"order\":[\"a\"],\"starred\":null}")]
    [InlineData("{\"schema\":\"1\",\"order\":[\"a\"],\"starred\":null}")]
    public void IndexWithoutTheCurrentSchemaFallsBackToNameOrder(string index)
    {
        var s = NewStore();
        s.Save(new CustomDifficulty("a", "Zed", new Difficulty(true, true, Presets.Normal)));
        s.Save(new CustomDifficulty("b", "Abe", new Difficulty(true, true, Presets.Normal)));
        File.WriteAllText(Path.Combine(Folder, "_index.json"), index);

        var r = NewStore();
        r.Load();
        Assert.Equal(new[] { "b", "a" }, r.Customs.Select(c => c.Id).ToArray());
        Assert.Contains(_log, l => l.Contains("_index.json") && l.Contains("not in the expected format"));
    }

    [Fact]
    public void FrozenV1DifficultyFileStillLoads()
    {
        Assert.True(DifficultyJson.TryReadFile("golden", Golden("difficulty-v1.json"), out var c, out var problem), problem);
        Assert.Equal("Hardish too Hard", c.Name);
        Assert.Equal(9, c.Difficulty.Values.StartingAdults);
    }

    [Fact]
    public void WritingTheFrozenV1FileAgainGivesTheSameText()
    {
        var golden = Golden("difficulty-v1.json").ReplaceLineEndings("\n").TrimEnd();
        Assert.True(DifficultyJson.TryReadFile("golden", golden, out var c, out var problem), problem);
        Assert.Equal(golden, DifficultyJson.ToFile(c).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void FrozenV1FolderStillLoadsInOrder()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "golden.json"), Golden("difficulty-v1.json"));
        File.WriteAllText(Path.Combine(Folder, "_index.json"), Golden("index-v1.json"));

        var s = NewStore();
        s.Load();
        Assert.Equal(0, s.UnreadableFiles);
        Assert.Equal(new[] { "golden" }, s.Customs.Select(c => c.Id).ToArray());
        Assert.DoesNotContain(_log, l => l.Contains("_index.json"));
    }
}
