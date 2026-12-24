# 978's Performance Fixes

**Big modpack eating all your RAM? Long freeze when you land on Vow?** This mod fixes memory and freeze problems that the other performance mods leave alone. It does nothing they already do, so it sits happily next to LethalSponge, LethalPerformance, BaconMemory, CullFactory and the Faster Load patcher.

## What it fixes

- **The long freeze and memory jump on terrain moons (Vow and others) with Universal Radar.** Universal Radar rebuilds the whole terrain in full detail to draw its contour map. On a 379-mod pack that was a 13 second freeze and 1.5 GB of memory that never came back. With this mod: about 1 second and 54 MB. The contour map stays.
- **Hundreds of megabytes held by suits nobody is wearing (More Suits).** More Suits loads every suit's picture when the lobby starts and keeps them all. With this mod a suit's picture loads when it is on the rack page you are looking at or somebody wears it. With 136 suits that freed 0.7 GB. Turning a rack page shows grey suits for a second or two while they load.
- **The loading banner covering the screen while a moon loads.** It moves to a strip at the top, stops darkening the screen, and hides while a menu is open, so you can keep using the ship (terminal, suits, arcade) while you wait.
- **Slow start-up.** Many mods use a slow search inside Harmony while they load; this mod makes that search fast. On a 379-mod pack the main menu came up about 25 seconds sooner.
- **Too much memory used by mods' oversized textures.** By default (`Texture cap` at `Max1024`) mods' textures larger than 1024 pixels are made smaller while the game loads; the game's own textures are left alone. That was 0.8 GB less on a 379-mod pack, with no difference we could see in side-by-side pictures. Set it to `Off` to change nothing, or to `Half` and every texture loads at half size (that freed 2.7 GB on the same pack). The game draws at low resolution, so it is hard to see; fonts and menus are not touched.

Each fix has its own setting, and a fix for a mod you don't have does nothing.

## Settings (`BepInEx/config/nine78.performancefixes.cfg`, also in LethalConfig)

| Setting | Default | What it does |
|---|---|---|
| Universal Radar / Terrain detail | Medium | Full, High, Medium or Low. Full is Universal Radar's own behaviour. |
| Universal Radar / Enabled | true | Switch for the terrain fix. |
| Suits / Lazy suit pictures | true | Switch for lazy suit pictures. Takes effect after a restart. |
| Textures / Texture cap | Max1024 | Off, Max1024, Half or Quarter. Quarter is for machines very short on memory: it looks noticeably worse. |
| Textures / Leave vanilla textures alone | true | With Max1024, the game's own textures are never made smaller. Takes effect after a restart. |
| Loading banner / Banner at the top | true | Switch for the banner fix. Can be changed while playing. |
| Start-up / Fast type lookups | true | Switch for the start-up fix. Takes effect after a restart. |

Client-side: each player chooses for themselves, and nobody else needs it.

## Testing

Tested on Lethal Company v81 with a 379-mod pack, hosting alone. Not yet tested with a second player. Lazy suits was checked on the suit rack across four pages and a suit change. The texture cap has only been looked at inside the ship so far.

Made with AI assistance (Claude).
