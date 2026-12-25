# 978's Performance Fixes

A Lethal Company mod for big modpacks that use too much RAM, start slowly or freeze when landing. It fixes memory and
freeze problems that other performance mods leave alone, and repeats nothing that LethalSponge, LethalPerformance,
BaconMemory, CullFactory, Lazy Cosmetics, LazyMoons or the Faster Load AssetBundles patcher already do.

## What you get

- **No long freeze on terrain moons with Universal Radar.** Universal Radar rebuilds the whole terrain in full detail
  for its contour map. On Vow in a 379-mod pack that was a 13 second freeze and 1.5 GB of memory that never came back.
  With this mod: about 1 second and 54 MB. The contour map stays.
- **Suit pictures load when they are needed (More Suits).** A suit's picture loads when it is on the rack page you are
  looking at or somebody wears it, not all at once when the lobby starts. With 136 suits that freed about 0.7 GB.
- **Smaller textures.** By default, mods' textures larger than 1024 pixels are made smaller and the game's own
  textures are left alone: about 0.8 GB less in one test. `Half` halves every texture (about 2.3 GB less in the
  same test).
- **The loading banner out of the way.** While a moon loads, the banner sits in a strip at the top, doesn't darken the
  screen and hides while a menu is open.
- **Faster start-up.** A slow search inside Harmony that many mods use while loading is made fast. On the same pack
  the main menu came up about 25 seconds sooner.

Each fix has its own switch, and a fix for a mod you don't have does nothing.

## What it needs

- Lethal Company v81 and BepInEx 5 (BepInExPack).
- Client-side: each player chooses for themselves, and nobody else in the lobby needs it.
- Works with, and only acts when they are installed: Universal Radar with TerraMesh, More Suits. LethalConfig is optional.

## Settings

In `BepInEx/config/nine78.performancefixes.cfg`, or in game with LethalConfig.

<details>
<summary>All settings</summary>

| Section / setting | Default | Values |
|---|---|---|
| Universal Radar / Terrain detail | Medium | Full (Universal Radar's own), High, Medium, Low |
| Universal Radar / Enabled | true | true, false |
| Suits / Lazy suit pictures | true | true, false (needs a restart) |
| Suits / Keep suit pictures readable | false | true, false. Only for a mod that reads suit pixels directly |
| Textures / Texture cap | Max1024 | Off, Max1024, Half, Quarter. Quarter looks noticeably worse |
| Textures / Leave vanilla textures alone | true | true, false (needs a restart; Max1024 only) |
| Loading banner / Banner at the top | true | true, false |
| Start-up / Fast type lookups | true | true, false (needs a restart) |

</details>

## Install

Unzip a [release](https://github.com/9-7-8/LC_PerformanceFixes/releases) into your profile so that
`BepInEx/plugins/PerformanceFixes/` and `BepInEx/patchers/PerformanceFixes/` both exist. It is not on Thunderstore.

## Known limits

- Turning a suit rack page shows grey suits for a second or two while their pictures load.
- At terrain detail Medium the contour lines are slightly smoother than Universal Radar's own.
- `Half` and `Quarter` shrink the game's own textures too. Fonts and most menus are not affected.
- `Leave vanilla textures alone` uses a list of the game's large textures made for v81. A later game version's new
  large textures are treated as a mod's until the list is made again.

## Testing

Measured and tested on Lethal Company v81 with a 379-mod pack, hosting alone, and in two-copy runs on one PC with a
small pack. The newest changes to suit pictures and the Max1024 cap have been built but not yet run in the game. Not
yet played with a second player on the full pack. Details are in [DEVELOPERS.md](DEVELOPERS.md).

## Licence and more

GPL-3.0, see [LICENSE](LICENSE). Made with AI assistance (Claude). Changes: [release/CHANGELOG.md](release/CHANGELOG.md).
How each fix works, the methods it patches, the measurements and the public API: [DEVELOPERS.md](DEVELOPERS.md).
