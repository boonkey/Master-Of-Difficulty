# Master Of Difficulty - QA plan

Status: approved 2026-12-18. The harness (section 3) is built in `qa/` and proven on the spike (section 5). The test cases in section 6 wait for the real mod.
Expected behaviour comes from [CONCEPT.md](CONCEPT.md) and the [mockup](mockup/index.html) (the mockup wins). Game facts come from [HANDOFF.md](HANDOFF.md) unless a source is given here.

## 1. Goal and ground rules

Claude runs all of the QA: builds, launches the game, operates the screen, checks results, files findings, cleans up.

**What the user does:** approve this plan, click "allow" when the app asks, and answer product questions the concept and mockup don't settle. Nobody is asked to look at the game to say whether it works.

**What must never happen**
- Changing the user's real saves, custom difficulties, mod list or game settings.
- Starting a run while Timberborn is already open, or closing a game Claude did not start.
- Sending an error report to the game's developers. Every launch passes `-errorUrl http://127.0.0.1:9`, so even a stray click on Send goes nowhere.
- Reporting a check as passed when it was skipped. Results are `pass`, `fail`, `blocked` or `not run`.

## 2. Approach

The mod does not exist yet (only the spike in `spikes/SwapTest/`, which `qa/mod.json` points to as the mod under test), so the plan also says what the mod must provide to be testable (section 4).

| Option | For | Against |
|---|---|---|
| A. Claude clicks through the game with screenshots | Real input, no test code | Takes over the mouse, slow, reads values from pixels, breaks when layout moves |
| **B. A test-only driver mod operates the screen from inside the game (chosen)** | Leaves mouse and keyboard free, reads exact values, repeatable, one command | Needs building; its clicks are synthetic |
| C. Unit tests only | Fastest | Cannot show that the mod works in the game |

B is the backbone, with C below it for logic and a short dose of A on top for what synthetic clicks cannot prove.

### Layers

| Layer | What it proves | Needs the game | When |
|---|---|---|---|
| L0 Logic tests (`dotnet test`) | Validation, storage, import/export, weather maths | No | Every change |
| L1 Screen tests (driver mod) | Every control on our screen does what the mockup says | Yes | Every change to the mod's UI |
| L2 Game tests (driver mod + save file) | The chosen settings really reach the game and survive a save | Yes | Every change to start/validation, and each release |
| L3 Visual review (screenshots) | It looks native, nothing is cut off | Yes | UI changes, and each release |
| L4 Real mouse and keyboard (computer use) | Focus, typing, dragging, Enter/Esc work with real input | Yes, and the mouse | Each release only |

## 3. Harness

```
qa/
  Run-QA.ps1          one entry point: build, snapshot, launch, watch, collect, restore, report
  mod.json            which mod is under test
  profiles/*.txt      mod lists
  QaDriver/           test-only mod (Id MasterOfDifficulty.QaDriver), never shipped
  scenarios/*.json    steps and expected values
  golden/             weather values exported from the mockup
  check_save.py       reads a .timber file (a zip holding world.json) and compares it to the expected mode
  runs/<timestamp>/   results.json, Player.log, screenshots, saves (gitignored)
tests/MasterOfDifficulty.Core.Tests/
```

### How one run works
`Run-QA.ps1` runs in the app's Terminal panel, not in Claude's own shell. The game reads its mod list and intro setting from the registry, and registry writes from Claude's shell can land in a private copy the game never sees.

