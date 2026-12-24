# Boss weapon sprites

There are 12 bosses with up to 8 weapons each. Rathalos has no heavy bowgun, so there are 95 base sprites before upgrades. Every base sprite already has a blank, transparent canvas waiting in its boss folder.

## Draw a sprite

1. Pick an empty box in the progress table and tell the others you are taking it.
2. Open the canvas, such as `Rathalos/GreatSword.png`, in Aseprite, Piskel, GIMP or any pixel art editor.
3. Put the matching image from `Templates/` on a layer underneath. The grey shape shows the direction and rough size, and the red pixels show where the hand goes. Hide or delete that layer before saving.
4. Draw at normal size and save over the same PNG. Do not scale it up, because the export step doubles it to match Terraria's chunky 2×2 pixels.
5. Run `python tools/weapon_sprites.py status` from the repository root to tick the box, then commit.

Use hard edges with a fully transparent background, no blur or soft brushes. Take the colors and materials from the monster, and use one palette for all eight of its weapons so they read as a set. Draw original art rather than copying game files.

## Canvas sizes

These are starting sizes. A sprite can use a bigger canvas if the design needs it.

| Weapon | Canvas | Size in game | Direction |
| --- | --- | --- | --- |
| GreatSword | 40×40 | 80×80 | Grip bottom left, tip top right |
| LongSword | 40×40 | 80×80 | Grip bottom left, tip top right |
| DualBlades | 26×26 | 52×52 | Both blades in one sprite, tips top right |
| Gunlance | 44×44 | 88×88 | Grip bottom left, muzzle top right |
| HeavyBowgun | 44×18 | 88×36 | Muzzle facing right |
| LightBowgun | 32×14 | 64×28 | Muzzle facing right |
| Bow | 16×34 | 32×68 | Upright, string on the left |
| InsectGlaive | 44×44 | 88×88 | Main blade top right |

Kinsects, arrows, shells and swing effects are not included yet.

## Upgraded looks

Weapons have six levels: 1–2 are Low rank, 3–4 High and 5–6 Master. The plain file, such as `GreatSword.png`, is the first look. To give an upgrade its own look, copy that file, add the level where the new look begins, and draw over it:

| File | Used for |
| --- | --- |
| `GreatSword.png` | The first look, kept until a higher one exists |
| `GreatSword_Lv3.png` | Level 3 and up |
| `GreatSword_Lv5.png` | Level 5 and up |

Any level from `_Lv2` to `_Lv6` works, and a weapon only needs files for the levels where it changes. Finish the base look first so its upgrades can build on it. In the progress table, `✅ +2` means the base and two upgraded looks are drawn. The item code that switches looks by level has not been written yet.

## Progress

<!-- progress:start -->
7 of 95 base sprites started, plus 7 upgrade sprites.

| Boss | Stage | GreatSword | LongSword | DualBlades | Gunlance | HeavyBowgun | LightBowgun | Bow | InsectGlaive |
| --- | --- | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: |
| [Rathalos](Rathalos/) | Pre-Hardmode | ✅ +1 | ✅ +1 | ✅ +1 | ✅ +1 | – | ✅ +1 | ✅ +1 | ✅ +1 |
| [Diablos](Diablos/) | Pre-Hardmode | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [Lagiacrus](Lagiacrus/) | Pre-Hardmode | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [Zinogre](Zinogre/) | Hardmode | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [GoreMagala](GoreMagala/) | Hardmode | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [Brachydios](Brachydios/) | Hardmode | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [Nergigante](Nergigante/) | Hardmode | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [Teostra](Teostra/) | Post-Moon Lord | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [KushalaDaora](KushalaDaora/) | Post-Moon Lord | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [Kirin](Kirin/) | Post-Moon Lord | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [Alatreon](Alatreon/) | Post-Moon Lord | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
| [Fatalis](Fatalis/) | Post-Moon Lord | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ | ⬜ |
<!-- progress:end -->

## Change a boss or its stage

`roster.json` lists the bosses in order with the stage each one belongs to. To move a boss, edit its `stage`. To rename one, change its `boss` value and rename its folder to match, without spaces because the name becomes part of the item name in code. If a boss does not have a weapon, add it to that boss's `skip` list, such as `"skip": ["HeavyBowgun"]`, and delete its canvas; the progress table then shows –. Then run the `status` command.

## Put finished sprites in the mod

```sh
pip install pillow
python tools/weapon_sprites.py export
```

This writes doubled copies to `Content/Items/Weapons/<Boss>/<Boss><Weapon>.png`, where tModLoader finds the base look automatically for an item class of the same name in the matching namespace. Upgraded looks keep their `_Lv` ending. The `Art` folder itself is left out of the built mod.
