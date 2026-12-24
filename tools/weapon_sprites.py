"""Track and export the boss weapon sprites. Needs Python 3 and Pillow.

python tools/weapon_sprites.py status   refresh the progress table in Art/Weapons/README.md
python tools/weapon_sprites.py export   copy finished sprites into Content/Items/Weapons at 2x
"""
import json
import re
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "Art" / "Weapons"
OUT = ROOT / "Content" / "Items" / "Weapons"
WEAPONS = ["GreatSword", "LongSword", "DualBlades", "Gunlance",
           "HeavyBowgun", "LightBowgun", "Bow", "InsectGlaive"]
NAME = re.compile(rf"({'|'.join(WEAPONS)})(_Lv[2-6])?")
START, END = "<!-- progress:start -->", "<!-- progress:end -->"


def load(entry):
    """Return the boss's drawn sprites by name, such as Bow or Bow_Lv3. Blank canvases are left out."""
    sprites = {}
    skip = entry.get("skip", [])
    if unknown := set(skip) - set(WEAPONS):
        sys.exit(f"Unknown weapon in skip for {entry['boss']}: {', '.join(sorted(unknown))}")
    for path in sorted((ART / entry["boss"]).glob("*.png")):
        if not NAME.fullmatch(path.stem):
            sys.exit(f"Unexpected sprite name: {path.relative_to(ROOT)}")
        if path.stem.split("_")[0] in skip:
            sys.exit(f"{entry['boss']} skips this weapon in roster.json: {path.relative_to(ROOT)}")
        with Image.open(path) as source:
            image = source.convert("RGBA")
        if image.getchannel("A").getbbox():
            sprites[path.stem] = image
    return sprites


def status(roster):
    lines = ["| Boss | Stage | " + " | ".join(WEAPONS) + " |",
             "| --- | --- |" + " :-: |" * len(WEAPONS)]
    done = upgrades = total = 0
    for entry in roster:
        sprites = load(entry)
        skip = entry.get("skip", [])
        total += len(WEAPONS) - len(skip)
        cells = []
        for weapon in WEAPONS:
            if weapon in skip:
                cells.append("–")
                continue
            extra = sum(name.startswith(f"{weapon}_Lv") for name in sprites)
            done += weapon in sprites
            upgrades += extra
            cells.append(("✅" if weapon in sprites else "⬜") + (f" +{extra}" if extra else ""))
        lines.append(f"| [{entry['boss']}]({entry['boss']}/) | {entry['stage']} | " + " | ".join(cells) + " |")
    summary = f"{done} of {total} base sprites started, plus {upgrades} upgrade sprites."
    guide = ART / "README.md"
    before, rest = guide.read_text(encoding="utf-8").split(START)
    after = rest.split(END)[1]
    table = "\n".join(lines)
    guide.write_text(f"{before}{START}\n{summary}\n\n{table}\n{END}{after}", encoding="utf-8", newline="\n")
    print(summary)


def export(roster):
    count = 0
    for entry in roster:
        boss = entry["boss"]
        for name, image in load(entry).items():
            target = OUT / boss / f"{boss}{name}.png"
            target.parent.mkdir(parents=True, exist_ok=True)
            image.resize((image.width * 2, image.height * 2), Image.Resampling.NEAREST).save(target)
            count += 1
    print(f"Exported {count} sprites.")


if __name__ == "__main__":
    commands = {"status": status, "export": export}
    if len(sys.argv) != 2 or sys.argv[1] not in commands:
        sys.exit(__doc__)
    commands[sys.argv[1]](json.loads((ART / "roster.json").read_text(encoding="utf-8")))
