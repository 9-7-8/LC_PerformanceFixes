# 978's Performance Fixes

**Big modpack eating all your RAM? Long freeze when you land on Vow?** This mod fixes memory and freeze problems that the other performance mods leave alone. It does nothing they already do, so it sits happily next to LethalSponge, LethalPerformance, BaconMemory, CullFactory and the Faster Load patcher.

## What it fixes

- **The long freeze and memory jump on terrain moons (Vow and others) with Universal Radar.** Universal Radar rebuilds the whole terrain in full detail to draw its contour map. On a 379-mod pack that was a 13 second freeze and 1.5 GB of memory that never came back. With this mod: about 1 second and 54 MB. The contour map stays.
- **Too much memory used by textures (optional, off by default).** Set `Texture cap` to `Half` and textures load at half size. On the same pack that freed 2.7 GB. The game draws at low resolution, so it is hard to see; fonts and menus are not touched.

Each fix has its own setting, and a fix for a mod you don't have does nothing.

## Settings (`BepInEx/config/nine78.performancefixes.cfg`, also in LethalConfig)

| Setting | Default | What it does |
|---|---|---|
| Universal Radar / Terrain detail | Medium | Full, High, Medium or Low. Full is Universal Radar's own behaviour. |
| Textures / Texture cap | Off | Off, Half or Quarter. Can be changed while playing. |

Client-side: each player chooses for themselves, and nobody else needs it.

## Testing

Tested on Lethal Company v81 with a 379-mod pack, hosting alone. Not yet tested with a second player. The texture cap has only been looked at inside the ship so far.

Made with AI assistance (Claude).
