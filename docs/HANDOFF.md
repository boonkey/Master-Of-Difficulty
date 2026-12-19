# Master Of Difficulty - Handoff

Everything a fresh thread needs to start work. Verified facts are marked; unverified items are in "Open questions".
Concept (what we are building) is in [CONCEPT.md](CONCEPT.md).

## Environment (verified 2026-12-15)

| Item | Value |
|---|---|
| Game | Timberborn 1.1.2.9, Steam, `C:\Program Files (x86)\Steam\steamapps\common\Timberborn` |
| Game DLLs | `...\Timberborn_Data\Managed` (497 `Timberborn.*.dll`, `Bindito.Core.dll`, Unity modules incl. `UnityEngine.UIElementsModule.dll`) |
| Unity | 6000.5.11 (UI Toolkit is the game's UI system) |
| .NET SDK | 8.0.403 (runtimes: 8.0.10) |
| Git / GitHub | git 2.46; `gh` 2.106.1 at `C:\Program Files\GitHub CLI\gh.exe`, signed in as `boonkey` |
| Repo | https://github.com/boonkey/Master-Of-Difficulty (public), local `<Documents>\GitHub\Timberborn Mods\Master Of Difficulty` |
| User mods folder | `<Documents>\Timberborn\Mods` (empty; `<Documents>` is the OneDrive Documents, not `%USERPROFILE%\Documents`) |
| Workshop mods | `C:\Program Files (x86)\Steam\steamapps\workshop\content\1062090\<id>` |
| Decompiler | `ilspycmd` 8.2.0.7535 (global dotnet tool). Newer versions need a newer SDK. Needs `DOTNET_ROLL_FORWARD=Major` and `%USERPROFILE%\.dotnet\tools` on PATH |
| Decompiled reference | `.reference/` (gitignored - game code is not ours to publish). Contains `Timberborn.MainMenuPanels`, `NewGameConfigurationSystem`, `GameStartup`, `Modding` |

Regenerate/extend the reference:
```powershell
$env:DOTNET_ROLL_FORWARD="Major"; $env:Path += ";$env:USERPROFILE\.dotnet\tools"
$m="C:\Program Files (x86)\Steam\steamapps\common\Timberborn\Timberborn_Data\Managed"
ilspycmd -p -o ".reference\Timberborn.X" -r $m "$m\Timberborn.X.dll"
```

## How the game's new-game flow works today (verified from decompiled code)

- There is no "difficulty" type. The concept is **game mode**: `GameModeSpec` (`Timberborn.NewGameConfigurationSystem`), loaded from blueprint specs by `GameModeSpecService` (`GetSpecsOrdered()`, `GetDefaultSpec()`). Predefined modes are the specs; each has `Order`, `IsDefault`, `DisplayNameLocKey`, `DescriptionLocKey`.
- Flow: `MainMenuPanel` -> `NewGameFactionPanel` -> `NewGameMapPanel` -> `NewGameModePanel` (the screen we replace) -> `GameSceneLoader.StartNewGame(new NewGameConfiguration(factionId, mapFileReference, gameMode, settlementName))`.
- `NewGameMapPanel.ShowParametersPanel(MapItem)` calls `_newGameModePanel.SelectFactionAndMap(factionSpec, map)` then `_panelStack.HideAndPush(_newGameModePanel)`. `NewGameModePanel` is a constructor-injected singleton of `NewGameMapPanel`.
- `NewGameModePanel` shows a button per predefined spec plus **Customize**; Customize hands off to `CustomNewGameModeController`, which builds a `GameModeSpec` from 19 fields. `NewGameModePanel` also embeds `TutorialToggleController` (tutorial on/off, depends on faction) - we must keep that behaviour.
- All UI is Unity UI Toolkit (`VisualElementLoader.LoadVisualElement("MainMenu/NewGameModePanel")`, uxml from the game's asset bundles). Panels implement `IPanelController` (`GetPanel`, `OnUIConfirmed`, `OnUICancelled`) and live on a `PanelStack`.
- Bindito config: `MainMenuPanelsConfigurator` is `[Context("MainMenu")]` and binds `NewGameModePanel`, `CustomNewGameModeController`, `TutorialToggleController` as singletons.

### The 19 settings (`GameModeSpec`)
Population: `StartingAdults` (1-250), `AdultAgeProgress` min/max (%), `StartingChildren` (0-250), `ChildAgeProgress` min/max (%).
Resources: `FoodConsumption` (10-1000%), `WaterConsumption` (10-1000%), `StartingFood`, `StartingWater` (0-999999).
Weather: `TemperateWeatherDuration` min/max (days, min 3), `DroughtDuration` min/max, `DroughtDurationHandicapMultiplier` (%), `DroughtDurationHandicapCycles`, `CyclesBeforeRandomizingBadtide`, `ChanceForBadtide` (%), `BadtideDuration` min/max, `BadtideDurationHandicapMultiplier` (%), `BadtideDurationHandicapCycles`.
Other: `InjuryChance` (0-1000%), `DemolishableRecoveryRate` (%).
Rules baked into `CustomNewGameModeController`: min must be <= max for every range; drought/badtide can be toggled off (zeroes their fields); if drought is off but badtide on, `ChanceForBadtide` is forced to 1; if badtide is off it is forced to 0. Percent fields are stored as floats (value/100). **Reuse these rules and ranges exactly** (copy the validation logic, do not reinvent it).

### How the weather settings behave (verified 2026-12-15, `Timberborn.HazardousWeatherSystem`)
- **Handicap counts occurrences, not cycles.** `HazardousWeatherService.SetForCycle` calls `GetDurationAtCycle(GetCyclesCount(id) + 1)`, where the count is how many droughts (or badtides) are already in `HazardousWeatherHistory`. The k-th drought is `Lerp(DroughtDurationHandicapMultiplier, 1, (k-1)/DroughtDurationHandicapCycles)` of full length, so it is full from the (HandicapCycles+1)-th drought. Badtides keep their own count: the 1st badtide is always at the badtide multiplier, however late it comes. Zero-length droughts still count.
- **Length roll:** uniform float in `[mult*Min, mult*Max]`, `Math.Round(AwayFromZero)`, then at least 1 if `Min > 0`. Temperate is a uniform int `Min..Max` inclusive, no handicap.
- **`CyclesBeforeRandomizingBadtide` gates on the game cycle** (`cycle > value`; cycles start at 1).
- **`ChanceForBadtide` is bent by streaks** (`HazardousWeatherRandomizer`): with a run of k of the same hazard (droughts before the gate count), n = chance to continue (`p` for badtides, `1-p` for droughts); if `n^(k+1) < 0.025` it becomes 0, else if `< 0.05` it is halved. At 40%: 5 droughts in a row halve the next drought's chance, after 7 a badtide is certain; badtides halve after 3 and stop after 4. Easy's first possible badtide cycle (6) is therefore 70%, not 40%.
- The mockup (`docs/mockup/index.html`, "weather model" block) computes these exactly over the history state; reuse that logic, not a per-cycle formula.

## How mods work here (verified)

- A mod is a folder with `manifest.json` (`Name`, `Version`, `Id`, `MinimumGameVersion`, `Description`, `RequiredMods[]`, `OptionalMods[]`). See `Timberborn.Modding/ModManifest.cs`.
- Layout seen in the wild (e.g. workshop SmartPower): `<mod>/version-1.1/{manifest.json, Scripts/*.dll, AssetBundles/, Localizations/*.csv}`; versioned folders let one mod support several game versions.
- Code lives in `Scripts/*.dll`. Mods bind into the game with **Bindito** `Configurator` classes marked `[Context("MainMenu")]` (same pattern as the game's own `*Configurator`). `MultiBind` and `AsTransient` exist alongside `Bind<T>().AsSingleton()`.
- **Harmony** is available as a workshop mod: manifest id `"Harmony"`, workshop id 3284904751, v2.4.1. Dependent mods declare `"RequiredMods": [{"Id": "Harmony", "MinimumVersion": "2.3.3"}]`. Other useful workshop mods installed: `eMka.ModSettings` (3283831040), TimberApi (3288241660), TimberUi (3430626620), TimberApi UIBuilder (3434034047).
- Target framework for Timberborn mods is `netstandard2.1`; reference the game DLLs from the `Managed` folder with `Private=false`/`<Private>false</Private>` so they are not copied.

## Open questions / gaps (not yet researched)

1. **How to replace `NewGameModePanel`.** Three candidates, none tried: (a) Harmony prefix on `NewGameMapPanel.ShowParametersPanel` (private) to push our panel instead - smallest footprint, needs the Harmony mod; (b) a Bindito rebinding of `NewGameModePanel` in a `[Context("MainMenu")]` configurator - cleaner but I did not find a documented "replace binding" API (Bindito has a `Replace`/`ReplaceTemplate` identifier I did not inspect); (c) subclass/wrap. **Harmony as a required dependency is accepted (2026-12-18), so spike (a) first.**
   Update 2026-12-18: (b) and (c) are ruled out from decompiled code. Bindito throws when a type is bound twice, and `NewGameMapPanel` takes the concrete `NewGameModePanel`, whose methods are not virtual. Spike for (a) is built in `spikes/SwapTest/`; **it works in the game (2026-12-18, 1.1.2.9, alongside the user's usual mods)**: our screen opened instead of the stock one, reopened after leaving it, and Start passed our edited `GameModeSpec` (7 adults instead of 9) to the new game. Spike closed 2026-12-18 with these untested, so the real mod must cover them: opening again after returning to the main menu (the log shows only one menu load), the fallback to the stock screen (no error could be forced; skipped for now by the user), and the stock screen with the mod off. Styling: game classes (`menu-button`, `new-game-mode-panel__mode`) render correctly in a code-built panel. The spike tried to borrow style sheets from the stock panel's root but found 0 there, so that step is unnecessary for these classes; where the styles come from was not traced. Build and install: `dotnet build -c Release -p:Install=true`.
2. **How to ship UI without Unity.** The game loads uxml/uss from asset bundles built in the Unity editor, which we do not have set up. Options: build the whole screen in code with `UnityEngine.UIElements` (recommended: no Unity editor needed), or TimberUi/UIBuilder. Reuse the game's USS class names so it looks native.
   The game ships its uxml and uss as text in `Timberborn_Data/StreamingAssets/Modding/UI.zip` (read 2026-12-18). Start with `Views/Core/CoreStyle.uss`, `Views/MainMenu/MainMenuMiscStyle.uss`, `Views/MainMenu/NewGameTemplate.uxml` and `Views/MainMenu/NewGameModePanel.uxml`. Useful classes: `menu-button`, `wide-menu-button`, `capsule-header`, `text-field`, `sliced-border`, `scroll--green-decorated`, `new-game-mode-panel__*`. Framed elements use `Timberborn.CoreUI` nine-slice types (`NineSliceButton`, `NineSliceVisualElement`, `NineSliceIntegerField`). Only `NineSliceVisualElement` is public; the button, label and field types are internal, so get those by cloning a game template (the spike clones `MainMenu/NewGameModeButton`). The game font file is Noto Sans Display Medium. The mockup only imitates this look in CSS.
3. **Visualization rendering.** Likely `VisualElement.generateVisualContent` + `Painter2D` (Unity 6 UI Toolkit). Not verified inside Timberborn.
4. **Vanilla preset values.** They come from blueprint specs inside game asset bundles. We do not need to extract them: read them at runtime through `GameModeSpecService.GetSpecsOrdered()`.
5. **Saving custom difficulties.** Where to write JSON (suggest the game's user-data folder next to `Mods`, e.g. `...\Timberborn\MasterOfDifficulty\*.json`), file schema/versioning, and what to do if a game update adds fields.
6. **Localization.** Mod localization via `Localizations/enUS.csv` in the version folder; keys not designed yet.
7. **Does the mode get stored in the save?** `NewGameConfiguration.GameMode` is a `GameModeSpec`; confirm a custom spec round-trips into the save and into `WeatherSystem`/`HazardousWeatherSystem` consumers (they reference game mode types). Matters for "visualize what this will do".
8. **No test infrastructure.** Game types are Unity/Bindito-heavy; plan on keeping pure logic (validation, JSON storage, curve math) in a separate plain library with unit tests, and the UI as a thin layer.
9. Not yet created: `.csproj`, `manifest.json`, solution, build-and-copy-to-Mods step, in-game test routine.

## Suggested first tasks for the build thread
1. Scaffold solution: `MasterOfDifficulty.Core` (pure logic + tests) and `MasterOfDifficulty` (netstandard2.1, game refs) with a post-build copy into `Documents\Timberborn\Mods\Master Of Difficulty\version-1.1\`.
2. Spike: load the mod, log from a `[Context("MainMenu")]` configurator, then prove one of the replacement options for open question 1.
3. Then build per CONCEPT.md.
