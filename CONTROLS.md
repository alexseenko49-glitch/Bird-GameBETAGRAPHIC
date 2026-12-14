# Controls — BIRD GAME BETA FULL (0.2)

Third-person camera: you always see your bird from behind. All keys can be rebound in
**Settings → Controls → Key bindings** (stored in `%APPDATA%\BirdGame\settings.json`, shared with the launcher).

| Key | Action |
|---|---|
| **W A S D** | Move (on the ground: walk/run; in the air: steer and pitch) |
| **Mouse** | Rotate the camera (sensitivity and invert-Y in Settings) |
| **Mouse wheel** | Camera zoom |
| **Left mouse button** | Attack (Bird Attack System). Tap: peck combo on the ground, talon / dive strike in the air. Hold: charged attack. Works on NPC birds and, on PvP servers, on other players |
| **Right mouse button** | Dodge: hop on the ground, barrel roll in the air (short invulnerability) |
| **Space** | Flight: take off from the ground, flap to climb in the air (Ostrich: jump — the ostrich cannot fly) |
| **Ctrl** | Descend / dive |
| **Shift** | Sprint on the ground, speed boost in the air (uses stamina) |
| **Q** | Active ability of your bird (has a cooldown) |
| **E** | Interact: pick up items, eat, drink from lakes |
| **F** | Bird call (NPC birds hear it and react) |
| **Tab** | Inventory (click an item to use it) |
| **T** | Text chat (Enter sends, Esc closes). In Local Mode it stays on your PC; on a multiplayer server it goes to everyone on the server |
| **V** | Voice input (push to talk) — local microphone loudness only; NPC birds react to loud sounds. Enable the microphone in Settings first. Audio is never recorded or transmitted, also in multiplayer. |
| **M** | Big map (the minimap corner, zoom and rotation are in Settings → Interface) |
| **P** | Player list (multiplayer) |
| **Esc** | Pause menu (Resume, Settings, Save and quit to menu) |
| **F3** | Performance overlay (FPS) |

## Active abilities (Q)
| Bird | Ability | What it does |
|---|---|---|
| Parrot | Echo Call | Attracts the attention of nearby NPC birds |
| Hummingbird | Quick Dash | Rapid burst in the movement direction |
| Eagle | Sky Dive | Fast downward dive, speed is kept when pulling up |
| Raven | Shadow Flight | Temporarily much less noticeable to NPC birds |
| Ostrich | Power Sprint | Temporary large running speed boost |
| Pigeon | Air Brake | Sharp stop in flight and instant direction change |
| Falcon | Stoop Strike | Near-vertical stoop; the first bird touched takes heavy damage and is stunned |
| Snowy Owl | Silent Swoop | Almost invisible to NPCs; the next attack is a guaranteed critical hit |
| Penguin | Belly Slide | Fast slide that knocks over every bird in the way |
| Toucan | Beak Bash | Heavy wide strike with strong knockback and stun |

Exact values (cooldowns, durations, speeds) are listed in `docs/GAMEPLAY.md`.
