# Master Of Difficulty Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace Timberborn's new-game difficulty screen with one that shows what the settings do and keeps the player's own difficulties.

**Architecture:** `MasterOfDifficulty.Core` holds all logic (values, validation, weather maths, texts, storage, editing state) with no Unity or game types. `MasterOfDifficulty` is the mod: a Harmony prefix opens our panel, and a thin UI Toolkit layer draws the Core state. Text and number inputs are taken from the game's own templates, because those types are internal.

**Tech Stack:** C# / netstandard2.1, Bindito, Harmony, UI Toolkit, the game's own Newtonsoft.Json; xUnit on net8.0.

**Spec:** `docs/CONCEPT.md` and `docs/mockup/index.html` (the mockup wins). Game facts: `docs/HANDOFF.md`. Hooks for testing: `docs/QA-PLAN.md` section 4.

## Global Constraints

- Game 1.1.2.9 (Unity 6000.5), mod targets `netstandard2.1`. Harmony mod required: id `Harmony`, minimum `2.3.3`.
- Never commit decompiled game code (`.reference/` is gitignored) or copy game/Harmony/Newtonsoft DLLs into the mod folder.
- Same ranges and rules as `CustomNewGameModeController`; never start a game the stock screen would reject.
- Any failure before our panel is pushed must lead to the stock screen, with the reason logged.
- Every log line starts with `[MasterOfDifficulty] `.
- Customs live in `<UserDataFolder.Folder>/MasterOfDifficulty/`, one JSON file each, `schema: 1`. `-modDataDir <path>` overrides the folder.
- Every interactive control and displayed value has a stable `name`. Number fields and switches keep the stock names (`MinDroughtDuration`, `DroughtEnabled`, ...).
- Copy comes verbatim from the mockup. English only in v1, except what the game already translates (preset names, Back, Start, Tutorial).
- All number formatting and parsing uses `CultureInfo.InvariantCulture`.
- Draw with plain `VisualElement`s positioned in percent, as the mockup does. `Painter2D` only for icons (star, pencil, grip, bulb).
- **Never start Timberborn, and never write to `Documents\Timberborn`** (not even to install the mod): another session is using the game, and it loads every mod it finds there. Builds go to `src/MasterOfDifficulty/bin/dist/` only.
- Read-only references, outside this worktree: `REF` = `C:\Users\dansh\OneDrive\Documents\GitHub\Timberborn Mods\Master Of Difficulty`. Use `REF\.reference\` (decompiled game code), `REF\docs\HANDOFF.md`, `REF\docs\CONCEPT.md`, `REF\spikes\SwapTest\`. Change nothing there. More game code can be decompiled into a temp folder with the command in HANDOFF.md.
- Work only in the worktree and on the branch named in your dispatch. Touch only the files your task lists.

## Review Focus

1. **Huge numbers** (a 2,000,000,000-day drought; the stock screen has no upper limit on days): the screen stays responsive with no overflow, and the depth gauge does not create millions of marks. -> Task 2, Task 10.
2. **Start or Enter while a number is half typed** (`1` on the way to `13`, or an emptied box): only values inside the allowed range reach the game. -> Task 4.
3. **40-character names that collide once a number is added**: the new name is still unique and at most 40 characters, and an emoji is never cut in half. -> Task 3.
4. **Windows set to a comma-decimal or right-to-left language**: files and displayed numbers still use `0.38`. -> Task 3.
5. **The customs folder cannot be written** (OneDrive lock, read-only): the player sees an error and their edits stay on screen. -> Task 4.

## File Structure

```
MasterOfDifficulty.sln
src/MasterOfDifficulty.Core/
  IsExternalInit.cs        shim for records on netstandard2.1
  GameModeValues.cs        the 19 values, IntRange, FloatRange, Difficulty
  InputCatalog.cs          the 24 number inputs: label, group, limits, get/set in display units
  DifficultyRules.cs       Effective, Errors, Clamp
  WeatherModel.cs          exact weather distribution
  WeatherStats.cs          tiles, timeline, limits; cached
  WeatherTexts.cs          every generated sentence
  Names.cs                 name validation, unique names
  DifficultyJson.cs        file and export format
  DifficultyStore.cs       folder of customs, order, star
  DifficultyEditor.cs      selection, draft, all commands
