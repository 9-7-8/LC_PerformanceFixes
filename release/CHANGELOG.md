# Changelog

## 0.1.0
- First version.
- Universal Radar terrain detail (setting `Terrain detail`, default Medium): when Universal Radar rebuilds a moon's terrain for its contour map (moons such as Vow), it now uses about 1 point in 16. Measured on a 379-mod pack: the rebuild took 1.2 s where it took 10.7 s, and added 54 MB where it added 1,511 MB that was never given back.
- Texture cap (setting `Texture cap`, default Off): Half or Quarter loads textures at a smaller size. Measured on the same pack at Half: 2.7 GB less memory in the ship.
