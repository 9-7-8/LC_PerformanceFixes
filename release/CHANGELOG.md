# Changelog

## 0.3.4
- Code clean-up; no change in behaviour.

## 0.3.3
- Lazy suit pictures use less memory: a loaded suit picture no longer keeps a second copy in main memory (about 5 MB per loaded suit, so roughly 65 to 110 MB with 12 to 20 suits loaded). New setting `Keep suit pictures readable` (off by default) brings the old behaviour back if another mod needs it.
- Texture cap `Max1024`: the smaller copies made for a moon or interior are now given back once that moon is unloaded and the game next cleans up, where they were kept for the whole session; and the mod no longer goes through every loaded texture every 4 seconds, only when textures were added or removed (and once a minute).
- Lazy suit pictures and fast type lookups make less work for the game while you play (no new list every quarter second per suit; a search for a mod that isn't installed is answered from memory).
- For other mods: `PerformanceFixes.Api.IsTextureCapCopy(texture)`.
- Not tested in the game yet.

## 0.3.2
- The texture cap now defaults to `Max1024` with the game's own textures left alone (it was Off). If you already have a settings file, your own value is kept; set `Texture cap` to `Off` to change no textures.

## 0.3.1
- Fixed: with the texture cap at Max1024 the mod caused two harmless "doesn't have a texture property" errors in the log each session.

## 0.3.0
- Loading banner at the top (setting `Banner at the top`, on by default): while a moon loads, the banner and the players-loaded list other mods add sit in a strip at the top, the screen is no longer darkened, and the banner hides while the Esc menu, the terminal or the Ship Arcade screen is open. You can keep using the ship while you wait.
- Texture cap level `Max1024`: only textures larger than 1024 pixels are made smaller (2048 becomes 1024); everything at 1024 or below keeps its size. Done while loading. New setting `Leave vanilla textures alone` (on by default): with Max1024 the game's own textures are never touched, only mods' textures. Measured on a 379-mod pack: 0.8 GB less in the ship with it on, 1.3 GB with it off. The Quarter level now says in its description that it looks noticeably worse and is meant for machines very short on memory.
- Fast type lookups (setting `Fast type lookups`, on by default): a start-up speed-up for a slow search inside Harmony that many mods use while they load. On a 379-mod pack the main menu came up about 25 seconds sooner (one comparison).

## 0.2.0
- Lazy suit pictures (setting `Lazy suit pictures`, on by default; needs More Suits): a suit's picture loads when the suit is on the rack page you are looking at or somebody wears it, and is let go in orbit when unused. Measured on a 379-mod pack with 136 More Suits suits: 0.7 GB less in the ship. Turning a rack page shows plain grey suits for a second or two while their pictures load.
- Every fix has its own switch (new: `Universal Radar / Enabled`), and all settings show in LethalConfig; the ones that need a restart say so.
- For other mods: `PerformanceFixes.Api.EnsureSuitLoaded(material)` and `Api.LazySuitsActive`.

## 0.1.0
- First version.
- Universal Radar terrain detail (setting `Terrain detail`, default Medium): when Universal Radar rebuilds a moon's terrain for its contour map (moons such as Vow), it now uses about 1 point in 16. Measured on a 379-mod pack: the rebuild took 1.2 s where it took 10.7 s, and added 54 MB where it added 1,511 MB that was never given back.
- Texture cap (setting `Texture cap`, default Off): Half or Quarter loads textures at a smaller size. Measured on the same pack at Half: 2.7 GB less memory in the ship.
