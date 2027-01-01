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

tModLoader names a project after its folder, so the folder must be called `Mjolnir`:

```
cd "Documents/My Games/Terraria/tModLoader/ModSources"
git clone -b main https://github.com/harishisham22/mjolnir-terraria-mod Mjolnir
```

Then in the game, open **Workshop > Develop Mods** and choose **Build + Reload** next to Mjolnir.

## Tuning

- Damage, knockback and recipe: `Items/MjolnirItem.cs`
- Barrier size, cone range and how long a hold takes: constants at the top of `Projectiles/MjolnirHeld.cs`
- Throw speed and the thrown hammer's lightning: constants at the top of `Projectiles/MjolnirThrown.cs`
