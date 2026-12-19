# Game checks

Results come from two places. "auto" means the QA driver played the check in the real game on 2026-12-19: it clicked and typed in the screen like a player and compared the result. Rows that say "not run" still need someone to play them by hand.

- Game version: Timberborn 1.1.2.9.
- Back up your mod list and play settings first.
- Forced error: create an empty file `force-error.txt` beside `manifest.json` in the installed mod folder. Delete it when done.
- Separate data folder: start the game with the argument `-modDataDir <path>`. Customs are then kept in that folder instead of `Documents\Timberborn\MasterOfDifficulty`.
- The 19 values: the game writes them to Player.log on the line `Starting new game at`. Compare that line with the screen.

Results, 2026-12-19: 6 automated game runs and a run without Harmony, all passed, with no errors from `[MasterOfDifficulty]` in Player.log. 63 rows: 19 pass, 13 partial, 31 not run (they need a person: dragging, OneDrive, read-only folders, UI scale, a real mouse and keyboard, loading saves).

## 1. Opening the screen and starting a game

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 1 | Open New Game with the mod on. Pick faction 1 and map 1. Then pick faction 2 and map 2. | Our difficulty screen opens each time, not the stock one. The header shows the faction and the map. | partial: pass for Folktails and Lakes, header correct; second faction and map not run |
| 2 | Read the presets from top to bottom. | Easy, Normal and Hard, in the same order as the stock screen. | pass (auto) |
| 3 | Click a preset, press Back. Open it again, press Esc. | Back and Esc both return to the map screen. No game starts. | partial: Back passes (auto); Esc not run |
| 4 | Change a value, press Back, open the screen again. Change another value, press Esc, open the screen again. | Both unsaved changes are still there. | not run |
| 5 | Start a game from an unedited preset (Normal). | The game starts. The `Starting new game at` line in Player.log matches the preset. | pass (auto): the 18 values in the save match Player.log |
| 6 | Start a game, return to the main menu, open New Game again. | Our screen opens again. | pass (auto) |
| 7 | Start a game from an unedited original on our screen. Note the 19 values after `Starting new game at` in Player.log. Then, with the mod off, start the same original from the stock screen and compare the 19 values. | The two lists are the same. | not run |
| 8 | Make a custom where all 19 values differ from Normal. Start a game with it. Compare the 19 values in Player.log with the screen. | The values in Player.log match the screen. | not run |
| 9 | Save that game, quit to the main menu, load the save. Check the length of the next drought. | The save loads and plays. The next drought is within the custom's drought range. | not run |
| 10 | Turn the mod off. Load the same save. | The save loads and plays normally. | not run |
| 11 | Create an empty `force-error.txt` beside `manifest.json`. Open New Game. | The stock screen opens. Player.log has a `[MasterOfDifficulty]` line with the reason. | pass (auto) |
| 12 | With `force-error.txt` still there, start a game from the stock screen. | The game starts. | pass (auto) |
| 13 | Delete `force-error.txt`. Turn the mod off. Open New Game. | Only the stock screen opens. | pass (auto) |
| 14 | Start the game without the Harmony mod. | The game starts and the stock new-game screen opens. | pass (auto) |
| 15 | Open the mockup in a browser beside the game. Open our screen for Easy, Normal and Hard, one at a time, and compare. | Our screen matches the mockup in text, layout and values. | not run |

