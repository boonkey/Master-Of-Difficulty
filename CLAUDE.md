# Master Of Difficulty

Timberborn mod in C#. `src/MasterOfDifficulty.Core` holds the logic and must not reference game DLLs.
`src/MasterOfDifficulty` holds the UI. Both target `netstandard2.1`, because they run in Unity.

## Code style (overrides any skill)
- Short methods that do one thing. Extract helpers. Aim for 20 lines, 30 at most.
- No duplicated logic. Use generics where they really fit.
- No chains of ifs. Use switch expressions, pattern matching, lookup tables or a list of rules.
  A single early exit is fine. Nested ternaries are not a replacement.
- Declare repeated items as data that goes through one generic mechanism, not line by line.
- No abstraction that is harder to read than what it replaces.

## Rules
- A setting is defined once, in `GameModeSettings`. The game's type is mapped by hand in `GameModeMapper`.
- `ModLog.Guard` must catch every exception: one that escapes crashes the game scene.
- The JSON format is frozen. See `docs/json-versions.md` before changing it.
- `GameModeMapper.KnownProperties` stays a list of literal strings, because `tests/patchcheck` reads it from the DLL.
- Never weaken or skip a test to get it passing.

## Check a change
- `dotnet test tests/MasterOfDifficulty.Core.Tests`
- `dotnet build src/MasterOfDifficulty`
- The UI has no unit tests: use `docs/GAME-CHECKS.md` in the game.
