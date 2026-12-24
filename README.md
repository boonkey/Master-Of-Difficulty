# Master Of Difficulty

A Timberborn mod that gives you a better difficulty screen when you start a new game.

It shows what the settings actually do: how much water you'll need, what the weather looks like for the first 300 days, and how long droughts and badtides last. You can also make your own difficulties, sort and star them, and share them as text. The original ones stay as they are.

You need Timberborn 1.1.2.9 or later and the Harmony mod (2.3.3 or later).

It speaks English, German, French, Spanish, Italian, Brazilian Portuguese, Polish, Russian, Ukrainian, Turkish, Japanese, Korean, Simplified Chinese, Traditional Chinese and Thai. The translations were made by AI and native speakers haven't checked them, so [corrections are welcome](docs/TRANSLATING.md).

Your difficulties are saved in `Documents\Timberborn\MasterOfDifficulty`, and they stay there if you update or remove the mod.

If the mod breaks, you'll get the normal new-game screen instead. Look for `[MasterOfDifficulty]` in Player.log to see what went wrong.

## Building it

You need the .NET 8 SDK, plus Timberborn and Harmony installed through Steam. If your Steam library isn't in the default folder, change `SteamApps` in `Directory.Build.props`.

```
dotnet build -c Release
dotnet test
```

Then copy `src\MasterOfDifficulty\bin\dist\version-1.1` into `Documents\Timberborn\Mods\Master Of Difficulty`.

[Changelog](CHANGELOG.md) · [MIT license](LICENSE)