src/MasterOfDifficulty/
  MasterOfDifficulty.csproj, manifest.json
  ModStarter.cs, ModLog.cs, MainMenuConfigurator.cs, ShowParametersPanelPatch.cs
  GameModeMapper.cs        GameModeSpec <-> GameModeValues, field-set check
  DifficultyPanel.cs       IPanelController, composition, refresh
  StockInputs.cs           inputs and buttons borrowed from game templates
  Ui.cs                    colours and element helpers
  Icons.cs, Dialogs.cs, SidePanel.cs, HeadPanel.cs, SettingsForm.cs,
  StatTiles.cs, TimelineView.cs, LengthCharts.cs, HelpDialogs.cs
tests/MasterOfDifficulty.Core.Tests/
tests/golden/              export.js, serve.py, weather.json, texts.json
```

---

### Task 1: Solution, values and rules

**Files:**
- Create: the solution, both `.csproj` files, `IsExternalInit.cs`, `GameModeValues.cs`, `InputCatalog.cs`, `DifficultyRules.cs`
- Test: `tests/MasterOfDifficulty.Core.Tests/{Presets,DifficultyRulesTests,InputCatalogTests}.cs`

**Interfaces (produces):**
```csharp
public readonly record struct IntRange(int Min, int Max);
public readonly record struct FloatRange(float Min, float Max);
public sealed record GameModeValues { /* 19 init properties, named and typed as in GameModeSpec, ranges as above */ }
public sealed record Difficulty(bool DroughtsOn, bool BadtidesOn, GameModeValues Values);

public enum InputGroup { Weather, Population, Resources, Other }
public enum HazardSwitch { None, Drought, Badtide }
public sealed class InputDef {
  public string Name;              // stock name: "StartingAdults", "MinDroughtDuration", ...
  public string SettingKey;        // GameModeSpec property: "DroughtDuration"
  public string Label; public string? Tip;
  public InputGroup Group; public int Column;   // 0 or 1
  public HazardSwitch Switch; public bool IsPercent; public int Min; public int Max;
  public Func<GameModeValues,int> Get; public Func<GameModeValues,int,GameModeValues> With; }
public static class InputCatalog { public static IReadOnlyList<InputDef> All; public static InputDef ByName(string name); }

public static class DifficultyRules {
  public static GameModeValues Effective(Difficulty d);
  public static IReadOnlyList<string> Errors(Difficulty d);        // mockup errors()
  public static IReadOnlyCollection<string> InvalidInputs(Difficulty d); // names of both ends of each bad range
  public static GameModeValues Clamp(GameModeValues v); }
