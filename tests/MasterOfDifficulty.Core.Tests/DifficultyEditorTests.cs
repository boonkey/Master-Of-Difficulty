using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MasterOfDifficulty.Core.Tests.Localization;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

public sealed class DifficultyEditorTests : IDisposable
{
    private const string SaveFailed = "Could not save. Your changes are still here.";
    private const string ChangeFailed = "Could not save the change.";

    private static readonly string[] DroughtError = { "Drought length: min is above max" };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mod-editor-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _log = new();

    private string Folder => Path.Combine(_root, "MasterOfDifficulty");

    private static readonly IReadOnlyList<Entry> PresetList = new[]
    {
        new Entry("easy", "Easy", true, new Difficulty(true, true, Presets.Easy)),
        new Entry("normal", "Normal", true, new Difficulty(true, true, Presets.Normal)),
        new Entry("hard", "Hard", true, new Difficulty(true, true, Presets.Hard)),
    };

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

    private static Difficulty Tweaked(int adults) =>
        new(true, true, Presets.Normal with { StartingAdults = adults });

    // Writes the given customs (and star) to disk, then opens a fresh store on them.
    private DifficultyStore StoreWith(string? star = null, params (string Id, string Name, Difficulty D)[] customs)
    {
        var seed = new DifficultyStore(Folder, _log.Add);
        foreach (var c in customs)
        {
            seed.Save(new CustomDifficulty(c.Id, c.Name, c.D));
        }
        if (star != null)
        {
            seed.SetStar(star);
        }
        var store = new DifficultyStore(Folder, _log.Add);
        store.Load();
        return store;
    }

    private static DifficultyEditor EditorOn(DifficultyStore store) => new(PresetList, "normal", store, TestTexts.English);

    private DifficultyEditor Editor(string? star = null, params (string Id, string Name, Difficulty D)[] customs) =>
        EditorOn(StoreWith(star, customs));

    private static int Value(DifficultyEditor e, string input) => InputCatalog.ByName(input).Get(e.Draft.Values);

    private static string FileOf(string folder, string id) => Path.Combine(folder, id + ".json");

    [Fact]
    public void ANameWithBracesIsShownAsTyped()
    {
        var notes = new List<string>();
        var e = Editor();
        e.Notified += notes.Add;
        Assert.True(e.NewCopy("{0}|{1}"));
        e.SetInput("StartingAdults", 3);
        Assert.True(e.Save());
        Assert.True(e.Rename("[drought] {0}|{1}"));
        Assert.True(e.Delete());
        Assert.Equal(new[] { "Created “{0}|{1}”.", "Saved.", "Renamed to “[drought] {0}|{1}”.", "Deleted “[drought] {0}|{1}”." }, notes);
    }

    [Fact]
    public void ADefaultThatIsNotAPresetIsRefused()
    {
        var store = StoreWith();
        Assert.Throws<ArgumentException>(() => new DifficultyEditor(PresetList, "nope", store, TestTexts.English));
    }

    [Fact]
    public void OpensOnStarred()
    {
        var e = Editor("mine", ("mine", "Mine", Tweaked(7)));
        Assert.Equal("mine", e.Selected.Id);
        Assert.Equal(Tweaked(7), e.Draft);
        Assert.Equal("mine", e.StarredId);
    }

    [Fact]
    public void OpensOnDefaultWithoutStar()
    {
        var e = Editor(null, ("mine", "Mine", Tweaked(7)));
        Assert.Equal("normal", e.Selected.Id);
        Assert.Equal("normal", e.Baseline.Id);
        Assert.Null(e.StarredId);
        Assert.False(e.IsDirty);
    }

    [Fact]
    public void StarOnMissingEntryFallsBackToDefault()
    {
        var e = Editor("gone", ("mine", "Mine", Tweaked(7)));
        Assert.Equal("normal", e.Selected.Id);
        Assert.Equal(Presets.Normal, e.Draft.Values);
    }

