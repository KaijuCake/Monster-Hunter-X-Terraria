# Monster Hunter X Terraria

A tModLoader foundation for ranked hunts. Its playable weapons so far are the Rathalos greatsword, longsword, bow and light bowgun in two looks each, and a stand-in heavy bowgun, with Weapon Special (Mouse4) and Weapon Dodge (F) bindings. The low rank Rathalos fight is playable with a single-pose sprite.

## Develop locally

Install the .NET 8 SDK and launch stable tModLoader once. From its ModSources directory run:

```sh
git clone https://github.com/KaijuCake/Monster-Hunter-X-Terraria.git MHMod
cd MHMod
dotnet run --project tests
dotnet build MHMod.csproj
```

Keep the folder name MHMod so the internal mod name matches the assembly. The normal build imports the parent tModLoader.targets and packages the mod. Use Build + Reload in Develop Mods and check Controls for Weapon Special.

For standalone compilation, extract tModLoader v2026.10.3.1 outside the checkout and run:

```sh
dotnet build MHMod.csproj -p:BuildMod=false -p:TmlTargets="/absolute/path/to/tMLMod.targets"
```

## Try the greatsword

In a single player world, type `/greatsword` in chat to get both swords and a target dummy. This is a testing aid until they can be crafted.

| Input | Move |
| --- | --- |
| Hold and release left click | Slash, with three charge levels. Landing one at full charge unlocks the next: Charged, Heavy, then True. Each unlock lasts for one slash: a miss, a weaker charge or 2.5 seconds of waiting starts the chain over. The True slash ignores gravity and tumbles toward the cursor until it lands. |
| Right click | Shoulder tackle that ignores gravity and takes 65% less damage. With wings equipped it flies toward the cursor. During a charge, it keeps the charge. |
| Hold and release Weapon Special | Charged upswing. At full charge, an attack that hits you within 5 frames of release is parried and answered with a stronger swing. |

Damage and timing are placeholders in `Core/GreatSwordCombo.cs`. A new greatsword only needs an item class based on `GreatSwordItem`.

## Try the longsword

In a single player world, type `/longsword` in chat to get both swords and a target dummy.

| Input | Move |
| --- | --- |
| Left click, or hold it | Four quick cuts toward the cursor. Each one that lands fills the spirit gauge under the player. |
| Weapon Special, or hold it | Spirit cuts I, II, III and Roundslash, paid for with the gauge. Landing Roundslash raises the gauge level: white 1.1x damage for 45 seconds, yellow 1.2x for 40, red 1.4x for 35. A level that runs out drops by one. Without enough gauge, only a faint cut comes out. |
| Right click | Special sheathe. Also cuts the rest after any swing short. The sword slides into a sheath at the hip in a quarter of a second, and a parry can break that off early. Lasts 1.7 seconds, or while held. |
| Right click while sheathed | Parry with no dash, open for 14 frames: the body leans back behind the upright blade, and a parried blow is answered with a cut. It fills 40% of the gauge and makes Roundslash the next Special, which can replace the cut. |
| Weapon Special while sheathed | Iai Spirit Slash, a dash through enemies whose wounds open a moment later. It parries for 7 frames, and then deals 1.5x and keeps the gauge level. Without a parry it costs a level. |
| Left click while sheathed | Iai Slash, two fast cuts. If they land, the gauge fills by itself for 6 seconds. |
| Hold up and press Weapon Special | Helm Breaker, with a gauge level or more. The thrust has to land. It spends a level to leap up, steering over the target, then drops straight down and leaves a string of cuts behind. |

Damage and timing are placeholders in `Core/LongSwordSpirit.cs`. A new longsword only needs an item class based on `LongSwordItem`.

## Try the bow

In a single player world, type `/bow` in chat to get both bows and a target dummy. The bow needs no arrows.

| Input | Move |
| --- | --- |
| Hold and release left click | Fires one, two or three arrows by tier. Holding raises the tier, 1.8 seconds from the first to the third. Each shot in a row also starts one tier higher, and the shot after the third tier starts over. |
| Double tap left or right, or Weapon Dodge | Sidestep that keeps the charge. After a shot it raises the next one a tier, and after a third tier shot it holds the tier. Slipping through an attack early in the step avoids it and goes straight to the third tier. A dash accessory replaces the double tap and counts too. |
| Right click | Loads the next coating that has shots left. Hold to take the coating off. |
| Weapon Special | Dragon Piercer, a slow shot that hits again and again along its path. It charges for 1.5 seconds, or 1.1 straight after a shot. A sidestep cancels it before it fires. |

