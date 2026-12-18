# Versioning

The mod's version follows the game's: `<game version it was built and tested against>`, with a fourth number added only if we release twice for the same game build. Release 1 is `1.1.2.9` for Timberborn 1.1.2.9.

Why: this is how most Timberborn mods are numbered (for example Leaf Coats 1.1.2.7 and Emberpelts 1.1.2.7 in `version-1.1`, SmartPower and TimberUi per game version folder), and the game's own docs say a `version-x` folder is named after the game version.

How the game uses it (official wiki, "Mod directory structure"):
- The game loads the `version-x` folder closest to, but not higher than, its own version. Ours is `version-1.1`.
- `MinimumGameVersion` in `manifest.json` is the oldest game that may load the mod. There is no maximum.

When the game updates:
1. Run the "Game update" QA stage.
2. If it passes, set `Version` to the new game version and add a changelog entry. Keep `MinimumGameVersion` at the oldest game version that was tested.
3. If the game changes in a way that breaks 1.1 builds, add a new `version-<game version>` folder and keep the old one for older games.
