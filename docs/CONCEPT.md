# Master Of Difficulty - Concept

Status: settled 2026-12-18. The [mockup](mockup/index.html) is the spec for layout, visualizations and custom-difficulty editing, and everything in it is in v1. Where this text and the mockup disagree, the mockup wins.

## Intent
Replace Timberborn's new-game difficulty screen with our own. It keeps the game's existing difficulty logic and settings (all 19 `GameModeSpec` values, same ranges and validation), and adds:
1. **Visualizations** that make the effect of settings understandable before starting.
2. **Custom difficulties**: create, read, update, delete named difficulty setups that persist between sessions.

Why (my reading, unconfirmed): tune and reuse difficulty setups without redoing the stock "Customize" form each time, and see what a setting actually does.

## Goals
- Same entry point and flow as the game (faction -> map -> our screen -> start). Starting a game produces the same `NewGameConfiguration` the vanilla screen would.
- All stock presets still available, unchanged.
- Customs survive game updates and mod updates.

## Non-goals / anti-goals
- Not changing difficulty of games already in progress.
- Not adding new difficulty variables the game does not support (v1).
- Anti-goal: a screen that looks or behaves foreign to the game, or that can start a game with a configuration the vanilla screen would reject.

## Design points

### 1. Screen layout - confirmed (mockup)
- Header: screen title, plus the chosen faction and map.
- Left: two groups, **Original** (stock presets) and **Custom**, then New copy, Delete and Import / export.
- Right: name with Revert and Save, summary tiles, weather timeline, then the settings form (Weather, Population, Resources, Other). The form is always visible, so there is no separate "Customize" step.
- Footer: Back, tutorial toggle, Start game.

### 2. Visualizations - confirmed (mockup)
All update live while editing. Summary tiles compare against Normal.
- Water depth needed to outlast the longest dry spell, for a 3x3 pool.
- First cycle and long-run cycle: wet and dry days.
- Minimum days until badtides, with the chance in the first possible cycle.
- Expected weather for the first 300 days, as a scrollable timeline with possible start windows, per-cycle help and the streak-rule tip.
- Length of each drought and each badtide, showing minimum and maximum.

These are exact expected values from the game's rules, not simulated random draws.

### 3. Custom difficulties - confirmed (mockup)
- **New copy** of the selected entry, **Rename** in place, **Delete** with confirmation, drag (or Alt + arrows) to reorder.
- Explicit **Save** and **Revert**. Switching away with unsaved changes asks first.
- Originals can be edited and started, but are only kept through **Save as**; the original never changes.
- Names: required, up to 40 characters, unique ignoring case.
- A star marks the difficulty selected when the screen opens; without one it opens on Normal.
- Import / export as JSON text.

### 4. Storage - confirmed
Customs are JSON files in the game's user-data area (not inside the mod folder, so updates do not erase them). One file per difficulty, with a schema version field.

### 5. Starting a game - confirmed
Start builds the same `NewGameConfiguration` the vanilla screen builds (`FactionId`, `MapFileReference`, `GameMode`, settlement name `""`), via `GameSceneLoader.StartNewGame`. Validation reuses the vanilla rules.

### 6. Tech - confirmed
Bindito-configured mod in `[Context("MainMenu")]`, UI built with the game's UI Toolkit. The Harmony mod is a required dependency (accepted 2026-12-18). See HANDOFF.md for how the panel gets swapped (proven in the game 2026-12-18).

## Constraints
- Game 1.1.2.9 (Unity 6000.5), targeting `netstandard2.1`.
- Must degrade safely if a game update changes `GameModeSpec` fields (disable our screen and fall back to vanilla rather than crash).
- Public repo: no decompiled game code is committed (`.reference/` is gitignored).
