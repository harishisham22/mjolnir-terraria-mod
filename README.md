# Mjolnir for Terraria

A tModLoader (1.4.4) mod that adds Mjolnir, a throwable melee hammer inspired by the Marvel Cinematic Universe.

| Control | What it does |
| --- | --- |
| Left click | Throws the hammer. It ignores gravity, passes through enemies, and stops at the first block or the edge of the screen. It fires lightning the whole time, including while it rests there. |
| Hold left click | Spins the hammer into a barrier facing the cursor. It destroys enemy projectiles, blocks boss beams, halves contact damage from that side, and hurts enemies that touch it. |
| Right click | Calls the hammer back, through walls if needed. |
| Hold right click | Fires a cone of lightning from the hammer. If the hammer is away, it returns first. |

Crafted at the Ancient Manipulator from 1 Paladin's Hammer, 10 Solar Fragments and 12 Luminite Bars.

## Build it

1. Copy the `MjolnirMod` folder into `Documents/My Games/Terraria/tModLoader/ModSources`. Keep the folder name, because tModLoader uses it as the mod's name.
2. In tModLoader, open **Workshop > Develop Mods** and choose **Build + Reload** next to Mjolnir.

## Tuning

- Damage, knockback and recipe: `MjolnirMod/Items/Mjolnir.cs`
- Barrier size, cone range and how long a hold takes: constants at the top of `MjolnirMod/Projectiles/MjolnirHeld.cs`
- Throw speed and the thrown hammer's lightning: constants at the top of `MjolnirMod/Projectiles/MjolnirThrown.cs`
