# Translating Master Of Difficulty

The mod's texts are in [src/MasterOfDifficulty/Localizations](../src/MasterOfDifficulty/Localizations), one CSV file for each language (`deDE.csv`, `plPL.csv` and so on). `enUS.csv` is the original. The translations were made by AI and native speakers haven't checked them, so corrections are welcome.

## The file

- Each row is `ID,Text,Comment`. Change only the `Text` cell. The comment says where the text is shown and whether it has to be short.
- Save as UTF-8 without a byte-order mark. No empty lines, and no space at the start or end of a cell.
- Put a cell in `"` quotes if it contains a comma or a `"`, and write a `"` inside it as `""`. A broken file can stop the game from loading.
- `{0}`, `{1}` are filled in by the mod with numbers or names. Keep them all. You can change their order.

## Plural forms

A row whose comment starts with `[plural]` can have several forms, separated by `|`. Give one form if the word never changes, or all the forms your language has.

- English has two, *one* and *other*: `{0} block|{0} blocks` shows "1 block", "3 blocks".
- Polish has four, *one*, *few*, *many* and *fraction*: `{0} blok|{0} bloki|{0} bloków|{0} bloku` shows "1 blok", "3 bloki", "5 bloków", "2,5 bloku".

Russian and Ukrainian also have four. Japanese, Korean, Chinese, Thai and Turkish have one. In a range like "4–8 days", the form follows the last number.

A row whose comment starts with `[ordinal]` turns a number into "3rd". Give one form for every number, or two: *first|all others*.

## Colour markers

`[temperate]`, `[drought]`, `[badtide]` and `[mix]` draw a coloured square before the next word. Keep each one, next to the word it belongs to.

## Trying a change

Edit the file in the installed mod's `version-1.1\Localizations` folder and restart the game. A Workshop update replaces that folder, so keep a copy of your work.

## Sending a fix

Open an issue or a pull request on the mod's GitHub page with the changed rows, or the whole file. `dotnet test` checks the files.
