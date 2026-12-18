# Master Of Difficulty

A Timberborn mod. Version 1.1.2.9 (the version follows the game, see [docs/VERSIONING.md](docs/VERSIONING.md)).

- [Concept](docs/CONCEPT.md): what we are building
- [Handoff](docs/HANDOFF.md): how the game works today and open questions
- [UI mockup](docs/mockup/index.html): open it in a browser; nothing in it talks to the game

## For players

The mod replaces the new-game difficulty screen. The screen shows what the settings do: the water needed, the weather of the first 300 days, and how long droughts and badtides last. You can copy, rename, reorder and star your own difficulties, and import and export them as text. The original difficulties are never changed.

Status: first release. It passed automated in-game runs; the manual checks in [docs/GAME-CHECKS.md](docs/GAME-CHECKS.md) are still being played. The screen is in English only.

You need:

- Timberborn 1.1.2.9 or later
- The Harmony mod, version 2.3.3 or later

Your difficulties are stored in `Documents\Timberborn\MasterOfDifficulty`, one JSON file each. They stay there when the mod is updated or removed.

If something goes wrong, the game's own new-game screen opens instead. Player.log has lines starting with `[MasterOfDifficulty]` that say what happened.

Changes are listed in [CHANGELOG.md](CHANGELOG.md). The mod is under the [MIT license](LICENSE).

## For developers

You need the .NET 8 SDK and the game installed by Steam in its default folder (`C:\Program Files (x86)\Steam\steamapps`). If your Steam library is somewhere else, change `SteamApps` in `Directory.Build.props`. The build also reads `0Harmony.dll` from the Steam workshop folder (`workshop\content\1062090\3284904751`), so the Harmony mod must be downloaded.

From the repository root:

```
dotnet build -c Release
dotnet test
```

The mod is written to `src\MasterOfDifficulty\bin\dist\version-1.1`. To install it, copy the `version-1.1` folder into `Documents\Timberborn\Mods\Master Of Difficulty`, so that it ends up as `Documents\Timberborn\Mods\Master Of Difficulty\version-1.1`. The build never installs anything by itself.

Projects:

- `src\MasterOfDifficulty.Core`: the logic, with no game types
- `src\MasterOfDifficulty`: the mod (Harmony patch and UI)
- `tests\MasterOfDifficulty.Core.Tests`: xUnit tests for the logic

The checks that need the game are listed in [docs/GAME-CHECKS.md](docs/GAME-CHECKS.md). The automated in-game runs are described in the QA plan; the manual rows are still being played.
