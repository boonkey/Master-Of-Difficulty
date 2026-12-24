using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

public sealed class DifficultyStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mod-store-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _log = new();

    private string Folder => Path.Combine(_root, "MasterOfDifficulty");

    private DifficultyStore NewStore() => new(Folder, _log.Add);

    private static CustomDifficulty Custom(string id, string name, GameModeValues? v = null) =>
        new(id, name, new Difficulty(true, true, v ?? Presets.Normal));

    private static void AssertFileError(Action action)
    {
        var e = Record.Exception(action);
        Assert.True(e is IOException or UnauthorizedAccessException, "Expected a file error but got " + (e?.ToString() ?? "nothing"));
    }

    private string FileOf(string id) => Path.Combine(Folder, id + ".json");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            foreach (var f in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(f, FileAttributes.Normal);
            }
            Directory.Delete(_root, true);
        }
    }

    [Fact]
    public void MissingFolderIsEmptyAndSaveCreatesIt()
    {
        var s = NewStore();
        s.Load();
        Assert.Empty(s.Customs);
        Assert.Null(s.StarredId);
        Assert.Equal(0, s.UnreadableFiles);
        Assert.False(Directory.Exists(Folder));
        s.Save(Custom("a", "A"));
        Assert.True(File.Exists(FileOf("a")));
        Assert.Empty(Directory.GetFiles(Folder, "*.tmp"));
    }

    [Fact]
    public void CreateRenameMoveStarDeleteSurviveReload()
    {
        var s = NewStore();
        s.Load();
        s.Save(Custom("a", "Alpha"));
        s.Save(Custom("b", "Beta"));
        s.Save(Custom("c", "Gamma"));
        s.Save(Custom("b", "Beta renamed", Presets.Hard));
        s.Move("c", 0);
        s.SetStar("b");
        s.Save(Custom("d", "Delta"));
        s.Delete("a");

        var r = NewStore();
        r.Load();
        Assert.Equal(new[] { "c", "b", "d" }, r.Customs.Select(c => c.Id).ToArray());
        Assert.Equal("Beta renamed", r.Customs[1].Name);
        Assert.Equal(Presets.Hard, r.Customs[1].Difficulty.Values);
        Assert.Equal("b", r.StarredId);
        Assert.False(File.Exists(FileOf("a")));
        Assert.Equal(s.Customs, r.Customs);
    }

    [Fact]
    public void MoveClampsIndex()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        s.Save(Custom("b", "B"));
        s.Move("a", 99);
        Assert.Equal(new[] { "b", "a" }, s.Customs.Select(c => c.Id).ToArray());
        s.Move("a", -5);
        Assert.Equal(new[] { "a", "b" }, s.Customs.Select(c => c.Id).ToArray());
    }

    [Fact]
    public void CustomsMissingFromIndexComeAfterListedInNameOrder()
    {
        var s = NewStore();
        s.Save(Custom("a", "Zed"));
        s.Save(Custom("b", "Mid"));
        File.WriteAllText(FileOf("c"), DifficultyJson.ToFile(Custom("c", "beta")));
        File.WriteAllText(FileOf("d"), DifficultyJson.ToFile(Custom("d", "Alpha")));
        var r = NewStore();
        r.Load();
        Assert.Equal(new[] { "a", "b", "d", "c" }, r.Customs.Select(c => c.Id).ToArray());
    }

    [Fact]
    public void StarOnAPresetIsKeptAndSetStarOnlyWritesIndex()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        var before = File.ReadAllBytes(FileOf("a"));
        s.SetStar("hard");
        s.SetStar("hard");
        var r = NewStore();
        r.Load();
        Assert.Equal("hard", r.StarredId);
        Assert.Equal(before, File.ReadAllBytes(FileOf("a")));
        s.SetStar(null);
        r.Load();
        Assert.Null(r.StarredId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ broken")]
    [InlineData("{\"schema\":1,\"name\":\"X\",\"droughtEnabled\":true,\"badtideEnabled\":true,\"GameModeSpec\":{\"StartingAdults\":9}}")]
    [InlineData("{\"schema\":2,\"name\":\"X\",\"droughtEnabled\":true,\"badtideEnabled\":true,\"GameModeSpec\":{}}")]
    public void BadFileIsSkippedCountedAndUntouched(string content)
    {
        var s = NewStore();
        s.Save(Custom("good", "Good"));
        var bad = FileOf("bad");
        File.WriteAllText(bad, content);
        var bytes = File.ReadAllBytes(bad);
        var stamp = File.GetLastWriteTimeUtc(bad);

        var r = NewStore();
        r.Load();
        r.Save(Custom("other", "Other"));
        r.SetStar("good");
        r.Move("other", 0);
        r.Delete("other");

        Assert.Equal(1, r.UnreadableFiles);
        Assert.Equal(new[] { "good" }, r.Customs.Select(c => c.Id).ToArray());
        Assert.Equal(bytes, File.ReadAllBytes(bad));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(bad));
        Assert.Contains(_log, l => l.Contains("bad.json"));
    }

    [Fact]
    public void UnknownExtraFieldIsIgnored()
    {
        Directory.CreateDirectory(Folder);
        var json = DifficultyJson.ToFile(Custom("x", "X")).Replace("\"schema\": 1,", "\"schema\": 1, \"future\": {\"a\": [1]},");
        Assert.Contains("\"future\"", json);
        File.WriteAllText(FileOf("x"), json);
        var s = NewStore();
        s.Load();
        Assert.Equal(0, s.UnreadableFiles);
        Assert.Single(s.Customs);
    }

    [Fact]
    public void BrokenIndexFallsBackToNameOrderAndIsKeptAside()
    {
        var s = NewStore();
        s.Save(Custom("a", "Zed"));
        s.Save(Custom("b", "Abe"));
        var index = Path.Combine(Folder, "_index.json");
        File.WriteAllText(index, "{ not json");

        var r = NewStore();
        r.Load();
        Assert.Equal(new[] { "b", "a" }, r.Customs.Select(c => c.Id).ToArray());
        Assert.Equal("{ not json", File.ReadAllText(index));

        r.SetStar("a");
        Assert.Equal("{ not json", File.ReadAllText(Path.Combine(Folder, "_index.damaged.json")));
        var again = NewStore();
        again.Load();
        Assert.Equal("a", again.StarredId);
        Assert.Equal(new[] { "b", "a" }, again.Customs.Select(c => c.Id).ToArray());
    }

    [Theory]
    [InlineData("{\"schema\":1,\"order\":[\"a\",5],\"starred\":null}")]
    [InlineData("{\"schema\":1,\"order\":\"a\",\"starred\":null}")]
    [InlineData("{\"schema\":1,\"starred\":null}")]
    [InlineData("{\"schema\":1,\"order\":[\"a\",\"b\"]}")]
    [InlineData("{\"schema\":1,\"order\":[\"a\",\"b\"],\"starred\":5}")]
    public void IndexWithAWrongPartIsNotUsedAtAll(string index)
    {
        var s = NewStore();
        s.Save(Custom("a", "Zed"));
        s.Save(Custom("b", "Abe"));
        File.WriteAllText(Path.Combine(Folder, "_index.json"), index);

        var r = NewStore();
        r.Load();
        Assert.Equal(new[] { "b", "a" }, r.Customs.Select(c => c.Id).ToArray());
        Assert.Null(r.StarredId);
        Assert.Equal(new[] { "_index.json is not in the expected format; using name order." }, _log);
    }

    [Fact]
    public void DeletingStarredClearsStar()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        s.SetStar("a");
        s.Delete("a");
        Assert.Null(s.StarredId);
        var r = NewStore();
        r.Load();
        Assert.Null(r.StarredId);
        Assert.Empty(r.Customs);
    }

    [Fact]
    public void DuplicateNamesOnDiskGetNumberedInMemory()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FileOf("a"), DifficultyJson.ToFile(Custom("a", "Same")));
        File.WriteAllText(FileOf("b"), DifficultyJson.ToFile(Custom("b", "same")));
        var s = NewStore();
        s.Load();
        Assert.Equal(new[] { "Same", "same 2" }, s.Customs.Select(c => c.Name).ToArray());
        Assert.Contains("\"same\"", File.ReadAllText(FileOf("b")));
    }

    [Fact]
    public void FailedSaveThrowsAndKeepsOldFileAndMemory()
    {
        var s = NewStore();
        s.Save(Custom("a", "Old"));
        var bytes = File.ReadAllBytes(FileOf("a"));
        File.SetAttributes(FileOf("a"), FileAttributes.ReadOnly);

        AssertFileError(() => s.Save(Custom("a", "New", Presets.Hard)));
        Assert.Equal(bytes, File.ReadAllBytes(FileOf("a")));
        Assert.Equal("Old", s.Customs[0].Name);
        Assert.Empty(Directory.GetFiles(Folder, "*.tmp"));
    }

    [Fact]
    public void FailedDeleteThrowsAndKeepsMemory()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        File.SetAttributes(FileOf("a"), FileAttributes.ReadOnly);
        AssertFileError(() => s.Delete("a"));
        Assert.Single(s.Customs);
        Assert.True(File.Exists(FileOf("a")));
    }

    [Fact]
    public void FailedIndexWriteAfterDeleteIsLoggedNotThrown()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        s.Save(Custom("b", "B"));
        File.SetAttributes(Path.Combine(Folder, "_index.json"), FileAttributes.ReadOnly);
        s.Delete("a");
        Assert.False(File.Exists(FileOf("a")));
        Assert.Single(s.Customs);
        Assert.StartsWith("Could not update the index after deleting a: ", Assert.Single(_log));
        var r = NewStore();
        r.Load();
        Assert.Equal(new[] { "b" }, r.Customs.Select(c => c.Id).ToArray());
    }

    [Fact]
    public void FailedMoveThrowsAndKeepsOrder()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        s.Save(Custom("b", "B"));
        File.SetAttributes(Path.Combine(Folder, "_index.json"), FileAttributes.ReadOnly);
        AssertFileError(() => s.Move("b", 0));
        AssertFileError(() => s.SetStar("a"));
        Assert.Equal(new[] { "a", "b" }, s.Customs.Select(c => c.Id).ToArray());
        Assert.Null(s.StarredId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("..\\x")]
    [InlineData("C:\\x")]
    [InlineData("a:b")]
    [InlineData("_index")]
    [InlineData("a.")]
    public void BadIdsAreRejected(string id)
    {
        var s = NewStore();
        Assert.Throws<ArgumentException>(() => s.Save(Custom(id, "X")));
        Assert.Throws<ArgumentException>(() => s.Delete(id));
        Assert.False(Directory.Exists(Folder));
    }

    [Fact]
    public void LeftoverTempFilesAreNotDifficulties()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        File.WriteAllText(Path.Combine(Folder, "_tmp-1.tmp"), DifficultyJson.ToFile(Custom("t", "T")));
        File.WriteAllText(Path.Combine(Folder, "_tmp-2.json"), DifficultyJson.ToFile(Custom("t", "T")));
        var r = NewStore();
        r.Load();
        Assert.Equal(0, r.UnreadableFiles);
        Assert.Single(r.Customs);
    }

    [Fact]
    public void SavingOverAnUnreadableFileIsRefused()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FileOf("x"), "{ broken");
        var s = NewStore();
        s.Load();
        Assert.Throws<IOException>(() => s.Save(Custom("x", "X")));
        Assert.Equal("{ broken", File.ReadAllText(FileOf("x")));
    }

    [Fact]
    public void DeleteOfAnIdTheStoreDidNotLoadLeavesTheDiskAlone()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FileOf("bad"), "{ broken");
        var bytes = File.ReadAllBytes(FileOf("bad"));
        var s = NewStore();
        s.Load();
        s.Delete("bad");
        s.Delete("never-existed");
        Assert.Equal(bytes, File.ReadAllBytes(FileOf("bad")));
    }

    [Fact]
    public void SaveRejectsBlankNameBeforeTouchingTheDisk()
    {
        var s = NewStore();
        Assert.Throws<ArgumentException>(() => s.Save(Custom("a", "   ")));
        Assert.Throws<ArgumentException>(() => s.Save(Custom("a", "")));
        Assert.False(Directory.Exists(Folder));
        Assert.Empty(s.Customs);
    }

    [Fact]
    public void SaveStoresTheCleanedNameInMemoryAndOnDisk()
    {
        var s = NewStore();
        s.Save(Custom("a", new string('n', 41)));
        s.Save(Custom("b", "  padded  "));
        Assert.Equal(new string('n', 40), s.Customs[0].Name);
        Assert.Equal("padded", s.Customs[1].Name);
        var r = NewStore();
        r.Load();
        Assert.Equal(s.Customs, r.Customs);
        Assert.Contains("\"" + new string('n', 40) + "\"", File.ReadAllText(FileOf("a")));
        Assert.Equal(0, r.UnreadableFiles);
    }

    [Fact]
    public void ReplaceStepFailingKeepsOldFileMemoryAndLeavesNoTempFile()
    {
        var s = NewStore();
        s.Save(Custom("a", "Old"));
        var bytes = File.ReadAllBytes(FileOf("a"));
        // Open for reading and writing by others, but without delete sharing: an in-place write would
        // succeed and change the bytes, while replacing the file fails.
        using (var hold = new FileStream(FileOf("a"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            AssertFileError(() => s.Save(Custom("a", "New", Presets.Hard)));
        }
        Assert.Equal(bytes, File.ReadAllBytes(FileOf("a")));
        Assert.Equal("Old", s.Customs[0].Name);
        Assert.Equal(Presets.Normal, s.Customs[0].Difficulty.Values);
        Assert.Empty(Directory.GetFiles(Folder, "*.tmp"));
        Assert.Empty(Directory.GetFiles(Folder, "_tmp*"));
    }

    [Fact]
    public void NewSaveWithOnlyTheIndexWriteFailingLogsKeepsFileAndDoesNotThrow()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        File.SetAttributes(Path.Combine(Folder, "_index.json"), FileAttributes.ReadOnly);
        s.Save(Custom("b", "B"));
        Assert.True(File.Exists(FileOf("b")));
        Assert.Equal(2, s.Customs.Count);
        Assert.StartsWith("Could not update the order after saving a new difficulty: ", Assert.Single(_log));
        var r = NewStore();
        r.Load();
        Assert.Equal(new[] { "a", "b" }, r.Customs.Select(c => c.Id).ToArray());
    }

    // Two customs with a chosen order and star, then a store whose Load finds the index locked.
    private DifficultyStore StoreThatCouldNotReadTheIndex()
    {
        var s = NewStore();
        s.Save(Custom("a", "Zed"));
        s.Save(Custom("b", "Abe"));
        s.Move("a", 0);
        s.SetStar("b");
        var r = NewStore();
        using (new FileStream(Path.Combine(Folder, "_index.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            r.Load();
        }
        return r;
    }

    [Fact]
    public void IndexThatCouldNotBeReadIsNeverWritten()
    {
        var r = StoreThatCouldNotReadTheIndex();
        var index = Path.Combine(Folder, "_index.json");
        var bytes = File.ReadAllBytes(index);
        // The lock is gone, but this store never read the index, so it must not write one.
        Assert.Equal(new[] { "b", "a" }, r.Customs.Select(c => c.Id).ToArray());
        r.Save(Custom("c", "Mid"));
        Assert.True(File.Exists(FileOf("c")));
        AssertFileError(() => r.Move("a", 1));
        AssertFileError(() => r.SetStar("a"));
        Assert.Equal(new[] { "b", "a", "c" }, r.Customs.Select(c => c.Id).ToArray());
        Assert.Null(r.StarredId);
        r.Delete("c");
        Assert.False(File.Exists(FileOf("c")));
        r.Save(Custom("c", "Mid"));
        Assert.Equal(bytes, File.ReadAllBytes(index));
        Assert.False(File.Exists(Path.Combine(Folder, "_index.damaged.json")));
        Assert.Contains(_log, l => l.Contains("_index.json"));
    }

    [Fact]
    public void TheNextLoadThatReadsTheIndexMayWriteItAgain()
    {
        var r = StoreThatCouldNotReadTheIndex();
        r.Load();
        Assert.Equal(new[] { "a", "b" }, r.Customs.Select(c => c.Id).ToArray());
        Assert.Equal("b", r.StarredId);
        r.SetStar("a");
        var again = NewStore();
        again.Load();
        Assert.Equal("a", again.StarredId);
    }

    [Fact]
    public void ADifficultyFileThatCannotBeOpenedIsSkippedAndCounted()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        s.Save(Custom("b", "B"));
        var r = NewStore();
        using (new FileStream(FileOf("a"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            r.Load();
        }
        Assert.Equal(1, r.UnreadableFiles);
        Assert.Equal(new[] { "b" }, r.Customs.Select(c => c.Id).ToArray());
        Assert.StartsWith("Skipped a.json: ", Assert.Single(_log));
    }

    [Fact]
    public void ASecondDamagedIndexDoesNotOverwriteTheFirst()
    {
        var s = NewStore();
        s.Save(Custom("a", "A"));
        var index = Path.Combine(Folder, "_index.json");
        foreach (var damage in new[] { "first", "second" })
        {
            File.WriteAllText(index, damage);
            var r = NewStore();
            r.Load();
            r.SetStar("a");
        }
        Assert.Equal("first", File.ReadAllText(Path.Combine(Folder, "_index.damaged.json")));
        Assert.Equal("second", File.ReadAllText(Path.Combine(Folder, "_index.damaged2.json")));
    }
}