## 2. Saving and files

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 16 | Make a custom, close the game, reopen it, open the screen. | The custom is still listed. | not run |
| 17 | Open the data folder. | One JSON file per custom, and `_index.json` for order and star. | pass (observed in the folder) |
| 18 | Put the data folder in OneDrive. Start OneDrive syncing it (for example by copying a large file in), then save a custom. | The save works with no error. The file has the right values. | not run |
| 19 | Make the data folder read-only (or open a custom's file in Notepad with a lock). Try to save a custom. | An error shows on screen. Your edits stay on screen. Player.log has a line starting `[MasterOfDifficulty]`. | not run |
| 20 | Put a broken JSON file in the data folder. Open the screen. | The screen opens. It says "1 file could not be read. See Player.log." The other customs still show. | not run |
| 21 | Remove the mod folder, start the game, then put the mod back. Use the default data folder. | The customs are still in `Documents\Timberborn\MasterOfDifficulty`. | not run |

## 3. Typing, Enter and Esc

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 22 | In Food consumption, select the box and type 1, then 3. | The box shows 13. | pass (auto) |
| 23 | Turn Droughts off. Then turn it on. Leave the screen and reopen it. | While off, the rows below it are dimmed and cannot be edited. When on, the old numbers are back. The switch keeps its state after reopening. | partial: Badtides off and on keeps the typed value (auto); Droughts, dimming and reopening not run |
| 24 | Type 0 in "Starting adults". Click Start. | The game starts with 1 adult. | not run |
| 25 | Empty "Starting adults". Click somewhere else. | The box shows 1. | not run |
| 26 | Set the drought length minimum above its maximum (for example min 9, max 5). | Both boxes are marked. "Drought length: min is above max" shows at the top. Save, Save as and Start are disabled. | pass (auto) |
| 27 | Correct the minimum to 5 or lower. | The marks and the message go away. Save, Save as and Start are enabled again. | not run |
| 28 | Type 13 in a box and press Enter once. | The value is applied. The game does not start. | pass (auto) |
| 29 | Press Enter a second time. | The game starts. | not run |
| 30 | Type 2000000000 in Drought length and press Enter. | The value is applied. No error. | pass (auto) |
| 31 | Start renaming a custom. Press Esc. | The rename is cancelled, the old name stays. The screen stays open. No game starts. | not run |
| 32 | Rename a custom to a new name and press Enter. | The new name is saved. No game starts. | not run |
| 33 | Rename a custom to the name of another custom, then to an empty name. | "That name is taken." then "Give it a name." show. The name does not change. | partial: "That name is taken." passes (auto); empty name not run |
| 34 | Type `<b>test</b>` as a name. | The name is shown exactly as `<b>test</b>`, not in bold. | pass (auto) |
| 35 | Type 1234567890 in Drought length (a box with no upper limit) and leave the box. | The number is shown as typed and fits its box. | pass (auto): 2000000000 fits its box |
| 36 | Click New copy. In the dialog, double-click OK. | Exactly one copy is made. | not run |

## 4. Managing customs

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 37 | Click New copy on a preset, then on a custom. | Each copy appears in the list with its own unique name. | partial: copy of a preset passes (auto); copy of a custom not run |
| 38 | Copy a custom whose name is 40 characters long. | The copy's name is unique, at most 40 characters, and no character is cut in half. | not run |
| 39 | Drag a custom to another place in the list. Restart the game. | The new order is kept. | not run |
| 40 | Star a custom. Restart the game. | The star is kept. | not run |
| 41 | Delete a custom and cancel the confirmation. | The custom is still there. | pass (auto) |
| 42 | Delete a custom and confirm. Restart the game. | The custom is gone from the list and its file is gone from the folder. | partial: confirmed delete passes (auto); restart and file check not run |
| 43 | Open Import / export on a custom and press Copy. Paste into Notepad. | "Copied." shows. The text is this difficulty as JSON. | not run |
| 44 | Paste that text into Import / export and press "Import pasted". | A new custom with those values appears. The dialog closes. | partial: Import pasted makes a new custom (auto); text from Copy not checked |
| 45 | Paste `hello` into Import / export and press "Import pasted". | "That is not a difficulty export." shows. The dialog stays open. No custom is added. | pass (auto) |
| 46 | Make an unsaved edit. In Import / export, paste valid text and press "Import pasted". Then press Cancel on the question. | The question "Discard your changes to ...?" appears. Cancel returns to the import dialog, and the pasted text is still there. | not run |
| 47 | Make an unsaved edit. Select another difficulty. Press Cancel, then select it again and press Discard. | The question appears first. Cancel keeps the edit. Discard selects the other difficulty. | partial: Cancel keeps the edit (auto); Discard not run |
| 48 | Make an unsaved edit. Click the difficulty that is already selected. | The unsaved edit stays. No question appears. | not run |
| 49 | Focus a custom in the list. Press Alt + Up, then Alt + Down. | The custom moves up one place, then back. | not run |
| 50 | Do each command in rows 37 to 44, then restart the game. | The list matches what you did. | not run |

## 5. Visuals and layout

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 51 | At the default UI scale, look at the bottom row of the screen. | The bottom row is not covered by the game's version text or language button. | pass (auto, 1920x1080) |
| 52 | Set the smallest UI scale. Look at the whole screen, especially the bottom row. | The screen is usable. The bottom row is not covered by the game's version text or language button. | not run |
| 53 | Set the largest UI scale. Open the screen. | Nothing overlaps. Text fits its boxes. | not run |
| 54 | Open the help window at 1280x720. Click Close. | Its title and its Close button are visible. Close works. | partial: Close works (auto, 1920x1080); 1280x720 not run |
| 55 | Look at the star, pencil, grip and bulb icons. | Each icon looks right and is the same size in the list. | partial: star and bulb look right; pencil and grip not looked at |
| 56 | Move the timeline with its buttons, its scroll bar and the Left and Right arrow keys. | The timeline moves each way. | partial: Next button moves the timeline (auto); scroll bar and arrow keys not run |
| 57 | Put the mouse over the timeline and turn the mouse wheel. | The page scrolls. The timeline does not catch the wheel. | not run |
| 58 | Open the length charts for droughts and badtides. | The charts draw with their labels. Nothing freezes. | pass (auto) |
| 59 | At 1280x720, hover a setting with a tip, a timeline block and a chart bar. | Each tooltip shows its sentence. Every sentence wraps and nothing is cut off. | not run |

## 6. Extreme values

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 60 | Enter a drought of 2,000,000,000 days. Look at the screen and the depth gauge. | The screen stays responsive. The depth gauge shows no huge number of marks. | partial: stays responsive (auto); depth gauge not looked at |
| 61 | Type 300 in "Starting adults" and leave the box. Type 5 in Food consumption and leave the box. | "Starting adults" shows 250. Food consumption shows 10. | partial: 300 becomes 250 (auto); food consumption not run |
| 62 | Start a game with the 2,000,000,000-day drought. | The game starts without an error, as with the stock screen. | not run |

## 7. Other mods

| No. | What to do | What should happen | Result |
|---|---|---|---|
| 63 | Turn on the mods you usually play with. Open the screen and start a game. | Nothing is missing. Player.log has no error from `[MasterOfDifficulty]`. | pass (auto, 19 mods) |