```

- [ ] **Step 1: Create the projects.** Core: netstandard2.1, nullable, references `$(Managed)\Newtonsoft.Json.dll` with `Private=false`. Tests: net8.0, packages `Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio` (first restore downloads them from nuget.org), same Newtonsoft DLL with `Private=true`. Reuse the spike's `SteamApps`/`Managed` properties in a root `Directory.Build.props`.
- [ ] **Step 2: Write failing tests.** `Presets.cs` holds Easy, Normal, Hard copied from the mockup's `STOCK`.
```csharp
[Fact] void Has24InputsWithStockNames()      // Count == 24, all names distinct
[Theory] // ranges
[InlineData("StartingAdults",1,250)] [InlineData("StartingChildren",0,250)]
[InlineData("MinAdultAgeProgress",0,100)] [InlineData("MaxChildAgeProgress",0,100)]
[InlineData("FoodConsumption",10,1000)] [InlineData("WaterConsumption",10,1000)]
[InlineData("StartingFood",0,999999)] [InlineData("StartingWater",0,999999)]
[InlineData("MinTemperateWeatherDuration",3,int.MaxValue)] [InlineData("MaxDroughtDuration",0,int.MaxValue)]
[InlineData("ChanceForBadtide",0,100)] [InlineData("InjuryChance",0,1000)] [InlineData("DemolishableRecoveryRate",0,100)]
void Limits(string name,int min,int max)
[Fact] void EveryPercentRoundTrips()          // 0..1000 on InjuryChance: Get(With(v,p)) == p
[Fact] void DroughtsOffZeroesThree()          // duration (0,0), multiplier 0, cycles 0; chance becomes 1
[Fact] void BadtidesOffZeroesFive()           // duration, multiplier, cycles, gate, chance all 0
[Fact] void BothOff()                         // chance 0, both durations (0,0)
[Fact] void MinAboveMaxIsAnErrorForAllFiveRanges() // e.g. "Drought length: min is above max"
[Fact] void EqualMinAndMaxIsFine()
[Fact] void SwitchedOffRangeIsNotAnError()
[Fact] void ClampPullsEveryValueIntoItsLimits()
[Fact] void ClampTreatsNaNAsMinimum()
```
- [ ] **Step 3: Run** `dotnet test`. Expected: compile failure, then failing tests.
- [ ] **Step 4: Implement.** Labels, tips, groups and columns from the mockup's `GROUPS`. Percent get: `(int)Math.Round(v * 100f)`; set: `p / 100f` (as the stock controller). `Effective` mirrors `CustomNewGameModeController.GetGameMode`. `Clamp` changes only values outside their limits and leaves min-above-max alone.
- [ ] **Step 5: Run** `dotnet test`. Expected: all pass.
- [ ] **Step 6: Commit** `feat(core): difficulty values, limits and stock rules`.

### Task 2: Weather maths

**Files:**
- Create: `WeatherModel.cs`, `WeatherStats.cs`, `tests/golden/{serve.py,export.js,weather.json,texts.json}`
- Test: `WeatherGoldenTests.cs`, `WeatherSimulationTests.cs`, `WeatherEdgeTests.cs`

**Interfaces (produces):** a direct port of the mockup's functions; same meaning, C# names.
```csharp
public enum Hazard { Drought = 1, Badtide = 2 }
public readonly record struct Length(double Min, double Max, double Avg);             // lenAt
public sealed record HazardShare(double Mass, double Avg, double Min, double Max, int OccLo, int OccMed, int OccHi);
public sealed record Cycle(int Number, double BadtideChance, HazardShare Drought, HazardShare Badtide, double TemperateAvg, double HazardAvg);
public sealed record TimelineCycle(Cycle Cycle, double Start, double HazardStart, double End, double HazardStartLo, double HazardStartHi, double EndLo, double EndHi);
public readonly record struct Occurrence(double Mass, int? Lo, int? Med, int? Hi);    // when()
public readonly record struct StreakLimit(bool Never, bool Endless, int? Half, int? Stop);
public sealed class WeatherModel { public WeatherModel(GameModeValues v); public IReadOnlyList<Cycle> Cycles; public int Horizon;
  public Length LengthOf(Hazard h, int k); public Occurrence When(Hazard h, int k); }
public sealed class WeatherStats {
  public static WeatherStats For(GameModeValues effective);   // caches the last 40
  public const int Days = 300;
  // Model, Timeline, LongestDry, LongestDrought, LongestBadtide, WaterNeeded, Depth, FirstCycle,
  // SettledTemperateAvg, SettledHazardAvg, SettledCycle (int?), LongRunShare, FirstBadtideCycle (int?),
  // FirstBadtideChance, FirstBadtideLength, SafeMin (double?), SafeAvg (double?), DroughtStreak, BadtideStreak
}
```

- [ ] **Step 1: Export golden values from the mockup.** `serve.py` serves `docs/mockup` plus `/export.js` on 127.0.0.1:8766 and writes the body of `POST /golden` to `weather.json`. The server also serves `/golden.html`: the mockup with `export.js` added at the end. Open it with headless Edge (`msedge --headless=new --user-data-dir=<temp folder>`), not with the in-app browser. `export.js` builds the 3 presets plus 200 random modes (mulberry32, seed 20261218, values inside Task 1 limits, days up to 40, both switches varied), passes each through the page's `effective` and `stats`, and posts every number in `WeatherStats` except `Model`, plus the first 16 lengths and `when` results for each hazard. For the presets and the first 20 random modes it also posts the visible text of the tiles, every timeline tip, the bar tips and notes of both length charts, the help table and the tip dialog, saved as `texts.json` (Task 5 uses it). The page's functions are global, its constants are not.
- [ ] **Step 2: Write failing tests.**
```csharp
[Theory, MemberData(nameof(Golden))] void MatchesMockup(...)   // every number within 1e-6; nulls match nulls
[Fact] void EasyFirstBadtideChanceIs70Percent()                // 0.70 +- 0.005 in cycle 6
[Fact] void AgreesWithIndependentSimulation()                  // Easy, Normal, Hard, 200,000 games of 30 cycles, fixed seeds:
                                                               // badtide share per cycle within 0.01, average dry length within 0.05 days
[Theory] void EdgesFinishWithFiniteNumbers(...)                // chance 0, .01, .99, 1; zero-length droughts; handicap cycles 0 and int.MaxValue;
                                                               // gate 0 and int.MaxValue; durations int.MaxValue. Each under 1 s, no NaN or infinity
