# Asset credits — BIRD GAME BETA FULL (0.2)

All game content is original work produced for this project, or third-party material whose license is listed here.
No real-money or copyrighted third-party game assets are used.

## Textures and icons
All textures in `assets/textures/` and icons in `assets/icons/` are **100 % original procedural output** of the
project's own generator `tools/textures/generate_textures.py` (numpy + Pillow, fixed seeds, reproducible byte-for-byte).
No photographs or external texture libraries were used. This includes the 0.2 additions (snow, moss, leaf litter, frost bark,
hi-res feathers, combat/minimap/shop/network icons). The map preview pictures in `assets/textures/ui/maps/` are screenshots of the
game's own maps. `assets/models/textures/frost_grass_albedo.png` is derived from the project's own grass texture by
`tools/models/gen_frost_grass.py`. Lettering on the launcher banner and icon uses the DejaVu Sans Bold font (below).

## 3D models
All bird and environment models (19 bird species incl. the 0.2 falcon, snowy owl, penguin, toucan, hawk, crow and snow bunting, trees, grass, rocks, nests, items, terrain) are **generated in code** by the
project's own modelling code in `src/BirdGame/Content/` (fixed seeds, deterministic). No external model files are used.

## Music, sound effects and ambience
All files in `assets/audio/` are **100 % original procedural audio** synthesised by the project's own Python tools in
`tools/audio/` (fixed seeds, reproducible). The music tracks (0.1 set plus the 0.2 Snowy Fall, Endless Forest, combat and multiplayer tracks) are original compositions written for this project
(track sheets in `docs/MUSIC.md`). No samples, sound libraries or third-party recordings were used.
Quality note: the music is programmatic synthesis and should be considered demo quality (see `docs/MUSIC.md`).

## Fonts
| File | Author | License |
|---|---|---|
| `assets/fonts/DejaVuSans.ttf`, `DejaVuSans-Bold.ttf` | DejaVu fonts team (based on Bitstream Vera) | Bitstream Vera license + public-domain DejaVu changes — free to use, embed and redistribute. Full text: `assets/fonts/DEJAVU_LICENSE.txt` |

## Third-party libraries (redistributed in the package)
| Library | License |
|---|---|
| Silk.NET 2.22 (Windowing, Input, OpenGL, GLFW bindings) | MIT |
| GLFW 3.4 (`glfw3.dll`, via Ultz.Native.GLFW) | zlib/libpng |
| StbImageSharp, StbImageWriteSharp, StbTrueTypeSharp | Public domain / MIT |
| NAudio.Core, NAudio.WinMM 2.2.1 | MIT |
| NVorbis 0.10.5 | MIT |
| System.Text.Json, System.Memory and other Microsoft BCL packages | MIT |
