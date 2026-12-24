"""Writes two fake translations of enUS.csv for layout checks in the game.

    python make_pseudo.py <output folder>

deDE.csv: accented letters, about 40% longer, inside « ».
jaJP.csv: Japanese characters and no spaces.
A screen that shows plain English with either of them has missed a text.
"""
import csv
import io
import math
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
ENGLISH = REPO / "src" / "MasterOfDifficulty" / "Localizations" / "enUS.csv"
# Placeholders and colour markers stay as they are.
KEEP = re.compile(r"(\{\d+\}|\[temperate\]|\[drought\]|\[badtide\]|\[mix\])")
ACCENTS = str.maketrans("abcdeghijklmnorstuwyzABCDEGHIJKLMNORSTUWYZ",
                        "äƀçđéĝĥïĵķłɱñöŕšŧüŵÿžÄƁÇĐÉĜĤÏĴĶŁṀÑÖŔŠŦÜŴŸŽ")
KANA = "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめも"
FILLER = "lörem ïpsüm dölör sït ämet "


def plain(text):
    return KEEP.sub("", text)


def german(form):
    out = "".join(part if i % 2 else part.translate(ACCENTS) for i, part in enumerate(KEEP.split(form)))
    extra = math.ceil(len(plain(form)) * 0.4)
    if re.search("[A-Za-z]", plain(form)) and extra > 1:
        out += " " + (FILLER * (extra // len(FILLER) + 1))[:extra - 1].strip()
    return "«" + out + "»"  # marks the game's font has


def japanese(form):
    count = 0

    def word(match):
        nonlocal count
        letters = math.ceil(len(match.group()) / 2)
        chars = "".join(KANA[(count + i) % len(KANA)] for i in range(letters))
        count += letters
        return chars

    out = "".join(part if i % 2 else re.sub("[A-Za-z]+", word, part) for i, part in enumerate(KEEP.split(form)))
    return out.replace(" ", "")


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    folder = Path(sys.argv[1]).resolve()
    if folder == REPO / "src" or REPO / "src" in folder.parents:
        sys.exit("Never write into src.")
    folder.mkdir(parents=True, exist_ok=True)
    rows = list(csv.reader(io.StringIO(ENGLISH.read_text(encoding="utf-8"))))[1:]
    for language, change in (("deDE", german), ("jaJP", japanese)):
        with open(folder / (language + ".csv"), "w", encoding="utf-8", newline="") as file:
            writer = csv.writer(file, lineterminator="\n")
            writer.writerow(["ID", "Text", "Comment"])
            for key, text, comment in rows:
                forms = text.split("|")
                # One form for Japanese; German ordinals may only have one or two.
                if language == "jaJP" or comment.startswith("[ordinal]"):
                    forms = forms[-1:]
                writer.writerow([key, "|".join(change(f) for f in forms), comment])
        print(folder / (language + ".csv"))


if __name__ == "__main__":
    main()