```
  The simulation is written from `.reference/Timberborn.HazardousWeatherSystem` (randomizer, history, helper, weather classes), not from the mockup, and lives in the test project in our own words.
- [ ] **Step 3: Run** `dotnet test --filter Weather`. Expected: FAIL.
- [ ] **Step 4: Implement the port.** Cast to `float` exactly where the mockup calls `Math.fround`. Use `double`/`long` for day counts and for every `c + 1`, `n + 1` and `Min + Max` so `int.MaxValue` cannot overflow.
- [ ] **Step 5: Run.** Expected: all pass. If the simulation disagrees with the mockup, stop and report it: the mockup's numbers would be wrong.
- [ ] **Step 6: Commit** `feat(core): exact weather model`.

### Task 3: Names, files and import/export

**Files:**
- Create: `Names.cs`, `DifficultyJson.cs`, `DifficultyStore.cs`
- Test: `NamesTests.cs`, `DifficultyJsonTests.cs`, `DifficultyStoreTests.cs` (each in its own temp folder)

**Interfaces (produces):**
```csharp
public static class Names { public const int MaxLength = 40;
  public static string? Error(string name, IEnumerable<string> others);   // "Give it a name." | "That name is taken." | null
  public static string Unique(string wanted, IEnumerable<string> taken); }
public sealed record CustomDifficulty(string Id, string Name, Difficulty Difficulty);
public static class DifficultyJson {
  public static string Export(string name, Difficulty d);                 // indented, mockup shape, Values = Effective
  public static bool TryImport(string json, GameModeValues fallback, out string name, out Difficulty d);
  public static string ToFile(CustomDifficulty c);                        // same shape, but Values unmodified so switched-off numbers survive
  public static bool TryReadFile(string id, string json, out CustomDifficulty c, out string problem); }
public sealed class DifficultyStore {
  public DifficultyStore(string folder, Action<string> log);
  public IReadOnlyList<CustomDifficulty> Customs; public string? StarredId; public int UnreadableFiles;
  public void Load();
  public void Save(CustomDifficulty c); public void Delete(string id);    // throw IOException/UnauthorizedAccessException; memory unchanged on failure
  public void Move(string id, int toIndex); public void SetStar(string? id); }
```
JSON shape: `{ "schema": 1, "name", "droughtEnabled", "badtideEnabled", "GameModeSpec": { the 19, ranges as {"Min","Max"} } }`.

Decisions: file name is `<guid>.json`, so names never reach the file system. `_index.json` holds `{schema, order, starred}`. Writes go to a temp file in the same folder, then replace. Files that are broken, missing a setting, of the wrong type, non-finite or of a newer schema are skipped, logged, counted, and never written to. Out-of-range values are clamped on read and import. Import fills missing settings from `fallback`, as the mockup does.

- [ ] **Step 1: Write failing tests.**
```csharp
// Names
Error("", ..) and Error("   ", ..) == "Give it a name."; Error("easy", ["Easy"]) == "That name is taken."
[Fact] void FortyCharactersAllowedFortyOneCut()
[Fact] void UniqueAddsNumber()                    // "Copy of Normal" taken -> "Copy of Normal 2"
[Fact] void UniqueStaysWithin40WhenLongNamesCollide()  // 40 x 'a' taken -> 38 x 'a' + " 2"
[Fact] void UniqueNeverSplitsAnEmoji()
// Json
[Fact] void ExportThenImportIsEqual()
[Fact] void FileKeepsSwitchedOffNumbers()
[Fact] void CommaDecimalCultureStillWritesDots()  // de-DE and he-IL: contains "0.38", reads back equal
[Theory] void RejectsBadImport(...)               // "", "[]", "{}", "nope", StartingAdults as text, NaN, Infinity
[Fact] void ImportClampsOutOfRange()              // StartingAdults 9999 -> 250
[Fact] void ImportKeepsMinAboveMaxAsAnError()     // DifficultyRules.Errors not empty
// Store
[Fact] void MissingFolderIsEmptyAndSaveCreatesIt()
[Fact] void CreateRenameMoveStarDeleteSurviveReload()
[Theory] void BadFileIsSkippedCountedAndUntouched(...) // empty, broken, missing setting, schema 2; bytes unchanged, others load
[Fact] void UnknownExtraFieldIsIgnored()
[Fact] void BrokenIndexFallsBackToNameOrderAndIsKeptAside() // renamed _index.damaged.json before a new one is written
[Fact] void DeletingStarredClearsStar()
[Fact] void DuplicateNamesOnDiskGetNumberedInMemory()
[Fact] void FailedSaveThrowsAndKeepsOldFileAndMemory()  // read-only target
```
- [ ] **Step 2: Run** `dotnet test`. Expected: new tests FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run.** Expected: all pass.
- [ ] **Step 5: Commit** `feat(core): save, load, import and export difficulties`.

### Task 4: Editing state

**Files:** Create `DifficultyEditor.cs`; test `DifficultyEditorTests.cs`.

**Interfaces:**
- Consumes: Tasks 1 and 3.
- Produces (the UI calls only this):
```csharp
public sealed record Entry(string Id, string Name, bool IsPreset, Difficulty Saved);
public sealed class DifficultyEditor {
  public DifficultyEditor(IReadOnlyList<Entry> presets, string defaultPresetId, DifficultyStore store);
  public IReadOnlyList<Entry> Presets, Customs; public Entry Selected; public Entry Baseline; // default preset
  public Difficulty Draft; public bool IsDirty; public IReadOnlyList<string> Errors;
  public bool CanSave, CanRevert, CanDelete, CanRename, CanStart; public string? StarredId;
  public event Action Changed; public event Action<string> Notified;   // toasts and storage errors
  public void Select(string id);                 // discards the draft; the UI asks first when IsDirty
  public void SetInput(string inputName, int value); public void SetSwitch(HazardSwitch s, bool on);
  public void Revert(); public bool Save(); public bool SaveAs(string name); public bool NewCopy(string name);
  public bool Rename(string name); public bool Delete(); public bool Import(string json); public string Export();
  public void Move(string id, int toIndex); public void ToggleStar(string id);
  public string SuggestCopyName(); public string SuggestSaveAsName(); public string? NameError(string name, bool renaming);
  public bool TryGetStart(out GameModeValues values, out string? untouchedPresetId); }