The crosshair glows orange when the first enemy in the line of fire is at the proper range. Pips under it show the tier, in the color of the coating. A panel at the left edge of the screen lists every coating and its shots left. The bar over it lights up at Dragon Piercer's own best range, 6 to 22 tiles.

| Coating | Effect | Best range in tiles | Shots | One shot back every |
| --- | --- | --- | --- | --- |
| None | | 10 to 28 | | |
| Power | 1.35x damage | 12 to 36 | 20 | 3 s |
| Close-range | 1.4x damage | 2 to 14 | 20 | 2.5 s |
| Pierce | Up to 4 hits at half damage | 16 to 34 | 20 | 3 s |
| Poison | Damage over 8 seconds | 8 to 24 | 15 | 4 s |
| Paralysis | Stops the target for 3 seconds, 1.7 for bosses | 6 to 20 | 10 | 6 s |
| Sleep | Sleeps for 6 seconds, 3 for bosses. The hit that wakes it deals double. | 14 to 32 | 10 | 6 s |
| Blast | An explosion for 8x an arrow | 8 to 22 | 15 | 4 s |
| Exhaust | 35% slower and 25% weaker on contact for 6 seconds | 4 to 16 | 10 | 5 s |

Arrows deal 1.2x in range and 0.7x outside it, and each tier adds 2 tiles to the far end. Firing a coating starts its refill wait over, so it only refills while you use something else. The last five build up with each arrow, half as fast out of range, and take longer on bosses and each time they repeat. Worms and other creatures made of parts cannot be paralyzed, put to sleep or exhausted. Coating numbers are placeholders in `Core/Coatings.cs`. Damage and timing are placeholders in `Core/BowCombo.cs`. A new bow only needs an item class based on `BowItem`.

## Try the bowguns

In a single player world, type `/bowgun` in chat to get both looks of each gun and a target dummy. They need no ammo items. The heavy bowgun is a stand-in with a plain sprite, not a monster's weapon.

| Input | Light bowgun | Heavy bowgun |
| --- | --- | --- |
| Left click | Bursts of three. Reloads in 0.8 seconds when empty. | Single hard shots. Reloads in 1.7 seconds when empty. |
| Right click | Normal, Flaming, Poison, Sticky | Normal, Pierce, Spread, Cluster |
| Weapon Special | Wyvernblast Counter: drops a charge and hops back. A hit in the first quarter second is avoided and sets it off at the attacker for double damage. Otherwise it goes off when shot (1.5x) or touched. 10 seconds to recharge, 4 after a counter. | Sniper shot: hold for a second to aim, release for one huge round that goes through every enemy in line. Letting go early costs nothing. 30 seconds to recharge. |
| Only this gun | Full movement speed. Double tap left or right, or Weapon Dodge, sidesteps and reloads at once. | Slow on foot. Landing shots in a row adds up to 32% damage. A shield halves damage from the front while not firing or reloading. |

Special ammo is limited and slowly comes back, and an empty special ammo falls back to Normal. Under the crosshair are the loaded rounds, the Special's recharge and the heavy gun's damage bonus. The panel at the left edge of the screen lists every ammo as loaded, magazine size and spare. Damage and timing are placeholders in `Core/Bowguns.cs`. A new bowgun only needs an item class based on `BowgunItem`. The item sprites come from `python tools/bowgun_sprites.py`.

## Try the Rathalos fight

In a single player world, type `/rathalos` in chat to start the fight, and again to end it.

| Move | What it does |
| --- | --- |
| Fireballs | Two shots from the air, three when enraged. |
| Talon dive | Climbs, pauses, then swoops through you. Poisons. |
| Charge | Lines up beside you and rushes across. |
| Tail spin | A full turn that hits everything close by. |
| Backstep fireball | Leaps away and sets the ground on fire. |

Gold sparks under its feet mean a dive, charge, spin or backstep is about to start. Touching it is safe unless it is attacking. Enough damage knocks it to the ground for a moment. At half health it roars and gets faster. Damage and timing are placeholders in `Core/WyvernMoves.cs`. The sprite is `Content/Bosses/Rathalos/Rathalos.png`, a single pose by Ray that faces left. The wingbeat in `Rathalos_Fly.png` is cut from it.

## Animated sprites

The moving art is built from the still sprites, so a changed sprite only needs `python tools/animation_sheets.py` run again (Pillow and numpy).