1. Stop if Timberborn is running. Build the mod and driver, run L0; a red L0 ends the run.
2. Record the file lists of `Mods/`, `Saves/`, `ExperimentalSaves/` and `Error reports/`, a copy of `PlayerData/`, and the current `DisableIntro` value.
3. Install the mod and driver into `Documents\Timberborn\Mods`, write the mod list for the chosen profile, and switch the intro off (see "Getting to the main menu unattended").
4. Launch with `-skipModManager -errorUrl http://127.0.0.1:9 -modQa <scenario> -modDataDir <run folder>\data`.
5. Compare the mods the game says it loaded (the list under `Modded:` in `Player.log`) with the profile. Any missing or extra mod stops the run as `blocked`, before any test counts.
6. The driver keeps `Application.runInBackground` on for that process only (the game's own setting is off by default and stays untouched; the game re-applies it whenever a scene loads, so the driver sets it every frame). It hands focus back to the window the user was in, walks to the screen, runs the steps, writes `results.json` after every step, takes screenshots and quits.
7. The runner waits for `results.json` to say `finished`. If it stops advancing, the runner takes a last screenshot, closes **only the game process it identified as its own** (started after launch, with the run's token in its log), and marks the remaining checks `blocked`. The timeout must allow for slow loading: starting a new game took 33 seconds with the user's mods.
8. Collect evidence, then clean up, also after a failed run: delete the run's own `QA-<run id>` settlement, put `DisableIntro` back (it did not exist on 2026-12-18, so that means removing it), and run `Restore-ModList.ps1` from `Documents\Timberborn\Mod list backup`. It must print `RESTORED: mod list matches the backup.`
9. Compare the file lists again. A difference the run did not plan for is itself a failure.

One run at a time: there is one game and one set of settings. A run refuses to start if the mod list differs from the user's backup. If a run is interrupted, `Run-QA.ps1 -Recover <run folder name>` puts everything back from that run's records.

The mod list backup is the user's. QA restores from it and never edits or retakes it.

### Getting to the main menu unattended

**Mod selection screen.** `-skipModManager` is a launch option built into the game: it skips the screen and loads every mod that is switched on. So the list has to be right before launch.

How the game decides what is on (`ModPlayerPrefsHelper`, `ModRepository`):
- It looks at every folder in `Documents\Timberborn\Mods` and every subscribed Workshop mod.
- Each has an on/off value in `HKCU\Software\Mechanistry\Timberborn`, named `ModEnabled.Local.<folder>.<mod id>` or `ModEnabled.Steam Workshop.<workshop id>.<mod id>`, plus Unity's `_h<hash>` ending. 1 is on, 0 is off.
- **No value means on.** A newly installed mod, including ours, loads without anyone ticking it.
- Values without `Local` or `Steam Workshop` in the name are leftovers that this game version ignores.
- The hash can be calculated: the formula reproduced all 198 names stored on 2026-12-18. So the runner can also write values for mods that have none yet.

For every installed mod the runner writes 1 if it is in the profile and 0 if not. The mod id must come from the `version-*` folder the game would pick, and several manifests contain trailing commas that strict JSON readers reject, so the reader must tolerate them.

**Intro movie.** The game skips it when its own "disable intro" setting is on. The runner writes `DisableIntro_h3570222367` = 1 before launch and puts the old state back afterwards. `Restore-ModList.ps1` only covers mod values, so this is the runner's job.

### Driver rules
- It finds controls by name and sends them UI Toolkit events. It never calls the mod's methods to make something happen, so a broken button fails the test.
- It reads state from what is displayed, plus one read-only object the mod exposes (section 4) for cross-checking.
- It does not start unless `-modQa` is present.
- It gets the save by calling the game's `GameSaver.SaveWithoutFinishingTick(Stream)` into the run folder, after `Ticker.FinishFullTick()`; saving at any other moment throws.
- It names every settlement `QA-<run id>`. The game also autosaves on its own (the manual test left an autosave right before the game closed), so each run that starts a game is expected to leave that one folder in `Saves/`, and the runner deletes exactly that folder.

### Mod profiles
Lists live in `qa/profiles/<name>.txt`, one mod id per line.

| Profile | Mods switched on | Used for |
|---|---|---|
| **clean** (default) | `Harmony` (Workshop 3284904751), our mod, the driver | Nearly everything |
| **user** | The user's backed-up list, unchanged, plus our mod and the driver | Finding conflicts |
| **baseline** | `Harmony` and the driver | What the log looks like without our mod; stock-screen comparisons |
| **no-harmony** | Our mod and the driver | What a user without Harmony sees |

The **user** profile is the 17 mods in `Mods that were on.txt`: Bobingabout Script Pack, Flywheels, Harmony, Lapantouflemagics Texture Pack, Mod Settings, Goods Statistics, SmartPower, TimberApi UIBuilder, Steam Update Buttons, Vertical Nav Mesh, Leaf Coats, Leaf Coats: Badwater, Leaf Coats: Explosives, Wish Tail Paintings, Basic Goods Banners, Emberpelts, More Tunnels. Steam may update them between runs, so each report records the versions loaded.

The driver must not depend on Harmony, or it could not run in **no-harmony**.

### Every game run also fails on
- An exception or error in `Player.log` that mentions our mod, or one that does not appear in the log of the same mods without ours. (The user's setup already logs several "Assertion failed" lines; those are baseline.)
- A new zip in `Error reports/`.

## 4. What the mod must provide

These are requirements on the mod build:

1. `MasterOfDifficulty.Core` has no Unity or game types: validation, storage, import/export, weather maths.
2. Every interactive control and every displayed value has a stable `name`.
3. `-modDataDir <path>` overrides where customs are stored. Without it a test could touch the user's real difficulties.
4. All log lines start with `[MasterOfDifficulty]`.
5. A test-only failure switch, like the spike's `force-error.txt`, for the fallback checks.
6. A read-only view of the current state: selected entry, draft values, unsaved flag, errors.

## 5. Phase 0: prove the harness with the spike

Done first, because the rest depends on it. Each item has a fallback, so a "no" does not stop the plan.

The user's manual test on 2026-12-18 already showed, with their 17 mods on, that our screen opens instead of the stock one, opens again after leaving it, and starts a game with 7 adults instead of 9.

| ID | Question | If not |
|---|---|---|
| P0-1 | Does starting `Timberborn.exe` directly with `SteamAppId=1062090` set keep our arguments? The game calls `RestartAppIfNecessary`, which can relaunch it through Steam and drop them | Start it with `steam.exe -applaunch 1062090 <arguments>` |
| P0-2 | Does the game reach the main menu with no mod screen, no intro and no click, with exactly the **clean** mods loaded? Then the same for **user** | Find the window that stopped it and have the driver close it |
| P0-3 | Does it run windowed and unfocused without changing the user's display settings? | Run at the user's normal resolution and restore those settings too |
| P0-4 | Do synthetic clicks work on the faction and map screens and on the settlement name box? | Use computer use for those steps only |
| P0-5 | Are in-game screenshots complete while the window is in the background? | Bring the window forward for L3 only |
| P0-6 | What the manual test did not cover: `force-error.txt` brings up the stock screen, our screen opens again after returning to the main menu, and the stock screen works with the mod off | Fix the panel swap before the mod is built on it |
| P0-7 | After the run: restore prints `RESTORED`, the intro setting is as before, and the file lists match? | No further runs until it is |

Exit: one command runs the spike scenario twice in a row with the same result and P0-7 clean.

### Results, 2026-12-18 (game 1.1.2.9)

| ID | Result |
|---|---|
| P0-1 | Yes. Starting `Timberborn.exe` with `SteamAppId` set keeps the arguments and still connects to Steam |
| P0-2 | Yes for **clean**. Yes for **user** too: all 17 of the user's mods loaded beside ours and the driver |
| P0-3 | Mostly. The game opens full screen for a few seconds and takes focus, then the driver switches it to a 1600x900 window and gives focus back. Display settings are restored afterwards |
| P0-4 | Yes, on every screen from the main menu to the settlement name box, the in-game menu and back |
| P0-5 | Yes. Screenshots taken while the window was unfocused are complete |
| P0-6 | Yes. The stock screen opens on a forced error and with the mod off, and starts a game with 9 adults; our screen opens again after returning to the main menu |
| P0-7 | Yes, after every completed run |

Scenario runs: `swap-basic` twice on **clean**, `swap-fallback` on **clean**, `swap-off` on **baseline**, `swap-basic` on **user**: all passed. In each, the 18 values `check_save.py` compares between the game's log and the save matched. Still missing from the harness: checking starting food, starting water and ages (needed for L2-02 and L2-05), and automatically comparing log errors with a run without our mod. For now only errors that name our mod fail a run; the others are listed in `errors.txt`.

Two earlier attempts failed because of faults in the harness, since fixed: saving at the wrong moment, and the game pausing when unfocused while the runner believed it had closed. The second one left the mod list changed until it was recovered, which is why `-Recover` exists.

## 6. Test cases

### L0 Logic

| ID | Check |
|---|---|
| L0-01 | Every field: below minimum, minimum, maximum, above maximum, empty, non-numeric. Ranges as in `CustomNewGameModeController` |
| L0-02 | Min above max is rejected for all five ranges; equal is accepted |
| L0-03 | A drought or badtide range that is invalid but switched off does not block starting |
| L0-04 | Droughts off zeroes its three settings. Badtides off zeroes its five, chance included. Droughts off with badtides on forces chance to 100%. Both off works |
| L0-05 | Percent values survive edit, save and load without drift, for every whole percent 0-1000 |
| L0-06 | Names: empty, only spaces, 40 and 41 characters, duplicates ignoring case, Hebrew, emoji |
| L0-07 | Names that are unsafe as file names (`CON`, `a/b`, `..\x`, trailing dot) never escape the folder or collide |
| L0-08 | Create, read, update, rename, delete, reorder and star all survive a reload |
| L0-09 | Damaged storage: empty file, broken JSON, missing field, unknown field, newer schema version, read-only file, missing folder. The other difficulties still load, and the bad file is never overwritten or deleted |
| L0-10 | Import: export then import gives the same settings; wrong JSON gives the mockup's message; a taken name gets a number |
| L0-11 | Import of out-of-range, min-above-max or wrong-type values cannot produce a startable invalid difficulty. The mockup's import does not check ranges, so here the concept's anti-goal decides |
| L0-12 | Weather maths equals the mockup for the 3 presets and 200 seeded random modes. Golden values are exported by running the mockup's own functions in the built-in browser |
| L0-13 | Weather maths also agrees with a simulation written separately from the decompiled game rules, so a mistake in the mockup is not simply copied |
| L0-14 | Weather edge cases: chance 0% and 100%, zero-length droughts, handicap cycles 0, gate 0, very large values. All finish, with no NaN or infinity |

### L1 Screen

| ID | Check |
|---|---|
| L1-01 | Faction -> map -> our screen. Header shows the chosen faction and map, for both factions and for a second map after going Back |
| L1-02 | All stock presets are listed in the game's order, and every field equals the game's `GameModeSpec` |
| L1-03 | Opens on Normal, or on the starred difficulty; a starred difficulty that was deleted falls back to Normal |
| L1-04 | Editing each of the 19 settings updates the unsaved marker, tiles, timeline and charts. Displayed numbers equal L0 values |
| L1-05 | Invalid range: fields marked, reason shown, Save and Start disabled; fixing it clears all three |
| L1-06 | Drought and badtide switches hide and restore their fields without losing typed values |
| L1-07 | New copy, rename, Save, Save as, Revert and Delete (confirm and cancel), checked on screen and on disk |
| L1-08 | Editing an original never changes it; it can be started while edited |
| L1-09 | Switching away with unsaved changes asks first; both answers do the right thing |
| L1-10 | Reorder by Alt + arrows, including first and last position; order kept after a restart |
| L1-11 | Export, Copy, Import success and Import failure |
| L1-12 | Back returns to the map screen; returning shows a sane state. Esc does the same, and closes only the dialog when one is open |
| L1-13 | Tutorial toggle matches the stock screen's behaviour per faction |
| L1-14 | Restart the game: customs, order and star are all still there |
| L1-15 | 0, 1 and 100 customs, with 40-character names |
| L1-16 | Forced error: the stock screen opens and can start a game, and the log says why |
| L1-17 | Main menu -> our screen -> game -> main menu -> our screen again. No duplicates, no stale panel |

### L2 Game

Two independent sources show which settings a game really got. When a new game starts, the game itself writes all 19 to `Player.log` (under `Starting new game at`), which shows what our screen handed over. The save shows what the game then used. Verified keys in `world.json`: `DroughtWeather`, `BadtideWeather`, `TemperateWeatherDurationService`, `NeedModificationService` (food and water consumption), `GoodRecoveryRateService`, and `EffectProbabilityService` (injury chance). Population and starting goods are counted from the save's entities right after start.

| ID | Check |
|---|---|
| L2-01 | For each preset: start from our screen and from the stock screen, then compare the two logs and saves. All settings are identical |
| L2-02 | A custom where all 19 settings differ from every preset and from each other. Each one matches in the log and, where recorded, in the save, so two swapped fields cannot go unnoticed |
| L2-03 | Same for droughts off, badtides off, and both off, compared with the stock Customize form given the same input |
| L2-04 | Lowest and highest allowed population and goods (1 and 250 adults, 0 and 250 children) start without errors |
| L2-05 | Adult and child ages fall inside the chosen ranges |
| L2-06 | Load the run's save again (`-settlementName` and `-saveName` open it directly): settings unchanged |
| L2-07 | Turn our mod off and load the same save: it loads, with settings unchanged |
| L2-08 | Run the game's own hazard picker many times with fixed settings and compare the badtide share and lengths with what our screen predicts |
| L2-09 | Profile **user**: L1-01, L1-02 and L2-02 pass with the user's mods, including its modded factions |
| L2-10 | Profile **no-harmony**: the game still reaches the main menu and can start a stock game |

### L3 Visual

Screenshots of: each preset, a long custom, an invalid form, each dialog, the timeline at start and end, the help and tip panels, 100 customs, and the stock screen for comparison. At 1280x720, 1920x1080 and 2560x1440, and at the smallest and largest UI scale.

Claude checks each one against a fixed list: no cut-off or overlapping text, no missing-translation keys, everything reachable by scrolling, same fonts, buttons and frames as the stock screen, same layout and content as the mockup. Screenshots that could be judged either way go in the report as a question, not a pass.

### L4 Real input

One pass per release candidate, about ten actions: hover, click, type into a number field, Tab between fields, mouse-wheel scroll, drag to reorder, drag the timeline, Enter to start, Esc to go back, Esc inside a dialog. This uses the mouse, so Claude says so before starting.

## 7. When something fails

1. Re-run the failing scenario once. If it passes the second time it is recorded as **flaky**, which is a finding, not a pass.
2. Reproduce it at the lowest layer that shows it and add that test before fixing.
3. Fix it when the concept, mockup or stock screen says what is right. Ask the user only when they don't, with one specific question.
4. Re-run that layer and everything above it.

| Severity | Meaning | Release |
|---|---|---|
| S1 | Crash, lost or changed user data, wrong settings in a started game, cannot start a game | Blocks |
| S2 | A feature in the concept does not work, or a displayed number is wrong | Blocks |
| S3 | Cosmetic, or has an easy way round | Listed for the user to decide |

Each run ends with a short report: pass/fail/blocked/not run per layer, findings with evidence, and anything that was not covered.

## 8. Order of work

| Stage | QA work | Done when |
|---|---|---|
| Now | Phase 0 with the spike | Section 5 exit is met |
| Core library | L0, written before the code it tests | All L0 pass |
| Panel with presets | L1-01, 02, 12, 13, 16, 17 and L2-01 | Pass in profile clean |
| Editing and customs | Rest of L1, L2-02 to L2-05 | Pass in profile clean |
| Visualizations | L0-12 to 14 on screen, L2-08, L3 | Pass, no open S1 or S2 |
| Release candidate | Everything, all profiles, L4 | No S1 or S2, every case run or explained, user's setup unchanged |
| Game update | L0, L1-01, 02, 16, L2-01, 02 | Pass, or the mod falls back to the stock screen |

## 9. Limits

- One PC, one GPU, Windows and Steam only. No macOS, no other stores.
- L2-08 shows agreement within sampling error, not proof.
- "Looks native" is Claude's judgement against the stock screen.
- Nothing is published by this plan. Uploading to the Workshop stays a separate, explicit decision.