```
Rules: opens on the starred entry, else the default preset. `SetInput` clamps before storing, so the draft is always in range. `TryGetStart` is false while `Errors` is not empty; `untouchedPresetId` is set when an original is started unedited. Rename stores the name only and leaves unsaved value edits alone. Storage failures raise `Notified` with `Could not save. Your changes are still here.` and return false.

- [ ] **Step 1: Write failing tests.**
```csharp
OpensOnStarred, OpensOnDefaultWithoutStar, StarOnMissingEntryFallsBackToDefault,
EditingMarksDirtyAndEditingBackClearsIt, HalfTypedValueIsClamped /* SetInput("FoodConsumption",1) -> 10 */,
EditedPresetNeverChangesPreset, SaveIsDisabledWhileInvalid, StartIsRefusedWhileInvalid, PresetCannotBeDeletedOrRenamed,
SaveAsSelectsNewCustomAndLeavesPreset, NewCopyTakesDraftValues, RenameKeepsUnsavedEdits,
DeleteSelectsStarredElseDefault, SwitchingOffAndOnKeepsTypedNumbers,
UntouchedPresetReportsItsId, EditedPresetDoesNot, StartValuesAreEffective,
FailedSaveKeepsDraftAndNotifies, ImportErrorChangesNothing, MoveClampsIndex
```
  Toast texts come from the mockup, for example `Saved as “{name}”. {original} is unchanged.`
- [ ] **Step 2: Run.** Expected: FAIL. **Step 3: Implement. Step 4: Run.** Expected: all pass.
- [ ] **Step 5: Commit** `feat(core): difficulty editing state`.

### Task 5: Texts

**Files:** Create `src/MasterOfDifficulty.Core/WeatherTexts.cs`; test `WeatherTextsTests.cs`.

**Interfaces:**
- Consumes: `WeatherStats`, `WeatherModel` (Task 2), and `tests/golden/texts.json` exported in Task 2.
- Produces: `public static class WeatherTexts`. Plain text, no HTML. `baselineName` is the default preset's displayed name, where the mockup says `Normal`.
```csharp
string Number(double n);  string Percent(double share);  string Ordinal(int n);  string Range(Length l);
string LongestDry(WeatherStats s);                                         // "Longest drought: 9 days (badtide 8)."
string DepthCompared(WeatherStats s, WeatherStats b, string baselineName);
string SettledTitle(WeatherStats s);  string SettledTip(WeatherStats s);
string HazardMix(double badtideShare);                                     // "60% drought, 40% badtide"
string CycleCompared(double wet, double dry, double baseWet, double baseDry, string baselineName);
string SafeDaysDetail(WeatherStats s);  string SafeDaysCompared(WeatherStats s, WeatherStats b, string baselineName);
string TemperateTip(TimelineCycle c);  string HazardTip(TimelineCycle c);
string LengthTip(Hazard h, int k, WeatherStats s);
IReadOnlyList<string> StreakTips(GameModeValues v, WeatherStats s);  string EarlyLengthsTip(GameModeValues v, WeatherStats s);
sealed record HelpRow(string Cycle, string From, string Days, string DryFrom, string DryDays, string Hazards);
IReadOnlyList<HelpRow> HelpRows(WeatherStats s);
```

- [ ] **Step 1: Write failing tests** that compare every method with `texts.json` exactly, for the 3 presets and 20 random modes, with `baselineName` = `Normal`. Add `Ordinal` for 1, 2, 3, 11, 12, 13, 21, 111 and `Number(0.05) == "0.1"`.
- [ ] **Step 2: Run** `dotnet test --filter WeatherTexts`. Expected: FAIL.
- [ ] **Step 3: Implement** from the mockup's `renderStats`, `cycleTile`, `renderTimeline`, `renderWeatherViz`, `showTip`, `showHelp`. JavaScript's `Math.round` rounds halves up; C#'s does not, so use `Math.Floor(x + 0.5)`.
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat(core): weather texts`.

