# 978's Performance Fixes

A Lethal Company (v81, BepInEx 5) mod with memory and freeze fixes that other performance mods don't cover. It was written
after measuring a 379-mod pack with a probe plugin (commit by stage, Unity's own counters, and the log line at each jump).
It deliberately repeats nothing that LethalSponge, LethalPerformance, BaconMemory, CullFactory, Lazy Cosmetics, LazyMoons or
the Faster Load AssetBundles patcher already do.

Status: 0.2.0, GitHub pre-release. Not on Thunderstore.

## What it does

### Universal Radar terrain detail
Universal Radar (ScienceBird) draws a contour map on the radar. On moons whose ground is a Unity terrain (Vow, for one) it asks
TerraMesh (v0xx) to turn the whole terrain into a mesh, with `minMeshStep 1` and no vertex target: every heightmap sample
becomes a point. Vow's heightmap is 1025 x 1025, so that is 1,050,625 points and 6.3 million triangle indices, triangulated on
the main thread. The work fills the managed heap, and Mono never returns heap it has grown.

This mod sets `TerraMeshConfig.targetVertexCount` while, and only while, Universal Radar's `MeshifyTerrains` is the caller:

| Terrain detail | Target points | Vow |
|---|---|---|
| Full | (unchanged) | 1,058,817 points |
| High | 262,144 | not measured |
| Medium (default) | 65,536 | 70,952 points |
| Low | 16,384 | not measured |

Measured (379-mod pack, host alone, first landing on Vow):

| | Rebuild | Freeze | Commit added by the landing | Managed heap |
|---|---|---|---|---|
| Without the mod | 10.7 s | 13.0 s | +1,511 MB, never returned | 634 to 1,946 MB |
| Medium | 1.17 s | none from it | +54 MB | 631 to 719 MB |

The contour lines stay; at Medium they are slightly smoother and one small closed loop near the edge of the test picture was
missing. Universal Radar's own `Convert Terrains To Mesh = false` also removes the cost, but it removes the contour lines too.

### Lazy suit pictures
More Suits (x753) decodes every suit PNG in its `StartOfRound.Start` patch and keeps every texture for the session. On the
test pack that is 136 textures, nearly all 2048 x 2048 DXT5 with mipmaps (LethalPerformance makes them DXT5), about 740 MB,
while TooManySuits shows 13 suits at a time.

While More Suits' `StartPatch` runs, this mod's prefix on `ImageConversion.LoadImage(Texture2D, byte[])` loads a 4 x 4 grey
placeholder instead and remembers the PNG's size and a hash of its first 8 KB and last 4 KB; a prefix on
`Texture2D.Apply(bool, bool)` keeps those textures readable so they can be filled later. Afterwards every PNG under a
`moresuits` folder is matched to its texture by size and hash, so nothing depends on More Suits' internals or on suit names.

A coroutine (four times a second, every frame while it has work) marks as needed the textures on the materials of every
`UnlockableSuit` whose renderer is enabled (the visible rack page) and of every player's current suit, and decodes one needed
picture per frame into the same `Texture2D` object, so every material holding it shows it. In orbit, a picture not needed for
45 s is put back to the placeholder; on a moon nothing is let go (bodies and mimics may still show a suit nobody wears).

Measured (same pack, one run each): in the ship 10,892 to 10,178 MB; landed on Vow 10,916 to 10,451 MB; 142 pictures held
back. On a copy of a real save: rack pages 2 to 4 showed full pictures within 3 s of turning the page (85 to 101 ms a
picture; longest frame 137, 708 and 156 ms), a suit put on had its picture, and with four pages seen commit went from 11,159
back to 10,419 MB 50 s later (36 pictures in memory down to 15).

`PerformanceFixes.Api.EnsureSuitLoaded(Material)` decodes a held-back picture at once for mods that read suit pixels.

### Texture cap
Sets Unity's `QualitySettings.globalTextureMipmapLimit` (1 for Half, 2 for Quarter) when the plugin starts, after every scene
load, and when the setting changes. Unity then uploads every mipmapped 2D texture without its largest one or two mip levels.
Textures without mipmaps (fonts, most UI) and non-readable textures created at run time are not affected by that limit.
Off never touches the value unless this mod set it earlier in the session.

Measured (same pack, one landing on Vow, terrain detail Medium in both):

| Commit | Off | Half |
|---|---|---|
| Plugins loaded | 5,590 MB | 4,595 MB |
| Main menu | 9,181 MB | 7,012 MB |
| In the ship | 10,887 MB | 8,148 MB |
| Landed on Vow | 10,957 MB | 8,195 MB |

Applying it took 0.39 s; time to the main menu was unchanged. Two views inside the ship were compared side by side with no
visible difference. Suits, monsters, outdoors and interiors have not been compared yet, and Quarter has not been run.

## Settings (`BepInEx/config/nine78.performancefixes.cfg`)

| Section / key | Default | Values |
|---|---|---|
| Universal Radar / Terrain detail | Medium | Full, High, Medium, Low |
| Universal Radar / Enabled | true | true, false |
| Suits / Lazy suit pictures | true | true, false (needs a restart) |
| Textures / Texture cap | Off | Off, Half, Quarter |

All settings are registered with LethalConfig (soft dependency); the ones that need a restart are marked. Everything is client-side.

## Methods it patches

| Method | Patch | Why |
|---|---|---|
| `UniversalRadar.Patches.RadarContourPatches.MeshifyTerrains` (Universal Radar) | prefix + finalizer | marks that Universal Radar is the caller |
| `TerraMesh.TerraMeshExtensions.Meshify(Terrain, TerraMeshConfig)` (TerraMesh) | prefix + postfix | sets `targetVertexCount` for that call; logs time and point count |

| `MoreSuits.MoreSuitsMod.StartOfRoundPatch.StartPatch` (More Suits) | prefix + finalizer | marks that More Suits is loading suits |
| `UnityEngine.ImageConversion.LoadImage(Texture2D, byte[])` | prefix | inside that call only: placeholder instead of the decode |
| `UnityEngine.Texture2D.Apply(bool, bool)` | prefix | inside that call only: keeps held-back textures readable |

No game method is patched. The radar patches are applied only when both mods are installed; if either method is not found the mod
logs a warning and leaves them alone.

## Source files

- `src/PerformanceFixes/Plugin.cs`: settings and start-up.
- `src/PerformanceFixes/RadarTerrain.cs`: the Universal Radar terrain detail fix.
- `src/PerformanceFixes/TextureCap.cs`: the texture cap.
- `src/PerformanceFixes/LazySuits.cs`: lazy suit pictures.
- `src/PerformanceFixes/LethalConfigSupport.cs`: LethalConfig registration.
- `tools/package_release.py`: builds the release zip and refuses test code or private names; `tools/check_private.py`; `tools/make_icon.py`.

## How it was tested

Lethal Company v81, a 379-mod pack on a test profile, host alone, a scripted run to the main menu, into a new save, one
landing on Vow and back to orbit, with Blame Finder and a local probe plugin recording commit (private bytes from Windows)
at each stage. One launch each: without the mod, with terrain detail Medium, with Universal Radar's conversion off, with the
texture cap Off and with it at Half. No exceptions from this mod, Universal Radar or TerraMesh in any of them.

Lazy suits: one more launch with it on, and one on a copy of a real save with a scripted rack test (pictures of four rack
pages at once and after 3 s, a suit change, and the state 50 s later).

Not tested: a second player; Suit Tailor recolours of More Suits suits; High and Low terrain detail; Quarter texture cap; terrain moons other than Vow.

## Build

`dotnet build -c Release src/PerformanceFixes` (the project file points at a local game install and a mod profile for its
references). `python -I tools/package_release.py` makes `release/978s_Performance_Fixes-<version>.zip`.

## Licence

GPL-3.0. Made with AI assistance (Claude).