    [Fact]
    public void EditingMarksDirtyAndEditingBackClearsIt()
    {
        var e = Editor();
        var changes = 0;
        e.Changed += () => changes++;
        Assert.False(e.IsDirty);
        Assert.False(e.CanRevert);
        e.SetInput("StartingAdults", 12);
        Assert.True(e.IsDirty);
        Assert.True(e.CanRevert);
        Assert.True(e.CanSave);
        e.SetInput("StartingAdults", 9);
        Assert.False(e.IsDirty);
        Assert.False(e.CanSave);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void HalfTypedValueIsClamped()
    {
        var e = Editor();
        e.SetInput("FoodConsumption", 1);
        Assert.Equal(10, Value(e, "FoodConsumption"));
        e.SetInput("StartingAdults", -5);
        Assert.Equal(InputCatalog.ByName("StartingAdults").Min, Value(e, "StartingAdults"));
        e.SetInput("StartingAdults", int.MaxValue);
        Assert.Equal(InputCatalog.ByName("StartingAdults").Max, Value(e, "StartingAdults"));
        Assert.Empty(DifficultyRules.Errors(e.Draft, TestTexts.English));
    }

    [Fact]
    public void SetInputWithUnknownNameThrows()
    {
        var e = Editor();
        Assert.Throws<ArgumentException>(() => e.SetInput("NoSuchInput", 3));
        Assert.Throws<ArgumentException>(() => e.SetSwitch(HazardSwitch.None, false));
    }

    [Fact]
    public void EditedPresetNeverChangesPreset()
    {
        var e = Editor();
        e.SetInput("StartingAdults", 3);
        e.SetSwitch(HazardSwitch.Drought, false);
        Assert.Equal(Presets.Normal, e.Presets.Single(p => p.Id == "normal").Saved.Values);
        Assert.True(e.Presets.Single(p => p.Id == "normal").Saved.DroughtsOn);
        Assert.False(e.Save());
        Assert.Empty(e.Customs);
        Assert.False(Directory.Exists(Folder));
        e.Revert();
        Assert.Equal(PresetList[1].Saved, e.Draft);
    }

    [Fact]
    public void SaveIsDisabledWhileInvalid()
    {
        var e = Editor(null, ("mine", "Mine", Tweaked(7)));
        e.Select("mine");
        e.SetInput("MinDroughtDuration", 20);
        Assert.Equal(DroughtError, e.Errors);
        Assert.True(e.IsDirty);
        Assert.False(e.CanSave);
        Assert.True(e.CanRevert);
        Assert.False(e.Save());
        Assert.Equal(Tweaked(7), e.Customs.Single().Saved);
    }

    [Fact]
    public void StartIsRefusedWhileInvalid()
    {
        var e = Editor();
        e.SetInput("MinDroughtDuration", 20);
        Assert.False(e.CanStart);
        Assert.False(e.TryGetStart(out var values, out var untouched));
        Assert.Equal(Presets.Normal, values);
        Assert.Null(untouched);
        e.SetInput("MinDroughtDuration", 5);
        Assert.True(e.CanStart);
    }

    [Fact]
    public void PresetCannotBeDeletedOrRenamed()
    {
        var e = Editor();
        var changes = 0;
        var notes = new List<string>();
        e.Changed += () => changes++;
        e.Notified += notes.Add;
        Assert.False(e.CanDelete);
        Assert.False(e.CanRename);
        Assert.False(e.Delete());
        Assert.False(e.Rename("Whatever"));
        Assert.Equal(0, changes);
        Assert.Empty(notes);
        Assert.Equal("Normal", e.Selected.Name);
    }

    [Fact]
    public void SaveAsSelectsNewCustomAndLeavesPreset()
    {
        var e = Editor();
        var order = new List<string>();
        e.Changed += () => order.Add("changed");
        e.Notified += m => order.Add(m);
        e.SetInput("StartingAdults", 7);
        order.Clear();

        Assert.True(e.SaveAs("  Mine  "));

        var custom = e.Customs.Single();
        Assert.Equal("Mine", custom.Name);
        Assert.False(custom.IsPreset);
        Assert.Equal(32, custom.Id.Length);
        Assert.Equal(custom, e.Selected);
        Assert.Equal(7, custom.Saved.Values.StartingAdults);
        Assert.False(e.IsDirty);
        Assert.Equal(Presets.Normal, e.Presets.Single(p => p.Id == "normal").Saved.Values);
        Assert.Equal(new[] { "changed", "Saved as “Mine”. Normal is unchanged." }, order);

        var reloaded = new DifficultyStore(Folder, _log.Add);
        reloaded.Load();
        Assert.Equal(7, reloaded.Customs.Single().Difficulty.Values.StartingAdults);
    }

    [Fact]
    public void SaveAsWithAnInvalidDraftStillSavesIt()
    {
        // Only the screen keeps an invalid draft from being saved (CanSave); the editor command itself does not check.
        var e = Editor();
        e.SetInput("MinDroughtDuration", 20);
        e.SetInput("MaxDroughtDuration", 10);
        Assert.Equal(DroughtError, e.Errors);
        Assert.False(e.CanSave);

        Assert.True(e.SaveAs("Broken"));

        Assert.Equal("Broken", e.Selected.Name);
        Assert.Equal(new Range<int>(20, 10), e.Selected.Saved.Values.DroughtDuration);
    }

    [Fact]
    public void SaveAsRefusesBadNamesWithoutSideEffects()
    {
        var e = Editor(null, ("mine", "Mine", Tweaked(7)));
        var changes = 0;
        var notes = new List<string>();
        e.SetInput("StartingAdults", 3);
        e.Changed += () => changes++;
        e.Notified += notes.Add;
        Assert.False(e.SaveAs("   "));
        Assert.False(e.SaveAs("normal"));
        Assert.False(e.SaveAs("MINE"));
        Assert.False(e.NewCopy("Hard"));
        Assert.Equal(0, changes);
        Assert.Empty(notes);
        Assert.Single(e.Customs);
        Assert.Equal("normal", e.Selected.Id);
        Assert.Equal(3, e.Draft.Values.StartingAdults);
    }

    [Fact]
    public void NewCopyTakesDraftValues()
    {
        var e = Editor();
        var notes = new List<string>();
        e.Notified += notes.Add;
        e.SetInput("StartingWater", 55);
        e.SetSwitch(HazardSwitch.Badtide, false);
        Assert.True(e.NewCopy("Copy"));
        var copy = e.Customs.Single();
        Assert.Equal(copy, e.Selected);
        Assert.Equal(55, copy.Saved.Values.StartingWater);
        Assert.False(copy.Saved.BadtidesOn);
        Assert.False(e.IsDirty);
        Assert.Equal(new[] { "Created “Copy”." }, notes);
        Assert.Equal(Presets.Normal, e.Presets.Single(p => p.Id == "normal").Saved.Values);
    }

    [Fact]
    public void NewCopyIsAllowedWhileDraftHasErrors()
    {
        var e = Editor();
        e.SetInput("MinDroughtDuration", 20);
        Assert.True(e.NewCopy("Broken"));
        Assert.Equal("Broken", e.Selected.Name);
        Assert.Equal(DroughtError, e.Errors);
    }

    [Fact]
    public void SaveOnCustomWritesAndReports()
    {
        var e = Editor(null, ("mine", "Mine", Tweaked(7)));
        var notes = new List<string>();
        e.Select("mine");
        e.Notified += notes.Add;
        e.SetInput("StartingAdults", 4);
        Assert.True(e.Save());
        Assert.False(e.IsDirty);
        Assert.Equal(4, e.Selected.Saved.Values.StartingAdults);
        Assert.Equal(new[] { "Saved." }, notes);
        var reloaded = new DifficultyStore(Folder, _log.Add);
        reloaded.Load();
        Assert.Equal(4, reloaded.Customs.Single().Difficulty.Values.StartingAdults);
    }

    [Fact]
    public void RenameKeepsUnsavedEdits()
    {
        var e = Editor(null, ("mine", "Mine", Tweaked(7)));
        var notes = new List<string>();
        e.Select("mine");
        e.SetInput("StartingAdults", 2);
        e.Notified += notes.Add;
        Assert.True(e.Rename("  Better  "));
        Assert.Equal("Better", e.Selected.Name);
        Assert.Equal(2, e.Draft.Values.StartingAdults);
        Assert.True(e.IsDirty);
        Assert.Equal(7, e.Selected.Saved.Values.StartingAdults);
        Assert.Equal(new[] { "Renamed to “Better”." }, notes);
        var reloaded = new DifficultyStore(Folder, _log.Add);
        reloaded.Load();
        Assert.Equal("Better", reloaded.Customs.Single().Name);
        Assert.Equal(7, reloaded.Customs.Single().Difficulty.Values.StartingAdults);
    }

    [Fact]
    public void RenameAllowsOwnNameAndCaseChangeButNotOthers()
    {
        var e = Editor(null, ("a", "Alpha", Tweaked(7)), ("b", "Beta", Tweaked(6)));
        e.Select("a");
        Assert.Null(e.NameError("Alpha", true));
        Assert.Null(e.NameError("ALPHA", true));
        Assert.Equal("That name is taken.", e.NameError("Alpha", false));
        Assert.Equal("That name is taken.", e.NameError("beta", true));
        Assert.Equal("That name is taken.", e.NameError("Hard", true));
        Assert.Equal("Give it a name.", e.NameError("  ", true));
        var notes = new List<string>();
        e.Notified += notes.Add;
        Assert.True(e.Rename("ALPHA"));
        Assert.Equal("ALPHA", e.Selected.Name);
        Assert.False(e.Rename("Beta"));
        Assert.Equal("ALPHA", e.Selected.Name);
        Assert.Equal(new[] { "Renamed to “ALPHA”." }, notes);
    }

    [Fact]
    public void RenameToSameNameDoesNothing()
    {
        var e = Editor(null, ("a", "Alpha", Tweaked(7)));
        e.Select("a");
        var changes = 0;
        var notes = new List<string>();
        e.Changed += () => changes++;
        e.Notified += notes.Add;
        Assert.True(e.Rename("Alpha"));
        Assert.Equal(0, changes);
        Assert.Empty(notes);
    }

    [Fact]
    public void DeleteSelectsStarredElseDefault()
    {
        var e = Editor("b", ("a", "Alpha", Tweaked(7)), ("b", "Beta", Tweaked(6)));
        Assert.Equal("b", e.Selected.Id);
        e.Select("a");
        var notes = new List<string>();
        e.Notified += notes.Add;
        Assert.True(e.Delete());
        Assert.Equal("b", e.Selected.Id);
        Assert.Equal(Tweaked(6), e.Draft);
        Assert.Equal(new[] { "Deleted “Alpha”." }, notes);
        Assert.False(File.Exists(FileOf(Folder, "a")));

        // Deleting the starred one clears the star and falls back to the default.
        Assert.True(e.Delete());
        Assert.Equal("normal", e.Selected.Id);
        Assert.Null(e.StarredId);
        Assert.Empty(e.Customs);
    }

    [Fact]
    public void DeleteSelectsAStarredPresetOverTheDefault()
    {
        var e = Editor("hard", ("a", "Alpha", Tweaked(7)));
        e.Select("a");
        Assert.True(e.Delete());
        Assert.Equal("hard", e.Selected.Id);
    }

    [Fact]
    public void SwitchingOffAndOnKeepsTypedNumbers()
    {
        var e = Editor();
        e.SetInput("MinDroughtDuration", 6);
        e.SetInput("MaxDroughtDuration", 12);
        e.SetSwitch(HazardSwitch.Drought, false);
        Assert.False(e.Draft.DroughtsOn);
        Assert.Equal(6, Value(e, "MinDroughtDuration"));
        e.SetSwitch(HazardSwitch.Drought, true);
        Assert.True(e.Draft.DroughtsOn);
        Assert.Equal(6, Value(e, "MinDroughtDuration"));
        Assert.Equal(12, Value(e, "MaxDroughtDuration"));
    }

    [Fact]
    public void UntouchedPresetReportsItsId()
    {
        var e = Editor();
        Assert.True(e.TryGetStart(out var values, out var id));
        Assert.Equal("normal", id);
        Assert.Equal(Presets.Normal, values);
        e.Select("hard");
        Assert.True(e.TryGetStart(out _, out id));
        Assert.Equal("hard", id);
    }

    [Fact]
    public void EditedPresetIsNotReportedAsUntouched()
    {
        var e = Editor();
        e.SetInput("StartingAdults", 3);
        Assert.True(e.TryGetStart(out var values, out var id));
        Assert.Null(id);
        Assert.Equal(3, values.StartingAdults);
    }

    [Fact]
    public void CustomIsNeverReportedAsUntouchedPreset()
    {
        var e = Editor("mine", ("mine", "Mine", Tweaked(7)));
        Assert.True(e.TryGetStart(out var values, out var id));
        Assert.Null(id);
        Assert.Equal(7, values.StartingAdults);
    }

    [Fact]
    public void StartValuesAreEffective()
    {
        var e = Editor();
        e.SetSwitch(HazardSwitch.Drought, false);
        Assert.True(e.TryGetStart(out var values, out var id));
        Assert.Null(id);
        Assert.Equal(DifficultyRules.Effective(e.Draft), values);
        Assert.Equal(new Range<int>(0, 0), values.DroughtDuration);
        Assert.Equal(1f, values.ChanceForBadtide);
    }

    [Fact]
    public void FailedSaveKeepsDraftAndNotifies()
    {
        var e = Editor(null, ("mine", "Mine", Tweaked(7)));
        e.Select("mine");
        e.SetInput("StartingAdults", 3);
        var changes = 0;
        var notes = new List<string>();
        e.Changed += () => changes++;
        e.Notified += notes.Add;
        File.SetAttributes(FileOf(Folder, "mine"), FileAttributes.ReadOnly);

        Assert.False(e.Save());

        Assert.Equal(3, e.Draft.Values.StartingAdults);
        Assert.True(e.IsDirty);
        Assert.Equal(7, e.Selected.Saved.Values.StartingAdults);
        Assert.Equal(new[] { SaveFailed }, notes);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void FailedSaveAsKeepsDraftAndSelection()
    {
        var store = StoreWith();
        var e = EditorOn(store);
        e.SetInput("StartingAdults", 3);
        // A plain file where the folder should be makes every write fail.
        Directory.CreateDirectory(_root);
        File.WriteAllText(Folder, "in the way");
        var notes = new List<string>();
        e.Notified += notes.Add;

        Assert.False(e.SaveAs("Mine"));

        Assert.Equal("normal", e.Selected.Id);
        Assert.Equal(3, e.Draft.Values.StartingAdults);
        Assert.Empty(e.Customs);
        Assert.Equal(new[] { SaveFailed }, notes);
    }

    [Fact]
    public void FailedRenameKeepsOldName()
    {
        var e = Editor(null, ("mine", "Mine", Tweaked(7)));
        e.Select("mine");
        var notes = new List<string>();
        e.Notified += notes.Add;
        File.SetAttributes(FileOf(Folder, "mine"), FileAttributes.ReadOnly);
        Assert.False(e.Rename("Other"));
        Assert.Equal("Mine", e.Selected.Name);
        Assert.Equal(new[] { SaveFailed }, notes);
    }

    [Fact]
    public void FailedDeleteKeepsEntryAndSaysSo()
    {
        var e = Editor(null, ("mine", "Mine", Tweaked(7)));
        e.Select("mine");
        var notes = new List<string>();
        e.Notified += notes.Add;
        using var hold = new FileStream(FileOf(Folder, "mine"), FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.False(e.Delete());
        Assert.Equal("mine", e.Selected.Id);
        Assert.Single(e.Customs);
        Assert.Equal(new[] { ChangeFailed }, notes);
    }

    [Fact]
    public void FailedStarAndMoveReportAndKeepStoreState()
    {
        var e = Editor(null, ("a", "Alpha", Tweaked(7)), ("b", "Beta", Tweaked(6)));
        var notes = new List<string>();
        e.Notified += notes.Add;
        // Hold the index open so it cannot be replaced.
        using (var hold = new FileStream(Path.Combine(Folder, "_index.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            e.ToggleStar("a");
            e.Move("b", 0);
        }
        Assert.Null(e.StarredId);
        Assert.Equal(new[] { "a", "b" }, e.Customs.Select(c => c.Id));
        Assert.Equal(new[] { ChangeFailed, ChangeFailed }, notes);
    }

    [Fact]
    public void ImportErrorChangesNothing()
    {
        var e = Editor();
        e.SetInput("StartingAdults", 3);
        var changes = 0;
        var notes = new List<string>();
        e.Changed += () => changes++;
        e.Notified += notes.Add;
        Assert.Equal(ImportResult.NotAnExport, e.Import("not json"));
        Assert.Equal(ImportResult.NotAnExport, e.Import("{}"));
        Assert.Equal(ImportResult.NotAnExport, e.Import(""));
        Assert.Equal(0, changes);
        Assert.Empty(notes);
        Assert.Empty(e.Customs);
        Assert.Equal("normal", e.Selected.Id);
        Assert.Equal(3, e.Draft.Values.StartingAdults);
    }

    [Fact]
    public void ImportSavesSelectsAndNotifies()
    {
        var json = DifficultyJson.Export("Mine", Tweaked(7));

        var e = Editor(null, ("other", "Mine", Tweaked(5)));
        var order = new List<string>();
        e.Changed += () => order.Add("changed");
        e.Notified += order.Add;
        Assert.Equal(ImportResult.Imported, e.Import(json));
        Assert.Equal(new[] { "changed", "Imported “Mine 2”." }, order);
        Assert.Equal("Mine 2", e.Selected.Name);
        Assert.False(e.Selected.IsPreset);
        Assert.Equal(7, e.Selected.Saved.Values.StartingAdults);
        Assert.Equal(2, e.Customs.Count);
        Assert.False(e.IsDirty);
    }

    [Fact]
    public void ImportFailureOnDiskNotifiesAndReturnsNotSaved()
    {
        var e = EditorOn(StoreWith());
        var json = e.Export();
        Directory.CreateDirectory(_root);
        File.WriteAllText(Folder, "in the way");
        var notes = new List<string>();
        e.Notified += notes.Add;
        Assert.Equal(ImportResult.NotSaved, e.Import(json));
        Assert.Empty(e.Customs);
        Assert.Equal("normal", e.Selected.Id);
        Assert.Equal(new[] { SaveFailed }, notes);
    }

    [Fact]
    public void ExportUsesSelectedNameAndDraft()
    {
        var e = Editor();
        e.SetInput("StartingAdults", 3);
        Assert.Equal(DifficultyJson.Export("Normal", e.Draft), e.Export());
    }

    [Fact]
    public void IndexOfCustomIsThePlaceInTheList()
    {
        var e = Editor(null, ("a", "Alpha", Tweaked(1)), ("b", "Beta", Tweaked(2)));
        Assert.Equal(1, e.IndexOfCustom("b"));
        e.Move("b", 0);
        Assert.Equal(0, e.IndexOfCustom("b"));
        Assert.Equal(-1, e.IndexOfCustom(e.Presets[0].Id));
    }

    [Fact]
    public void MoveClampsIndex()
    {
        var e = Editor(null, ("a", "Alpha", Tweaked(1)), ("b", "Beta", Tweaked(2)), ("c", "Gamma", Tweaked(3)));
        var changes = 0;
        e.Changed += () => changes++;
        e.Move("c", -10);
        Assert.Equal(new[] { "c", "a", "b" }, e.Customs.Select(c => c.Id));
        e.Move("c", 99);
        Assert.Equal(new[] { "a", "b", "c" }, e.Customs.Select(c => c.Id));
        Assert.Equal(2, changes);
        e.Move("c", 99);
        e.Move("unknown", 0);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void ToggleStarSetsClearsAndTellsWhere()
    {
        var e = Editor(null, ("a", "Alpha", Tweaked(1)));
        var order = new List<string>();
        e.Changed += () => order.Add("changed");
        e.Notified += order.Add;
        e.ToggleStar("a");
        Assert.Equal("a", e.StarredId);
        e.ToggleStar("a");
        Assert.Null(e.StarredId);
        e.ToggleStar("hard");
        Assert.Equal("hard", e.StarredId);
        Assert.Equal(new[]
        {
            "changed", "“Alpha” will be selected when this screen opens.",
            "changed", "No starred difficulty: the screen opens on Normal.",
            "changed", "“Hard” will be selected when this screen opens.",
        }, order);
        Assert.Throws<ArgumentException>(() => e.ToggleStar("nope"));
    }

    [Fact]
    public void SelectDiscardsDraftAndRaisesChangedOnce()
    {
        var e = Editor(null, ("a", "Alpha", Tweaked(1)));
        var changes = 0;
        e.SetInput("StartingAdults", 3);
        e.Changed += () => changes++;
        e.Select("a");
        Assert.Equal(1, changes);
        Assert.Equal(Tweaked(1), e.Draft);
        Assert.False(e.IsDirty);
        e.Select("a");
        Assert.Equal(1, changes);
        Assert.Throws<ArgumentException>(() => e.Select("nope"));
    }

    [Fact]
    public void RevertOnACustomRestoresItsSavedValues()
    {
        var e = Editor("mine", ("mine", "Mine", Tweaked(7)));
        e.SetInput("StartingAdults", 3);
        e.Revert();
        Assert.False(e.IsDirty);
        Assert.Equal(Tweaked(7), e.Draft);
    }

    [Fact]
    public void SuggestedNamesAreUniqueAndShort()
    {
        var e = Editor(null, ("a", "Copy of Normal", Tweaked(1)));
        Assert.Equal("Copy of Normal 2", e.SuggestCopyName());
        Assert.Equal("Normal (custom)", e.SuggestSaveAsName());
        Assert.True(e.SaveAs("Normal (custom)"));
        e.Select("normal");
        Assert.Equal("Normal (custom) 2", e.SuggestSaveAsName());

        var longName = new string('x', 40);
        var f = Editor(null, ("l", longName, Tweaked(1)));
        f.Select("l");
        Assert.True(f.SuggestCopyName().Length <= 40);
        Assert.Null(f.NameError(f.SuggestCopyName(), false));
    }

    [Fact]
    public void SettingTheSameValueRaisesNothing()
    {
        var e = Editor();
        var changes = 0;
        e.Changed += () => changes++;
        e.SetInput("StartingAdults", 9);
        e.SetSwitch(HazardSwitch.Drought, true);
        Assert.Equal(0, changes);
    }
}