### Task 6: The mod project, frame and start

**Files:**
- Create in `src/MasterOfDifficulty/`: `MasterOfDifficulty.csproj`, `manifest.json`, `ModStarter.cs`, `ModLog.cs`, `MainMenuConfigurator.cs`, `ShowParametersPanelPatch.cs`, `GameModeMapper.cs`, `DifficultyPanel.cs`, `StockInputs.cs`, `Ui.cs`
- Create as compiling stubs with the exact signatures below and an empty `Root`: `SidePanel.cs`, `HeadPanel.cs`, `Dialogs.cs`, `Icons.cs`, `SettingsForm.cs`, `StatTiles.cs`, `TimelineView.cs`, `LengthCharts.cs`, `HelpDialogs.cs`. Tasks 7-10 fill these in at the same time, each touching only its own files, so `DifficultyPanel` must already compose and refresh all of them.
- Create: `tests/patchcheck/` (console project, not in the solution)

**Interfaces (produces; all internal unless the game needs them):**
```csharp
static class GameModeMapper {
  static void VerifyFields();      // throws when GameModeSpec's [Serialize] properties are not exactly the known 23
  static GameModeValues FromSpec(GameModeSpec s);  static GameModeSpec ToSpec(GameModeValues v); }
sealed class StockInputs {         // one loaded "MainMenu/NewGameModePanel", inputs lifted out by name
  IntegerField Number(string name);  Toggle Toggle(string name);
  TextField Text(string name);     // from "Core/InputBox", element "Input", renamed
  Button Button(string name, string text, Action onClick, params string[] classes); }  // clone of "MainMenu/NewGameModeButton" without its mode class
static class Ui {                  // mockup :root colours as Color fields: Bg, Panel, Panel2, Frame, Plaque, Line, Mute, Gold, Temperate, Drought, Badtide, Water
  static Texture2D MixTexture;     // 8x8 orange/red diagonal
  static Label Label(string name, string text, int size, Color? color = null);
  static VisualElement Box(string name);  static VisualElement Row(string name); }
public sealed class DifficultyPanel : IPanelController, ILoadableSingleton {
  public static DifficultyPanel? Instance;  public void Prepare(FactionSpec f, MapItem m);  internal DifficultyEditor Editor; }

// stubs
static class Icons { static VisualElement Star(bool filled); static VisualElement Pencil(); static VisualElement Grip(); static VisualElement Bulb(); }
sealed class Dialogs(PanelStack stack, VisualElementLoader loader, StockInputs inputs) {
  void Ask(string title, string message, string ok, Action onOk);
  void AskName(string title, string initial, Func<string,string?> error, Action<string> onOk);
  void ImportExport(string json, Func<string,bool> import);
  void Show(string title, VisualElement content); }
sealed class SidePanel(DifficultyEditor e, StockInputs i, Dialogs d, ITooltipRegistrar t)   { VisualElement Root; void Refresh(); }
sealed class HeadPanel(DifficultyEditor e, StockInputs i, Dialogs d, InputService input)    { VisualElement Root; void Refresh(); bool IsRenaming; }
sealed class SettingsForm(DifficultyEditor e, StockInputs i, ITooltipRegistrar t)           { VisualElement Root, DroughtChartSlot, BadtideChartSlot; void Refresh(); }
sealed class StatTiles(ITooltipRegistrar t)                     { VisualElement Root; void Refresh(WeatherStats s, WeatherStats baseline, string baselineName); }
sealed class TimelineView(StockInputs i, ITooltipRegistrar t, Action onTip, Action onHelp)  { VisualElement Root; void Refresh(WeatherStats s); }
sealed class LengthCharts(VisualElement droughtSlot, VisualElement badtideSlot, ITooltipRegistrar t) { void Refresh(GameModeValues effective, WeatherStats s); }
sealed class HelpDialogs(Dialogs d)                             { void ShowHelp(WeatherStats s); void ShowTip(GameModeValues effective, WeatherStats s); }
```

