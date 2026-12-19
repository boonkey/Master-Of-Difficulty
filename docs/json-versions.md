# JSON versions

Every JSON file this mod writes carries an integer `"schema"` as its first key. One constant, `DifficultyJson.Schema`, is the single source for all of them. A file whose `schema` is missing, not an integer, or not the current number is not loaded (a difficulty file is reported as unreadable; `_index.json` is ignored and the order falls back to name).

This is separate from the mod's release number (`manifest.json` `Version`, see [VERSIONING.md](VERSIONING.md)).

## Current state

| File | Written by | `schema` | Notes |
|------|-----------|----------|-------|
| `<id>.json` in the user data folder | `DifficultyJson.ToFile` | 1 | One custom difficulty. Keeps numbers behind a switched-off hazard. |
| `_index.json` in the same folder | `DifficultyStore.WriteIndex` | 1 | Order and starred id. |
| Exported difficulty text | `DifficultyJson.Export` | 1 | Effective values only. Import also accepts the game's own `GameModeSpec` files, which have no `schema`. |

Not versioned by us: the `manifest.json` files (Timberborn's format), QA scenarios, and the test-only files in `tests/golden` that are not `*-v<N>.json` samples.

## History

| `schema` | Mod release | Change |
|----------|-------------|--------|
| 1 | 1.1.2.9 | First format. No migration: there were no users before it. |

## Changing the format

A change that old files cannot satisfy needs all of these in the same commit:
1. Raise `DifficultyJson.Schema`.
2. Decide how to treat older files: migrate them on load, or reject them. Today anything not the current number is rejected, so rejecting is the default.
3. Add a row to History above and update the Current state table.
4. Freeze a sample of the new format as `tests/golden/<file>-v<N>.json`. Keep the old samples; they pin what older files looked like.
5. Update `ExpectedSchema` in `SchemaVersionTests.cs`.

`SchemaVersionTests` fails if the constant moves without step 5, and loads the frozen samples so format drift shows up as a failing test.

Adding an optional key does not need a bump: unknown keys are ignored on read.
