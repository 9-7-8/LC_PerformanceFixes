# 978's Performance Fixes

A Lethal Company (v81, BepInEx 5) mod with memory and freeze fixes that other performance mods don't cover. It was written
after measuring a 379-mod pack with a probe plugin (commit by stage, Unity's own counters, and the log line at each jump).
It deliberately repeats nothing that LethalSponge, LethalPerformance, BaconMemory, CullFactory, Lazy Cosmetics, LazyMoons or
the Faster Load AssetBundles patcher already do.

Status: 0.1.0, GitHub pre-release. Not on Thunderstore.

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
| Textures / Texture cap | Off | Off, Half, Quarter |

LethalConfig lists both through its automatic BepInEx config support. Everything is client-side.

## Methods it patches

| Method | Patch | Why |
|---|---|---|
| `UniversalRadar.Patches.RadarContourPatches.MeshifyTerrains` (Universal Radar) | prefix + finalizer | marks that Universal Radar is the caller |
| `TerraMesh.TerraMeshExtensions.Meshify(Terrain, TerraMeshConfig)` (TerraMesh) | prefix + postfix | sets `targetVertexCount` for that call; logs time and point count |

No game method is patched. Both patches are applied only when both mods are installed; if either method is not found the mod
logs a warning and leaves them alone.

## Source files

- `src/PerformanceFixes/Plugin.cs`: settings and start-up.
- `src/PerformanceFixes/RadarTerrain.cs`: the Universal Radar terrain detail fix.
- `src/PerformanceFixes/TextureCap.cs`: the texture cap.
- `tools/package_release.py`: builds the release zip and refuses test code or private names; `tools/check_private.py`; `tools/make_icon.py`.

## How it was tested

Lethal Company v81, a 379-mod pack on a test profile, host alone, a scripted run to the main menu, into a new save, one
landing on Vow and back to orbit, with Blame Finder and a local probe plugin recording commit (private bytes from Windows)
at each stage. One launch each: without the mod, with terrain detail Medium, with Universal Radar's conversion off, with the
texture cap Off and with it at Half. No exceptions from this mod, Universal Radar or TerraMesh in any of them.

Not tested: a second player; High and Low terrain detail; Quarter texture cap; terrain moons other than Vow.

## Build

`dotnet build -c Release src/PerformanceFixes` (the project file points at a local game install and a mod profile for its
references). `python -I tools/package_release.py` makes `release/978s_Performance_Fixes-<version>.zip`.

## Licence

GPL-3.0. Made with AI assistance (Claude).
