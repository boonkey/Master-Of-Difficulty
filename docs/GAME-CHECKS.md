# Game checks

The QA driver played these checks in the real game on 2026-12-24, after the translations: it clicked and typed in the screen like a player and compared the result.

- Game version: Timberborn 1.1.2.9.
- Forced error: create an empty file `force-error.txt` beside `manifest.json` in the installed mod folder. Delete it when done.
- Separate data folder: start the game with the argument `-modDataDir <path>`. Customs are then kept in that folder instead of `Documents\Timberborn\MasterOfDifficulty`.
- Check 6 ran with mod list `baseline` and the mod installed but switched off, check 7 with `no-harmony`, check 19 with `user`.
- A check of a started game compares all 19 values with the chosen preset, not only the starting adults.
- The `negative-mode` and `negative-tooltip` scenarios hold a wrong expectation on purpose and must fail.
- Checks 8, 17 and 18 rest on a person or Claude looking at the files or screenshots.
- Check 14 was done with 2000000000, also ten digits.
- The 19 values: the game writes them to Player.log on the line `Starting new game at`. Compare that line with the screen.

Results, 2026-12-24: all 19 checks below pass, with no errors from `[MasterOfDifficulty]` in Player.log.

On 2026-12-25 the checks ran again on the refactored build (merge of pull request 1, `00c404a`): the scripted scenarios, both negative runs (which failed as they should), all 14 languages and a list scenario that drags, renames, stars and imports. All passed. The screenshots of the scenarios and the top screen of each language were looked through.

## 1. Opening the screen and starting a game

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 1 | Read the presets from top to bottom. | Easy, Normal and Hard, in the same order as the stock screen. | pass |
| 2 | Start a game from an unedited preset (Normal). | The game starts. The `Starting new game at` line in Player.log matches the preset. | pass |
| 3 | Start a game, return to the main menu, open New Game again. | Our screen opens again. | pass |
| 4 | Create an empty `force-error.txt` beside `manifest.json`. Open New Game. | The stock screen opens. Player.log has a `[MasterOfDifficulty]` line with the reason. | pass |
| 5 | With `force-error.txt` still there, start a game from the stock screen. | The game starts. | pass |
| 6 | Delete `force-error.txt`. Turn the mod off. Open New Game. | Only the stock screen opens. | pass |
| 7 | Start the game without the Harmony mod. | The game starts and the stock new-game screen opens. | pass |

## 2. Saving and files

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 8 | Open the data folder. | One JSON file per custom, and `_index.json` for order and star. | pass |

## 3. Typing, Enter and Esc

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 9 | In Food consumption, select the box and type 1, then 3. | The box shows 13. | pass |
| 10 | Set the drought length minimum above its maximum (for example min 9, max 5). | Both boxes are marked. "Drought length: min is above max" shows at the top. Save, Save as and Start are disabled. | pass |
| 11 | Type 13 in a box and press Enter once. | The value is applied. The game does not start. | pass |
| 12 | Type 2000000000 in Drought length and press Enter. | The value is applied. No error. | pass |
| 13 | Type `<b>test</b>` as a name. | The name is shown exactly as `<b>test</b>`, not in bold. | pass |
| 14 | Type 1234567890 in Drought length (a box with no upper limit) and leave the box. | The number is shown as typed and fits its box. | pass |

## 4. Managing customs

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 15 | Delete a custom and cancel the confirmation. | The custom is still there. | pass |
| 16 | Paste `hello` into Import / export and press "Import pasted". | "That is not a difficulty export." shows. The dialog stays open. No custom is added. | pass |

## 5. Visuals and layout

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 17 | At the default UI scale, look at the bottom row of the screen. | The bottom row is not covered by the game's version text or language button. | pass |
| 18 | Open the length charts for droughts and badtides. | The charts draw with their labels. Nothing freezes. | pass |

## 7. Other mods

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 19 | Turn on the mods you usually play with. Open the screen and start a game. | Nothing is missing. Player.log has no error from `[MasterOfDifficulty]`. | pass |

## Tooltips

Checked in English on 2026-12-24 with the `mod-tooltips` scenario: the star, the Tip and ? buttons, a timeline block, the dry season key, the later-cycles tile, one bar of each length chart and the setting names that have a tooltip. All showed, and the run fails if one does not. The driver sends the mouse-enter events and moves the tooltip beside the element, so where the game itself places it was not checked.

A count of one first read "1 days" in the badtide bar tooltip; it now reads "1 day", and a range such as "0–1 days" stays plural. The language runs below were made before this change.

## Languages

Checked on 2026-12-24 with Timberborn 1.1.2.9. The QA driver ran the `mod-language` scenario once in each language and took 17 screenshots, which were looked through for cut-off text, missing characters, raw keys, leftover English and errors from `[MasterOfDifficulty]` in Player.log. No native speaker has checked the wording.

Not covered per language: tooltips, and messages the scenario does not bring up (for example a failed save or an unreadable file).

| Language | Result |
|---|---|
| German (deDE) | pass |
| French (frFR) | pass |
| Spanish (esES) | pass |
| Italian (itIT) | pass |
| Brazilian Portuguese (ptBR) | pass |
| Polish (plPL) | pass |
| Russian (ruRU) | pass |
| Ukrainian (ukUA) | pass |
| Turkish (trTR) | pass |
| Japanese (jaJP) | pass |
| Korean (koKR) | pass |
| Simplified Chinese (zhCN) | pass |
| Traditional Chinese (zhTW) | pass |
| Thai (thTH) | pass |

English: `mod-look`, `mod-customs`, `mod-extreme` and `mod-fallback` passed with their expected texts unchanged.