- [ ] **Step 1: Project and manifest.** Based on `REF\spikes\SwapTest\SwapTest.csproj`, without its install target. After build, copy `manifest.json` to `bin/dist/version-1.1/` and only our two DLLs to `bin/dist/version-1.1/Scripts/`. Manifest: Id `MasterOfDifficulty`, Name `Master Of Difficulty`, Version `0.1.0`, MinimumGameVersion `1.1.2.9`, RequiredMods Harmony `2.3.3`.
- [ ] **Step 2: Port the swap** from the spike. Same prefix, same rule that nothing after `HideAndPush` falls back. `Load()` sets `Instance = null`, then verifies fields and builds inside try/catch, so a failure leaves the stock screen. `force-error.txt` beside `manifest.json` makes `Prepare` throw. Data folder: `ICommandLineArguments` `modDataDir`, else `UserDataFolder.Folder` + `MasterOfDifficulty`.
- [ ] **Step 3: Frame.** Header (`Choose difficulty`, faction, map), side column, main column (head, tiles, timeline, form), footer with Back, Tutorial, Start. Layout and colours from the mockup's CSS, buttons in the game's classes (`menu-button`, `wide-menu-button`). The main column scrolls (`scroll--green-decorated`); the footer does not.
- [ ] **Step 4: Toast.** `Editor.Notified` shows a label over the footer for 3.2 s.
- [ ] **Step 5: Start.** An unedited original passes the game's own `GameModeSpec` instance; anything else passes `ToSpec`. Settlement name `string.Empty`. Start is disabled when `CanStart` is false. `OnUIConfirmed` does nothing while `IsRenaming`.
- [ ] **Step 6: Tutorial toggle.** Bound to `TutorialSettings.DisableTutorial` (inverted); shown only when the faction has `StartingFactionSpec`, as in `TutorialToggleController`.
- [ ] **Step 7: Returning.** Back and Esc pop the panel and keep the selection and unsaved edits until the main menu reloads.
- [ ] **Step 8: Verify without the game.** Release build: 0 warnings; `bin/dist` holds `manifest.json` and our two DLLs only. `patchcheck` loads the built DLL with the game's `Managed` folder and confirms by reflection that the patched method exists, that each `____field` and parameter of the prefix matches by name and type, and that `GameModeSpec` has exactly the 23 expected `[Serialize]` properties. Do not call Harmony's patching there: it cannot run outside the game.
- [ ] **Step 9: Commit** `feat: replace the difficulty screen`.

### Task 7: Settings form

**Files:** Modify `SettingsForm.cs` only.

- [ ] **Step 1: Build the four groups** from `InputCatalog` in two columns, with both switches and tips as game tooltips. The chart slots sit at the bottom of the two Weather columns.
- [ ] **Step 2: Wire input.** Value change calls `SetInput` (refreshes live); focus out rewrites the box with the stored value. `Refresh` never rewrites the focused box. An emptied box falls back to the minimum on focus out.
- [ ] **Step 3: Show state.** Boxes named in `DifficultyRules.InvalidInputs` get the class `new-game-mode-panel__setting-input--invalid`. Switched-off rows are dimmed to 35% and cannot be edited.
- [ ] **Step 4: Build** (0 warnings). **Step 5: Commit** `feat: settings form`.

### Task 8: Managing customs

**Files:** Modify `Dialogs.cs`, `SidePanel.cs`, `HeadPanel.cs` only.

