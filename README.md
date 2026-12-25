# 978's Performance Fixes

A Lethal Company (v81, BepInEx 5) mod with memory and freeze fixes that other performance mods don't cover. It was written
after measuring a 379-mod pack with a probe plugin (commit by stage, Unity's own counters, and the log line at each jump).
It deliberately repeats nothing that LethalSponge, LethalPerformance, BaconMemory, CullFactory, Lazy Cosmetics, LazyMoons or
the Faster Load AssetBundles patcher already do.

Status: 0.3.4, GitHub pre-releases. Not on Thunderstore.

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
`Texture2D.Apply(bool, bool)` keeps the placeholders readable so the first picture can be decoded into them. Afterwards every PNG under a
`moresuits` folder is matched to its texture by size and hash, so nothing depends on More Suits' internals or on suit names.

A coroutine (four times a second, every frame while it has work) marks as needed the textures on the materials of every
`UnlockableSuit` whose renderer is enabled (the visible rack page) and of every player's current suit, and decodes one needed
picture per frame into the same `Texture2D` object, so every material holding it shows it. In orbit, a picture not needed for
45 s is put back to the placeholder; on a moon nothing is let go (bodies and mimics may still show a suit nobody wears).

Measured (same pack, one run each): in the ship 10,892 to 10,178 MB; landed on Vow 10,916 to 10,451 MB; 142 pictures held
back. On a copy of a real save: rack pages 2 to 4 showed full pictures within 3 s of turning the page (85 to 101 ms a
picture; longest frame 137, 708 and 156 ms), a suit put on had its picture, and with four pages seen commit went from 11,159
back to 10,419 MB 50 s later (36 pictures in memory down to 15).

Since 0.3.3 a decoded picture is made non-readable (`LoadImage`, then `Apply(true, true)`: More Suits' own two calls), so
it has no second copy in main memory: about 5.4 MB per loaded suit (computed: 740 MB over 136 suits), 65 to 110 MB with 12
to 20 loaded. Not measured yet. Nothing in More Suits or Suit Tailor reads a More Suits picture's pixels (Suit Tailor reads
the vanilla suit's material through the graphics card). Putting such a picture back to the placeholder means calling
`LoadImage` on a non-readable texture, which Unity's documentation doesn't cover, so the first time it is done the result
is checked (it returned true and the texture is 4 px wide) and logged. If it didn't work, that picture and the others
already loaded without a copy stay loaded until the lobby ends (they look right; they just aren't given back), and
pictures loaded from then on stay readable as in 0.3.2. `Keep suit pictures readable` (default false) keeps the 0.3.2
behaviour from the start, for a mod that reads suit pixels with `GetPixels`.

`PerformanceFixes.Api.EnsureSuitLoaded(Material)` decodes a held-back picture at once for mods that copy a suit texture
or draw it somewhere this mod can't see.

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
visible difference. Quarter was run once: 7,492 MB in the ship against 7,950 MB at Half, with wall textures visibly smeared
up close. It stays as an option for machines very short on memory, with that warning in its description.

**Max1024** shrinks only textures whose longer side is over 1024 px. `Texture2D.ignoreMipmapLimit` can't be used for that:
Unity refuses to toggle it on non-readable textures, which is nearly every texture from a mod's bundle. So for each such
asset texture (mipmapped, not crunch-compressed, not created at run time) the mod makes a new non-readable `Texture2D` in
the same `graphicsFormat` at the size of the first mip level that fits in 1024, copies the remaining mip levels on the
graphics card with `Graphics.CopyTexture`, and points every texture property of every `Material` and every
`TerrainLayer` that used the original at the copy. Materials with a shader under `Hidden/` (Unity's internal ones) are skipped. Then it calls
`Resources.UnloadUnusedAssets()` so the originals are released. Textures referenced
from somewhere other than a material or terrain layer (UI images, scripts holding a `Texture2D` field) keep the original;
a copy no material or terrain layer took is destroyed at once.

When it runs (0.3.3): when the plugin starts, after each scene load, and from a coroutine that every 4 s compares Unity's
own texture counter (`Texture.nonStreamingTextureCount + streamingTextureCount`) with its value at the last look; a pass
(`Resources.FindObjectsOfTypeAll<Texture2D>()`, and the materials and terrain layers once any copy exists) is made only
when the counter moved, or 60 s after the last one. Before 0.3.3 the pass ran every 4 s for the whole session.

Who owns the copies (0.3.3): the materials that use them. The mod remembers originals, copies and materials by instance id
only and the copies carry no hide flags, so a copy whose materials are gone (an unloaded moon or interior) is freed by the
next `Resources.UnloadUnusedAssets()` like any other unused asset; before, every copy was held for the whole session. At
the start of each pass, ids of textures and materials that no longer exist are dropped, so a texture that was unloaded
and comes back is looked at again; a texture that is still loaded but whose copy was freed is looked at again too.
`PerformanceFixes.Api.IsTextureCapCopy(Texture)` says whether a texture is one of these copies (a copy has its
original's name).

`Leave vanilla textures alone` (default true) skips the game's own textures. Unity can't say where a loaded texture came
from, so `VanillaTextures.cs` holds the name and size of the 156 textures over 1024 px in Lethal Company v81's data files
(generated from a scan of the files); a mod texture with the same name and size is skipped too, and a later game version's
new large textures are not in the list until it is regenerated. Half and Quarter use Unity's global limit and cannot exempt
single textures.

Measured on a copy of a real save with a fixed map seed, lazy suits on in all (commit in the ship / landed on Vow):
Off 10,276 / 10,375 MB; Max1024 with the game's textures left alone 9,447 / 9,470 MB (235 textures replaced, 192 of the
game's not touched); Max1024 on everything 8,997 / 9,030 MB (about 390 replaced); Half 7,995 / 8,035 MB; Quarter 7,546 /
7,550 MB. Passes take about 0.1 s.

### Loading banner at the top
A `MonoBehaviour` that, in `LateUpdate` and only while `HUDManager.LoadingScreen`'s `IsLoading` is set, scales the banner's
root to 0.6, moves it so its background sits just under the top edge of the canvas, disables its `DarkenScreen` graphic,
and sets a `CanvasGroup` alpha of 0 while the terminal, a special menu, the quick menu or Ship Arcade's overlay is open.
Other mods that write into `HUDManager.loadingText` (LoadingInfo's players-loaded list) move with it. Everything is put back
when loading ends or the setting is switched off. No patch.

### Fast type lookups (the patcher)
`BepInEx/patchers/PerformanceFixes/PerformanceFixes.Patcher.dll` is a preloader patcher that changes no assembly; it is
there so its Harmony prefix on `HarmonyLib.AccessTools.TypeByName(string)` is in place before the first plugin loads.
Harmony's own search calls `GetTypes()` on every loaded assembly and compares every type's `FullName`, then every `Name`,
on each call; the first time that makes the runtime load every type of every mod, and a type that isn't there costs two
full passes. Mods call it for soft dependencies while they load.

The prefix answers in the same order with less work: `Type.GetType(name)`; then `Assembly.GetType(name)` on each loaded
assembly in load order (a name-table lookup that loads no other type); and only for a name without a dot, the short-name
match Harmony falls back to, from a list of every type that is built once and extended as assemblies load. Hits are
remembered; misses are remembered until the next assembly loads (0.3.3), because the type can arrive with it. A miss returns null as Harmony does, without
Harmony's warning line. The main plugin logs the number of searches and the time they took once the ship is reached.

Measured on the 379-mod pack, one launch each, same build with the setting off and on: all plugins loaded in 79.8 s
against 56.6 s; main menu reached 114.9 s against 89.9 s after launch. With it on, 28 searches took 0.11 s in all and the
full type list was never needed. A first version that kept Harmony's full list in a dictionary saved nothing: the cost is
the first `GetTypes()` over every assembly, and it only moved from one plugin's start-up to another's.

## Settings (`BepInEx/config/nine78.performancefixes.cfg`)

| Section / key | Default | Values |
|---|---|---|
| Universal Radar / Terrain detail | Medium | Full, High, Medium, Low |
| Universal Radar / Enabled | true | true, false |
| Suits / Lazy suit pictures | true | true, false (needs a restart) |
| Suits / Keep suit pictures readable | false | true, false (counts for pictures loaded afterwards) |
| Textures / Texture cap | Max1024 | Off, Max1024, Half, Quarter |
| Textures / Leave vanilla textures alone | true | true, false (needs a restart; Max1024 only) |
| Loading banner / Banner at the top | true | true, false |
| Start-up / Fast type lookups | true | true, false (needs a restart; read by the patcher) |

All settings are registered with LethalConfig (soft dependency); the ones that need a restart are marked. Everything is client-side.

## Methods it patches

| Method | Patch | Why |
|---|---|---|
| `UniversalRadar.Patches.RadarContourPatches.MeshifyTerrains` (Universal Radar) | prefix + finalizer | marks that Universal Radar is the caller |
| `TerraMesh.TerraMeshExtensions.Meshify(Terrain, TerraMeshConfig)` (TerraMesh) | prefix + postfix | sets `targetVertexCount` for that call; logs time and point count |

| `MoreSuits.MoreSuitsMod.StartOfRoundPatch.StartPatch` (More Suits) | prefix + finalizer | marks that More Suits is loading suits |
| `UnityEngine.ImageConversion.LoadImage(Texture2D, byte[])` | prefix | inside that call only: placeholder instead of the decode |
| `UnityEngine.Texture2D.Apply(bool, bool)` | prefix | inside that call only: keeps the placeholders readable |

| `HarmonyLib.AccessTools.TypeByName(string)` (Harmony, from the patcher) | prefix | answers the search without walking every type |

No game method is patched. The radar patches are applied only when both mods are installed; if either method is not found the mod
logs a warning and leaves them alone.

## Source files

- `src/PerformanceFixes/Plugin.cs`: settings and start-up.
- `src/PerformanceFixes/RadarTerrain.cs`: the Universal Radar terrain detail fix.
- `src/PerformanceFixes/TextureCap.cs`: the texture cap. `VanillaTextures.cs`: the list of the game's own large textures.
- `src/PerformanceFixes/LazySuits.cs`: lazy suit pictures.
- `src/PerformanceFixes/LoadingBanner.cs`: the loading banner.
- `src/PerformanceFixes/LethalConfigSupport.cs`: LethalConfig registration.
- `src/PerformanceFixes.Patcher/FastTypeLookup.cs`: the preloader patcher with the fast type lookups.
- `tools/package_release.py`: builds the release zip and refuses test code or private names; `tools/check_private.py`; `tools/make_icon.py`.

## How it was tested

Lethal Company v81, a 379-mod pack on a test profile, host alone, a scripted run to the main menu, into a new save, one
landing on Vow and back to orbit, with Blame Finder and a local probe plugin recording commit (private bytes from Windows)
at each stage. One launch each: without the mod, with terrain detail Medium, with Universal Radar's conversion off, with the
texture cap Off and with it at Half. No exceptions from this mod, Universal Radar or TerraMesh in any of them.

Lazy suits: one more launch with it on, and one on a copy of a real save with a scripted rack test (pictures of four rack
pages at once and after 3 s, a suit change, and the state 50 s later).

0.3.0: the same scripted run on a copy of a real save with the texture cap at Off, Max1024, Half and Quarter, with pictures
outdoors, inside the building and of a monster; fast type lookups off against on; the Esc menu opened while the loading
banner was up (banner hidden, back after closing).

0.3.2: one run of the 379-mod pack with no settings file, so every setting at its default (cap Max1024, the game's own
textures left alone): 9,488 MB in the ship and 9,514 MB landed on Vow, 237 textures replaced, 100 left alone, no errors
from this mod.

0.3.1: three two-copy LAN runs on one PC with a small pack (core mods, More Suits, TooManySuits, Gradient Suits, Universal
Radar, TerraMesh), cap at Max1024, a landing on Vow with the host changing suits while the client joins: both sides ended
in the same state, no errors from this mod in either log on the last run. Not checked there: how the other player's suit
looks.

0.3.3 (suit pictures without a second copy, the Max1024 pass on the texture counter with copies owned by their
materials, remembered type-lookup misses): built only, nothing run in the game.

0.3.4 (code clean-up, no change in behaviour): built only, nothing run in the game.

Not tested: a real second player on the full pack; High and Low terrain detail; terrain moons other than Vow; the banner behind the terminal and Ship Arcade.

## Build

`dotnet build -c Release src/PerformanceFixes` and `dotnet build -c Release src/PerformanceFixes.Patcher` (the project files point at a local game install and a mod profile for their
references). `python -I tools/package_release.py` makes `release/978s_Performance_Fixes-<version>.zip`.

## Licence

GPL-3.0. Made with AI assistance (Claude).
