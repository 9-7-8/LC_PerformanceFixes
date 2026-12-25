# 978's Performance Fixes

**Big modpack eating all your RAM? Long freeze when you land on Vow? Slow start-up?** This mod fixes memory and freeze problems that the other performance mods leave alone. It repeats nothing they do, so it sits next to LethalSponge, LethalPerformance, BaconMemory, CullFactory and the Faster Load patcher.

## What it fixes

- **The long freeze and memory jump on terrain moons (Vow and others) with Universal Radar.** Universal Radar rebuilds the whole terrain in full detail to draw its contour map. On a 379-mod pack that was a 13 second freeze and 1.5 GB of memory that never came back. With this mod: about 1 second and 54 MB. The contour map stays.
- **Hundreds of megabytes held by suits nobody is wearing (More Suits).** A suit's picture loads when it is on the rack page you are looking at or somebody wears it. With 136 suits that freed about 0.7 GB. Turning a rack page shows grey suits for a second or two while they load.
- **Too much memory used by mods' oversized textures.** By default (`Texture cap` at `Max1024`) mods' textures larger than 1024 pixels are made smaller and the game's own textures are left alone: about 0.8 GB less in one test. `Half` loads every texture at half size (about 2.3 GB less in the same test). `Off` changes nothing. Fonts and most menus are not touched.
- **The loading banner covering the screen while a moon loads.** It moves to a strip at the top, stops darkening the screen, and hides while a menu is open, so you can keep using the ship while you wait.
- **Slow start-up.** Many mods use a slow search inside Harmony while they load; this mod makes that search fast. On a 379-mod pack the main menu came up about 25 seconds sooner.

Each fix has its own switch, and a fix for a mod you don't have does nothing.

## What it needs

Lethal Company v81 and BepInExPack. Client-side: each player chooses for themselves, and nobody else needs it. The Universal Radar and More Suits fixes only act when those mods are installed.

## Settings

In `BepInEx/config/nine78.performancefixes.cfg`, or in game with LethalConfig (optional).

| Setting | Default | What it does |
|---|---|---|
| Universal Radar / Terrain detail | Medium | Full, High, Medium or Low. Full is Universal Radar's own behaviour. |
| Universal Radar / Enabled | true | Switch for the terrain fix. |
| Suits / Lazy suit pictures | true | Switch for lazy suit pictures. Needs a restart. |
| Suits / Keep suit pictures readable | false | Only for a mod that reads suit pixels directly. |
| Textures / Texture cap | Max1024 | Off, Max1024, Half or Quarter. Quarter is for machines very short on memory: it looks noticeably worse. |
| Textures / Leave vanilla textures alone | true | With Max1024, the game's own textures are never made smaller. Needs a restart. |
| Loading banner / Banner at the top | true | Switch for the banner fix. |
| Start-up / Fast type lookups | true | Switch for the start-up fix. Needs a restart. |

## Testing

Measured and tested on Lethal Company v81 with a 379-mod pack, hosting alone, and in two-copy runs on one PC with a small pack. The newest changes to suit pictures and the Max1024 cap have been built but not yet run in the game. Not yet played with a second player on the full pack.

## Source and licence

[github.com/9-7-8/LC_PerformanceFixes](https://github.com/9-7-8/LC_PerformanceFixes) (GPL-3.0). How each fix works: [developer notes](https://github.com/9-7-8/LC_PerformanceFixes/blob/master/DEVELOPERS.md). Made with AI assistance (Claude).