| Layer | Where | Use it for |
| --- | --- | --- |
| Glow strip | `<Sprite>_Glow.png`, drawn at full brightness over the sprite | Parts that burn. Set `GlowTexture` on a sword, and pick the lit colours in the script. |
| Slash arc | `Content/Effects/FireSlash.png`. The longsword has its own wings of fire and scales: `WingSlash.png` and `WingSlashBig.png` for cuts, `SpinSlash.png` for spins and dives, `SpiritThrust.png` for stabs | Swings. It grows with the blade, then burns out. Override `SlashTexture` for another element. |
| Effects | `Content/Dusts/FireEffects.cs` | `FlameLick`, `ScaleShard`, `EmberStreak`, `HeatBurst`, `SlashSpark`, `ShockRing` and `ImpactFlash`, spawned like any dust. |
| Wingbeat | `Rathalos_Fly.png` and its glow | Cut from the still picture into wings, tail and body. |

## Try the buff items and horns

In a single player world, type `/buffitems` in chat to get 20 of each consumable and one of each horn. This is a testing aid until they can be obtained.

| Item | Effect |
| --- | --- |
| Might Berry | +8% damage for 3 minutes |
| Demon Drug | +15% damage for 5 minutes |
| Mega Demon Drug | +30% damage until death, replaces Demon Drug |
| Adamant Berry | +6 defense for 3 minutes |
| Armor Juice | +12 defense for 5 minutes |
| Mega Armorskin Potion | +20 defense and 15% less damage taken until death, replaces Armor Juice |
| Field Horn | Water Candle effect on the user for 3 minutes |
| Health Horn | Heals the team for 25% of maximum life, 45 second cooldown |
| Antidote Horn | Cures the team of debuffs that the Nurse can remove |
| Demon Horn | +5% damage for the team for 3 minutes |
| Armor Horn | +4 defense for the team for 3 minutes |

Berries, drinks and horns stack with each other. Horns are reusable and reach teammates within 100 tiles. Players without a team count as one team unless both have PvP on. The numbers are placeholders in `Core/SupportBalance.cs`. The sprites, buff icons and horn sound are placeholders made by `python tools/support_sprites.py`.

## Try the cat companion

In a single player world, type `/cat` in chat to get the Trail Lantern, then use it to call Wick. Wick is an original lantern cat in a ranger's hat and coat, in the role of a hunter's helper. It goes in the pet slot, gives a little light and does not fight.

| When | Wick |
| --- | --- |
| You move | Trots behind you, and hops over walls and gaps |
| You get far ahead, or it gets stuck | Floats after you on its lantern |
| You stand still for 12 seconds | Sits down, then naps |
| A boss you fought nearby dies | Cheers |

`python tools/wick_sprites.py` draws every frame (Pillow). The frame ranges in `Content/Projectiles/Pets/Wick.cs` must match the order there.

## Parallel work

Claim one row per branch. Keep the shared contracts stable and coordinate changes to MHMod.cs, Core and localization with the integrator. Paths for planned content can be created when needed.

| Area | Owner paths | First acceptance check |
| --- | --- | --- |
| Encounter integration | Common/MHGlobalNPC.cs, Common/Hunts/ | A dedicated summon during a matching live boss starts one server-owned intro. Ordinary spawns stay unchanged. |
| Presentation | Common/CutsceneSystem.cs, Effects/ | Camera and input restore on completion, death and cancellation. Dedicated servers skip visuals. |
| Boss AI | Content/Bosses/ | One original test boss synchronizes attack, timer, enrage and sever state using ai slots 0–3. |
| Rewards | Common/Rewards/, Content/Materials/ | One victory grants host loot, progression credit and rank materials once. Despawn grants nothing. |
| Equipment | Content/Items/, Common/Players/ | Route primary, secondary and Special to one held weapon. Verify six levels and armor recipes. |
| Weapon sprites | Art/Weapons/ | Every boss has eight sprites that share a palette. See [the sprite guide](Art/Weapons/README.md). |
| Support | Content/Support/, UI/ | Prototype upgradeable companions, decorations, horns and food independently of combat. |

## Integration order

1. Start with a single host and non-consumable test summon. The server selects the spec and validates the host, player, item and milestone before calling TryAmbush. The current helper checks rank and held item only after basic entity checks.
2. Hand off the Hunt instance and host identity to a world coordinator before removing the host. The per-NPC component alone cannot survive replacement. Sync intro timing to clients and call BeginFight once. Cancel on failed spawn or wipe.
3. Gate reward resolution on TryComplete. Test vanilla progression and loot in single player and with two clients, including disconnect and refight. Avoid granting host rewards during the intro.
4. Expand to three pre-hardmode, four hardmode and five post-Moon Lord encounters. Rank follows the world at hunt start. The draft maps weapon levels 1–2, 3–4 and 5–6 to Low, High and Master. Individual milestones and balance remain content decisions.

Run the smoke project and compile before merging. Smoke checks cover the pure state machine and progression only. Report in-game validation separately.