- [ ] **Step 1: Dialogs** on the game's `Core/DialogBox` template and `PanelStack.PushDialog`, with the mockup's wording. Esc closes only the dialog. In `AskName`, OK and Enter do nothing while `error` is not null. Copy uses `GUIUtility.systemCopyBuffer`. A failed import keeps the dialog open with `That is not a difficulty export.`
- [ ] **Step 2: Side list.** Original and Custom groups, New copy, Delete, Import / export, star per row, unsaved dot, `locked` tag, and a line with the number of unreadable files. Selecting another entry with unsaved changes asks first.
- [ ] **Step 3: Head.** Name, state line, Revert, Save (`Save as…` on an original), errors joined with ` · `, all following the editor's `Can...` flags.
- [ ] **Step 4: Rename in place** by clicking the name or the pencil. Enter or leaving the box saves, Esc cancels (`SetConfirmCancelActions`), and neither also starts the game nor leaves the screen.
- [ ] **Step 5: Reorder** by dragging past 6 px with pointer capture and a drop line, and by Alt + up/down with focus kept on the row.
- [ ] **Step 6: Build** (0 warnings). **Step 7: Commit** `feat: manage custom difficulties`.

### Task 9: Icons

**Files:** Modify `Icons.cs` only.

- [ ] **Step 1: Draw** star (filled or outline), pencil, grip and bulb with `generateVisualContent` and `Painter2D`, from the mockup's SVG paths, scaled to the element's size. Default 18x18, grip 10x16. Stroke and fill use `resolvedStyle.color`, so the parent's text colour applies. `pickingMode = Ignore`.
- [ ] **Step 2: Build** (0 warnings). **Step 3: Commit** `feat: icons`.

### Task 10: Visualizations

**Files:** Modify `StatTiles.cs`, `TimelineView.cs`, `LengthCharts.cs`, `HelpDialogs.cs` only. All wording comes from `WeatherTexts`.

- [ ] **Step 1: Tiles**: depth gauge, first cycle, long-run cycle, minimum days until badtides. The gauge shows at most 12 marks, whatever the depth.
- [ ] **Step 2: Timeline**: 300-day scrollable track. Build the ruler once and redraw only segments and start windows. Cycles of mixed hazard use `Ui.MixTexture`, repeated. Both 50-day buttons, the arrow keys, Tip and `?`.
- [ ] **Step 3: Length charts** in the two slots, at most 16 bars each. Like the mockup, they show a heading, bars, the full-length line and the axis, and no paragraph under them (the mockup computes one but never shows it).
- [ ] **Step 4: Help and tip dialogs** through `Dialogs.Show`, the cycle table in a scroll view.
- [ ] **Step 5: Build** (0 warnings). **Step 6: Commit** `feat: weather and water visualizations`.

### Task 11: Docs and the game checklist

**Files:** Modify `README.md`; create `docs/GAME-CHECKS.md`.

- [ ] **Step 1: README**: what it does, the Harmony requirement, how to build, where difficulties are stored, that it has not been tested in the game.
- [ ] **Step 2: `GAME-CHECKS.md`**: every check that needs the game, all marked `not run`. It must include: opens for two factions and two maps; presets in order; Back, Esc and reopening; main menu -> game -> main menu -> our screen; `force-error.txt` opens the stock screen and can start a game; stock screen with the mod off; an unedited preset logs the same 19 values as the stock screen; a custom with all 19 different reaches the game and survives a save and reload, also with the mod off; every box, switch and bad range; Enter with a half-typed number; each command on customs, then a restart; the mockup side by side for Easy, Normal, Hard; a 2,000,000,000-day drought; smallest and largest UI scale; the user's usual mods.
- [ ] **Step 3: Commit** `docs: readme and game checks`.

## Waves and models

Tasks in one wave run at the same time, each in its own worktree and branch, then merge into `build-mod`.

| Wave | Tasks | Implementer | Reviewer |
|---|---|---|---|
| 1 | 1 | Haiku | Sonnet |
| 2 | 2, 3 | Sonnet | Opus for 2, Sonnet for 3 |
| 3 | 4, 5 | Sonnet | Sonnet |
| 4 | 6 | Sonnet | Opus |
| 5 | 7, 8, 10 / 9 | Sonnet / Haiku | Sonnet |
| 6 | 11 | Haiku | Sonnet |
| End | whole branch | - | Opus |

## Out of scope

Publishing to the Workshop, translations, and the automated QA harness in `docs/QA-PLAN.md` (still a proposal). Tasks 3-8 provide the hooks it needs.
