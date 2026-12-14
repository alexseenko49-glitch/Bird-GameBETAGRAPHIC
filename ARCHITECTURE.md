# Architecture — BIRD GAME BETA FULL (0.2)

```
BIRD GAME LAUNCHER.exe  (WinForms, .NET Framework 4.8)      BirdGame.exe  (.NET Framework 4.8 / net8.0 dev)
 ├─ first-run wizard, settings, system check                 ├─ BirdGame        game logic + scenes
 ├─ verify/repair (files.manifest)                           ├─ BirdEngine      BIRD ENGINE
 └─ starts BirdGame.exe ───────────────────────────────────▶ └─ BirdGame.Common  shared with the launcher
            ▲                                                              │
            └──────────── %APPDATA%\BirdGame\settings.json ◀──────────────┘  (one settings file, both apps)
```

## Projects
| Project | Target | Purpose |
|---|---|---|
| `src/BirdGame.Common` | net48; net8.0 | Version info, `GameSettings` (graphics/audio/controls/language), `Localization` (EN/RU/UK), `PlayerProfile` (diamonds, cosmetics), `FileManifest`, `GamePaths`, `Log`, JSON with atomic writes + `.bak` fallback. No graphics dependencies so the launcher can use it. |
| `src/BirdEngine` | net48; net8.0 | **BIRD ENGINE** — see below. |
| `src/BirdGame` | net48 (WinExe); net8.0 (dev) | The game: scenes, gameplay and combat systems, procedural content, three maps, LAN multiplayer. |
| `src/BirdGame.Launcher` | net48 | `BIRD GAME LAUNCHER.exe`. |
| `tests/BirdGame.Tests` | net8.0 | xUnit tests for settings, localization, survival, inventory, shop, saves, abilities, audio mixing, combat, and multiplayer (real TCP loopback server + clients). |

## BIRD ENGINE (`src/BirdEngine`)
| Folder | Responsibility |
|---|---|
| `Core` | `Engine` (window via Silk.NET/GLFW, OpenGL 3.3 core context, frame loop, scene switching, screenshots), `Scene` base class. |
| `Graphics` | GL wrappers (`ShaderProgram`, `Texture2D`, `Mesh`, `MeshData`), `Camera` (frustum culling), `Material`, `Lighting`, `SceneRenderer` (queued draws, instancing, shadows, sky, water, post-processing), `ParticleSystem`. |
| `UI` | `UIRenderer` (batched 2D: AA rounded rects via SDF shader, gradients, textures, text), `Font` (stb_truetype atlases incl. Cyrillic), `Gui` immediate-mode widgets in the blue 2014 style. |
| `Input` | `InputManager`: keyboard/mouse, rebindable named actions, locked cursor, injected input for automation. |
| `Audio` | `AudioEngine` software mixer (buses Music/Effects/Environment/UI, 3D panning, OGG/WAV, music streaming + crossfade), NAudio WinMM output, `Microphone` loudness meter. |
| `Assets` | `AssetManager`: resolves `assets/`, caches textures/text, texture-quality downscaling, visible fallback for missing files. |
| `MathUtil` | `MathX` helpers, deterministic `Rng`, gradient `Noise` (fBm, ridged). |

Rendering frame: `Scene.Update` → `SceneRenderer.Begin` → queued `Draw/DrawInstanced` → `End()` (shadow pass → sky → opaque →
transparent/water → particles → post-processing) → UI pass (`UIRenderer`).

## Game (`src/BirdGame`)
Scene flow: Main Menu → PLAY → LOCAL MODE → New Game → Map Select → Bird Selection → gameplay. MULTIPLAYER → Server Browser
(LAN list, direct connect, create server → Host Setup → Map Select → Bird Selection → gameplay as host). SHOP and SETTINGS from the menu.
Scene routing lives in `Core/GameApp.cs` (`GameApp.Go("local" | "mapselect" | "select" | "game" | "continue" | "servers" | "host" | "shop" | "settings" | "menu")`).

| Folder | Responsibility |
|---|---|
| `Core` | `GameApp` (scene routing, profile), `GameArgs` (automation flags), `GlProbe` (`--probe-gl` used by the launcher). |
| `Scenes` | `MainMenuScene` + `MenuBackground`, `LocalModeScene`, `MapSelectScene`, `BirdSelectScene`, `GameScene` (+ `.Hud`, `.Audio`, `.Combat`, `.Minimap`, `.Net`), `ServerBrowserScene`, `HostSetupScene`, `ShopScene`, `SettingsScene`, `TestScene`. |
| `Gameplay` | `BirdSpecies`, `Abilities`, `PlayerController` (walk/fly/glide/swim physics), `Survival`, `Inventory`, `ResourceField`, `NpcBirds` (NPC AI state machine), `Shop`, `Achievements`, `SaveGame`, `WorldClock` (day/night), `ThirdPersonCamera`, `Combat` (attacks, combos, charge, dodge, damage/crit/knockback/stun math shared by Local Mode and the server). Pure C#, unit-tested. |
| `Content` | Procedural 3D content: `Models/` (19 bird species, Ultra/Super detail tier, LODs, accessories, `BirdAnimator`), `Environment/EnvironmentModels` (trees, grass, rocks, nests, items), `Geometry/MeshKit`, preview scenes (`--scene models`, `--scene valley`). |
| `World` | `GameWorld` (abstract map API) → `ProceduralWorld` (shared heightfield, lakes, streams, chunked terrain LODs, instanced scenery, perches, nests, resource spawns, collision, minimap image) → `ForestValley` (unchanged 0.1 map), `SnowyFall` (≈90 % snowy forest, 10 % snowy plains), `EndlessForest` (deep forest). `MapCatalog.Create(id, seed)` lists the maps. |
| `Rendering` | `BirdVisual`, `ItemMeshes`, `MenuStage` (backdrop for select/shop/settings). |
| `UI` | Game UI panels (settings panel with Interface tab, `Minimap` corner map + big map, `LoadingScreen`). |
| `Net` | `Protocol` (length-prefixed binary messages, protocol v2), `GameServer` (runs inside the host's game), `GameClient`, LAN discovery, `NetLaunch` (automation), `Multiplayer.cs` (chat session). |

Details: gameplay numbers in `docs/GAMEPLAY.md`, rendering in `docs/GRAPHICS.md`, music and SFX in `docs/MUSIC.md`.

## Multiplayer (0.2)
The player who creates a server runs it **inside their own game process** (`GameServer`, TCP 47777 by default; LAN discovery on
UDP 47778). The host's PC simulates everything that is shared: NPC birds, item pickups, combat hits, chat. Joining players
only send their own bird's state and inputs and draw the snapshots they receive, so a joiner's PC does no server work.
The server stops when the host leaves the game or closes it (clients are told `host_left`); if the host's PC disappears,
clients detect the lost connection. There is no central server, NAT traversal or relay: internet play needs the host to forward
TCP 47777. Voice is never transmitted. Full description: [`docs/MULTIPLAYER.md`](docs/MULTIPLAYER.md).

## Data & persistence
`%APPDATA%\BirdGame\settings.json` (shared), `profile.json` (diamonds, cosmetics, achievements), `saves\slot1.json`, `birdgame.log`.
All writes are atomic (temp file + replace, previous version kept as `.bak`).

## Team
Development was split between five specialised agents with strict file ownership (see `docs/TEAM.md`).
