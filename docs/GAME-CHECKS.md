# Game checks

Nothing in this file has been run. Every result says "not run" until someone has played the check in the game.

- Game version: Timberborn 1.1.2.9.
- Back up your mod list and play settings first.
- Forced error: create an empty file `force-error.txt` beside `manifest.json` in the installed mod folder. Delete it when done.
- Separate data folder: start the game with the argument `-modDataDir <path>`. Customs are then kept in that folder instead of `Documents\Timberborn\MasterOfDifficulty`.

Results: not run.

## 1. Opening the screen and starting a game

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 1 | Open New Game with the mod on. Pick faction 1 and map 1. | Our difficulty screen opens, not the stock one. The header shows the faction and the map. | not run |
| 2 | Repeat with faction 2 and map 2. | Same as row 1, with the new faction and map. | not run |
| 3 | Read the presets from top to bottom. | Presets are in the order of the mockup. | not run |
| 4 | Click a preset, press Back. Open it again, press Esc. | Back and Esc both return to the menu. No game starts. | not run |
| 5 | Change a value, press Back, open the screen again. | The unsaved change is still there. | not run |
| 6 | Change a value, press Esc, open the screen again. | The unsaved change is still there. | not run |
| 7 | Start a game from an unedited preset. | The game starts with that preset. | not run |
| 8 | Start a game, return to the main menu, open New Game again. | Our screen opens again. | not run |
| 9 | Open the screen for an unedited preset. Note the 19 values logged in Player.log. Open the stock screen for the same preset and compare. | The same 19 values, with the same numbers. | not run |
| 10 | Make a custom where all 19 values differ from the preset. Start a game with it. | The game starts. The water needed and the drought length match what the screen showed. | not run |
| 11 | Save that game, quit to the main menu, load the save. | The save loads and plays normally. | not run |
| 12 | Turn the mod off. Load the same save. | The save loads and plays normally. | not run |
| 13 | Create an empty `force-error.txt` beside `manifest.json`. Open New Game. | The stock screen opens. Player.log has a `[MasterOfDifficulty]` line with the reason. | not run |
| 14 | With `force-error.txt` still there, start a game from the stock screen. | The game starts. | not run |
| 15 | Delete `force-error.txt`. Turn the mod off. Open New Game. | Only the stock screen opens. | not run |
| 16 | Start the game without the Harmony mod. | The game starts and the stock new-game screen opens. | not run |
| 17 | Open the mockup in a browser beside the game. Open our screen for Easy, Normal and Hard, one at a time, and compare. | Our screen matches the mockup in text, layout and values. | not run |

## 2. Saving and files

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 18 | Make a custom, close the game, reopen it, open the screen. | The custom is still listed. | not run |
| 19 | Open the data folder. | One JSON file per custom, and `_index.json` for order and star. | not run |
| 20 | Put the data folder in OneDrive. Start OneDrive syncing it (for example by copying a large file in), then save a custom. | The save works with no error. The file has the right values. | not run |
| 21 | Make the data folder read-only (or open a custom's file in Notepad with a lock). Try to save a custom. | An error shows on screen. Your edits stay on screen. Player.log has a line starting `[MasterOfDifficulty]`. | not run |
| 22 | Put a broken JSON file in the data folder. Open the screen. | The screen opens. It says "1 file could not be read. See Player.log." The other customs still show. | not run |
| 23 | Remove the mod folder, start the game, then put the mod back. Use the default data folder. | The customs are still in `Documents\Timberborn\MasterOfDifficulty`. | not run |

## 3. Typing, Enter and Esc

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 24 | In Food consumption, select the box and type 1, then 3. | The box shows 13. | not run |
| 25 | Turn each switch on and off. Leave the screen and reopen it. | Each switch keeps the state it was left in, and its values update to match. | not run |
| 26 | Type 0 in a day box (below the range). Press Start. | No game starts. The box shows the range error. | not run |
| 27 | Empty a number box. Press Start. | No game starts. The box shows an error. | not run |
| 28 | Type a value above the range in a box. Press Save as. | Save as is disabled. Nothing is saved. | not run |
| 29 | Type 13 in a box and press Enter once. | The value is applied. The game does not start. | not run |
| 30 | Press Enter a second time. | The game starts. | not run |
| 31 | Type 2000000000 in the drought box and press Enter. | The value is applied. No error. | not run |
| 32 | Start renaming a custom. Press Esc. | The rename is cancelled, the old name stays. The screen stays open. No game starts. | not run |
| 33 | Rename a custom to a new name and press Enter. | The new name is saved. No game starts. | not run |
| 34 | Rename a custom to the name of another custom. | The message "That name is taken." shows. The name does not change. | not run |
| 35 | Rename a custom to an empty name. | The message "Give it a name." shows. | not run |
| 36 | Type `<b>test</b>` as a name. | The name is shown exactly as `<b>test</b>`, not in bold. | not run |
| 37 | Type a 10-digit number in a number box. | The number fits its box. | not run |

## 4. Managing customs

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 38 | Copy a preset. Copy a custom. | Each copy appears in the list with its own unique name. | not run |
| 39 | Copy a custom whose name is 40 characters long. | The copy's name is unique, at most 40 characters, and no character is cut in half. | not run |
| 40 | Drag a custom to another place in the list. Restart the game. | The new order is kept. | not run |
| 41 | Star a custom. Restart the game. | The star is kept. | not run |
| 42 | Delete a custom and cancel the confirmation. | The custom is still there. | not run |
| 43 | Delete a custom and confirm. Restart the game. | The custom is gone from the list and its file is gone from the folder. | not run |
| 44 | Export a custom to a file. Import that file. | The imported custom has the same values. | not run |
| 45 | Import a broken file. | An error shows. No custom is added. | not run |
| 46 | Make an unsaved edit. Choose Import. | The game asks before dropping the unsaved edit. Cancel keeps the edit. | not run |
| 47 | Do each command in rows 38 to 44, then restart the game. | The list matches what you did. | not run |

## 5. Visuals and layout

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 48 | At the default UI scale, look at the bottom row of the screen. | The bottom row is not covered by the game's version text or language button. | not run |
| 49 | Set the smallest UI scale. Look at the whole screen, especially the bottom row. | The screen is usable. The bottom row is not covered by the game's version text or language button. | not run |
| 50 | Set the largest UI scale. Open the screen. | Nothing overlaps. Text fits its boxes. | not run |
| 51 | Open the help window at 1280x720. | Its title and its Close button are visible. Close works. | not run |
| 52 | Look at the star, pencil, grip and bulb icons. | Each icon looks right and is the same size in the list. | not run |
| 53 | Move the timeline with its buttons, its scroll bar and the Left and Right arrow keys. | The timeline moves each way. | not run |
| 54 | Put the mouse over the timeline and turn the mouse wheel. | The page scrolls. The timeline does not catch the wheel. | not run |
| 55 | Open the length charts for droughts and badtides. | The charts draw with their labels. Nothing freezes. | not run |

## 6. Extreme values

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 56 | Enter a drought of 2,000,000,000 days. Look at the screen and the depth gauge. | The screen stays responsive. The depth gauge shows no huge number of marks. | not run |
| 57 | Enter the lowest allowed minus 1, then the highest allowed plus 1, in one box at a time. | Each value is refused and Start does nothing. | not run |
| 58 | Start a game with the 2,000,000,000-day drought. | The game starts only if the stock screen also accepts that value. | not run |

## 7. Other mods

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 59 | Turn on the mods you usually play with. Open the screen and start a game. | Nothing is missing. Player.log has no error from `[MasterOfDifficulty]`. | not run |
