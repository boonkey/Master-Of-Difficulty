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

## Releasing

`Version` in `manifest.json` is the only place the number is written; the DLLs and the `Version` line in Player.log take it from there.

1. Give the version its changelog entry.
2. `dotnet test`, then `dotnet build -c Release`.
3. Copy everything inside `src/MasterOfDifficulty/bin/dist` (`version-1.1` and `thumbnail.png`) into `Documents\Timberborn\Mods\Master Of Difficulty`. Delete the old `version-1.1` there first, so no old file is uploaded. Leave `workshop_data.json` where it is.
4. Run the [game checks](GAME-CHECKS.md) on this build.
5. Upload from the game (Upload to Steam Workshop). The thumbnail must be under 1 MB.
6. The upload writes `workshop_data.json` into the mod folder. It holds the Workshop item's id, which later updates need, so copy it into the root of the repository and commit it. If the mod folder ever loses it, copy it back before uploading.
7. Tag the commit `v<version>` and push the tag.
