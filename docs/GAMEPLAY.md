# BIRD GAME — Gameplay reference (Code agent)

All numbers come from the code. If you change one, update it here too:
`src/BirdGame/Gameplay/BirdSpecies.cs`, `Abilities.cs`, `Survival.cs`, `Inventory.cs`, `NpcBirds.cs`, `Achievements.cs`, `Shop.cs`, `Ranked.cs`, `Arena.cs`.

## Scene flow

`GameApp.CreateScene(name)` / `GameApp.Go(name)`:

| name | scene |
|---|---|
| `menu` | Graphics agent's `MainMenuScene` (reflection; falls back to `LocalModeScene(asMainMenu: true)`) |
| `local` | LOCAL MODE: Continue (only if save slot 1 exists), New Game → `mapselect`, Back |
| `mapselect` | Graphics agent's `MapSelectScene("select")`: sets `GameApp.SelectedMap`, then → `select` |
| `select` | Bird selection (16 birds; locked birds show their price or "cases" and can be bought right there) → START → `game` |
| `game` | New game with `SelectedBird` on `SelectedMap` (or the multiplayer plan in `GameApp.Net`) |
| `continue` | Loads save slot 1 (the save stores the map id) |
| `servers` | Server Browser (LAN list, direct connect, create server) — see `docs/MULTIPLAYER.md` |
| `host` | Host settings (server name, max players, PvP, port) → `select` → `game` |
| `ranked` | RANKED: rank emblem, Elo, progress, W/L, the rank ladder, and the 5x5 Ranked / Duel cards (local NPC match → `mapselect` → `select` → game) |
| `shop`, `settings` | Shop, settings (full screen) |

Flows: LOCAL MODE → New Game → map select → bird select → loading → game.
MULTIPLAYER → `servers` → CREATE SERVER → `MapSelectScene("host")` → `host` → `select` → game (hosting); or JOIN → `select` → game.
`local`, `mapselect` and `servers` clear any pending multiplayer plan.

The main menu calls `GameApp.Go("local")`, `GameApp.Go("ranked")`, `GameApp.Go("shop")`, `GameApp.Go("settings")`. LOCAL MODE also has a RANKED button.

## Birds (all free)

| Bird | Walk / Sprint m/s | Cruise / Max fly m/s | Climb m/s | Glide sink m/s | Turn °/s | Stamina | Flap cost /s | Boost cost /s | HP | Hunger / Thirst per min | Cold resist |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Parrot | 2.0 / 3.8 | 13 / 20 | 5.0 | 1.6 | 115 | 100 | 7 | 14 | 100 | 3.5 / 4.2 | 0.15 |
| Hummingbird | 1.1 / 2.0 | 15 / 24 | 7.0 | 2.6 | 210 | 80 | 3.2 | 9 | 55 | 5.0 / 5.5 | 0.00 |
| Eagle | 1.8 / 3.4 | 17 / 30 | 3.6 | 0.7 | 62 | 130 | 9 | 12 | 140 | 3.0 / 3.4 | 0.45 |
| Raven | 2.3 / 4.2 | 14 / 22 | 5.0 | 1.3 | 105 | 110 | 6.5 | 13 | 110 | 3.2 / 3.6 | 0.40 |
| Ostrich | 4.5 / 12.5 | cannot fly (jump 6.5 m/s) | – | – | – | 140 | – | – | 200 | 3.8 / 4.2 | 0.25 |
| Pigeon | 2.0 / 3.6 | 14 / 21 | 5.2 | 1.5 | 100 | 120 | 5 | 11 | 95 | 2.6 / 3.0 | 0.30 |
| Falcon (0.2) | 1.9 / 3.5 | 18 / 34 | 4.6 | 1.1 | 95 | 110 | 7.5 | 12 | 100 | 3.6 / 3.8 | 0.30 |
| Snowy Owl (0.2) | 1.8 / 3.3 | 13 / 21 | 4.4 | 0.9 | 100 | 115 | 6.5 | 12 | 120 | 3.4 / 3.2 | 0.85 |
| Penguin (0.2) | 1.4 / 2.6, swims 7.5 | cannot fly (jump 2.4 m/s) | – | – | 140 | 120 | – | – | 130 | 3.6 / 2.5 | 0.90 |
| Toucan (0.2) | 2.0 / 3.7 | 12.5 / 19 | 4.8 | 1.7 | 105 | 105 | 7 | 14 | 110 | 3.6 / 4.0 | 0.05 |

Stamina regenerates at about 12/s when standing. It regenerates at 60 % of that while walking (100 % for the ostrich, Powerful Legs) and at 2.5–4/s while gliding.
Below 0 stamina the bird is **exhausted**: it cannot flap, boost or sprint until stamina is back to 25 %.

### Passives

| Bird | Passive | Effect |
|---|---|---|
| Parrot | Mimicry | NPC notice radius ×0.6 and flee chance ×0.5. Player calls (F): 45 % of nearby birds become curious and come over, 45 % answer. |
| Hummingbird | Lightweight Wings | Very cheap flapping (3.2/s). Hovers automatically when slow: it holds altitude at half the flap cost. |
| Eagle | Sharp Sight | Items glow from 45 m (others: 10 m) and are drawn from 90 m. HUD markers with distance show items up to 60 m away. |
| Raven | Cunning | 30 % chance of +1 extra item on pickup. Food and water values +25 %. |
| Ostrich | Powerful Legs | Fastest runner, 6.5 m/s jump, full stamina regen while walking, 200 HP. |
| Pigeon | Urban Habit | Lowest hunger/thirst drain. Seeds give +50 % food. |
| Falcon | Aerodynamic | Highest top speed (34 m/s). Air attacks gain dive bonus ×1.6 (see Combat). |
| Snowy Owl | Silent Wings | NPC notice distance ×0.6. Cold resistance 0.85. Critical hits ×1.9 instead of ×1.6. |
| Penguin | Waterproof | Cannot fly; swims at 7.5 m/s (Shift faster), cold resistance 0.9, slow thirst. Uses Slide locomotion. |
| Toucan | Big Beak | Strongest peck (11.5) with 1.3 m reach. Dislikes cold (0.05). |

### Active abilities (Q)

| Ability | Bird | Cooldown | Duration | Effect | Needs |
|---|---|---|---|---|---|
| Echo Call | Parrot | 25 s | 8 s | NPCs within 45 m become Curious and fly or walk to you. Pulsing EchoWave particles. | – |
| Quick Dash | Hummingbird | 6 s | 0.35 s | +22 m/s burst in the move direction (on the ground: 13 m/s). | – |
| Sky Dive | Eagle | 12 s | ≤ 4 s | Steep dive at up to 42 m/s. Pulling up (Space, timeout, or automatically 7 m above ground) gives 3 s of 1.1× max speed. | air |
| Shadow Flight | Raven | 30 s | 8 s | NPCs notice you at 25 % of the usual distance. The bird is drawn semi-transparent (Opacity 0.4). | – |
| Power Sprint | Ostrich | 15 s | 5 s | Run speed ×1.7 (≈21 m/s), no sprint stamina cost. | ground |
| Air Brake | Pigeon | 5 s | 0.6 s hover | Keeps 10 % of air speed and turns instantly to the camera direction. | air |
| Stoop Strike | Falcon | 14 s | ≤ 3 s | Near-vertical stoop at 50 m/s. The first bird touched takes 2.5× damage and is stunned. | air |
| Silent Swoop | Snowy Owl | 22 s | 6 s | Visibility 0.15 (almost invisible to NPCs), drawn ghosted. The next attack is a guaranteed crit. | – |
| Belly Slide | Penguin | 10 s | 4 s | Slides at 11 m/s; every bird in the way is hit (every 0.3 s) and knocked over. Loop `sfx/slide_loop`. | ground |
| Beak Bash | Toucan | 9 s | 0.4 s | Heavy strike: 3× damage in a wide cone (up to 3 targets), strong knockback, 1.5 s stun. | – |

Each ability plays `sfx/ability_<id>` and a particle burst when used, and `sfx/ability_ready` when the cooldown ends. The HUD shows the ability icon (`textures/ui/abilities/<id>.png`), a cooldown overlay with seconds left, and a duration bar.

## Combat (0.2)

Code: `Gameplay/Combat.cs` (pure logic, unit-tested), `Scenes/GameScene.Combat.cs` (input, feedback, HUD).

| Input | Action |
|---|---|
| LMB tap (< 0.25 s) | Attack. Ground: peck combo — hit 1 ×1.0, hit 2 ×1.15, hit 3 = finisher ×1.6 (knockback ×1.8, 0.6 s stun). The combo resets after 0.9 s. Air: Talon Strike, or Dive Strike when diving. |
| LMB hold | Charged attack (full after 0.9 s): damage ×(1 + 1.5·charge), stun 0.4 + 0.9·charge s, up to 3 targets. Shown as a charge meter. |
| RMB | Dodge: ground hop / air barrel roll, 9 m/s push, 0.4 s of i-frames, cooldown 1.2 s (hummingbird 0.7 s). |

* Damage = base × multipliers × (crit ? 1.6 : 1) × (1 − defense), at least 1. Crit chance is per bird.
* Air strikes: dive multiplier 1..2.5 from current speed vs. dive speed, scaled by the bird's DiveBonus (eagle 1.3, falcon 1.6).
* Getting hit: 0.25 s i-frames, knockback, optional stun (no input). Spawn/respawn: 3 s i-frames.
* Feedback: HitSpark particles (warm for crits), FeatherBurst, StunStars, ChargeGlow, DodgeTrail, KnockoutPuff; camera shake (Settings › Interface › Camera shake), floating damage numbers (Interface › Damage numbers), NPC health bars, red hurt vignette, combo counter, `audio.DuckMusic()` on heavy/crit hits and knock-outs, combat music for 7 s after the last fight action.
* No gore: a knocked-out NPC lies down for 5 s, gets up with 60 % HP and flees; the player "faints" and respawns at the nest (death cause `death.attack_by`).
* Animations use the Model agent's combat layer (`BirdAnimParams.Action`): Peck / TalonStrike, ChargeWindup, DodgeHop / BarrelRoll, Flinch, Stunned, KnockedOut, BellySlide + Slide.

| Bird | Damage | Reach m | Cooldown s | Crit | Knockback | Defense |
|---|---|---|---|---|---|---|
| Parrot | 8 | 1.0 | 0.45 | 10 % | 4 | 0.05 |
| Hummingbird | 4 | 0.7 | 0.25 | 25 % | 2 | 0 |
| Eagle | 13 | 1.3 | 0.6 | 12 % | 6 | 0.15 |
| Raven | 9 | 1.1 | 0.45 | 15 % | 4.5 | 0.10 |
| Ostrich | 14 | 1.4 | 0.7 | 8 % | 8 | 0.25 |
| Pigeon | 7 | 1.0 | 0.42 | 8 % | 3.5 | 0.08 |
| Falcon | 10 | 1.1 | 0.4 | 15 % | 5 | 0.08 |
| Snowy Owl | 11 | 1.2 | 0.5 | 18 % (×1.9) | 5 | 0.12 |
| Penguin | 9 | 1.0 | 0.5 | 8 % | 5 | 0.25 |
| Toucan | 11.5 | 1.3 | 0.5 | 12 % | 5.5 | 0.10 |

### NPC aggression

| Species | HP | Behaviour |
|---|---|---|
| Hawk (5) | 65 | **Hostile**: hunts players within 28 m, 9 dmg every 2.2 s, aerial dogfight passes, screeches. |
| Crow (15, groups of 5) | 30 | **Group-hostile**: attacks when 3+ of its group are within 20 m of the player, or when one of them is hit; 4.5 dmg. |
| Wild Goose (12, groups of 4) | 50 | **Territorial**: attacks players within 9 m of the group, 6 dmg. |
| Magpie, Owl | 35 / 45 | **Defensive**: fight back when attacked (6 / 7 dmg). |
| Others (blue jay, woodpecker, robin, snow bunting) | 15–25 | Passive: flee when hit. |

NPC density is ×1.45 of 0.1 (about 90–160 birds per map, × effects quality). The detail level of each bird is chosen by `Rendering/BirdLod.cs` (see `docs/BIRD_PERF.md`).
Which species live on a map, and how many, is set in `Gameplay/MapRules.cs`.

### Maps and regions (0.5)

`Gameplay/MapRules.cs` is the only place for the gameplay side of maps:

* `MapRules.Get(mapId)`: birds of the map with their number (this list, not `MapInfo.NpcSpecies`, decides what spawns), time of day of a new game, music tracks. A map without an entry gets every species that fits its regions.
* `RegionRules.Get(region)`: warmth by day / at night, thirst factor, shelter, ambience loops, wind, footsteps, minimap colour, typical items. Every `Region` value needs an entry (unit test).
* `NpcSpeciesDef.Shore` = share of a species that spawns within 20 m of open water (puffin, cormorant, swan, heron, kingfisher, mallard, goose).

| Region | Warmth day / night | Thirst |
|---|---|---|
| Canyon | +12 / −22 | ×1.4 |
| Coast | −8 / −12 | ×1 |
| Volcanic | +16 / +16 | ×1.35 |
| Lavender | +4 / +2 | ×1 |
| Tropics | +12 / +8 (sheltered) | ×1.15 |
| Autumn | −6 / −10 (sheltered) | ×1 |
| Savanna | +10 / −6 | ×1.3 |

### Lava (Ashen Peak)

`GameWorld.GetHazard(x, z, out y)` is true on lava (crater lake and flows).

* A bird that touches it burns: 25 HP/s while in contact and for 0.6 s after, a small upward knock, flames, smoke, a hiss and a HUD warning. Cause of death: `DamageCause.Burn`.
* The phoenix (`BirdSpecies.FireProof`) and birds with spawn protection do not burn.
* In multiplayer each client calculates its own burns, like hunger and cold, and reports its HP. In matches the bots burn too (`ArenaMatch`).
* NPC birds never land, walk, forage or perch on lava, and fly above it. Match bots walk around it and jump off when they touch it. Items, nests, spawns and arenas are never placed on it (unit tests).

### Salt water

The sea of Gull Coast and Coral Crown (`GameWorld.IsSaltWater`) can be swum in, but not drunk: the prompt sends the player to a lake or stream.

### Spawn protection and climbing

* 3 s of protection after spawning, shown as a shield timer above the status bars. The bird itself is drawn normally.
* Walking up slopes steeper than about 31° costs speed (the speed counts along the slope). There is no hard limit, so birds that cannot fly are never trapped.

### Match arena (0.5)

`ArenaRules` (Gameplay/Arena.cs): 5x5 radius 80 m, ceiling 40 m; Duel 58 m, 30 m. Teams start 19 m / 13 m from the centre. `ArenaSite.Find` picks a dry, flat, open place on any map.
Bots fly long distances, approach from the side and use the height. Measured over 8 bot matches per mode: 5x5 rounds 56 s, Duel rounds 24 s on average, first hit after 3 s / 6 s, no round reached the 150 s limit.

### Region temperatures

`Survival.RegionOffset` is added to the ambient warmth target (78 − 70·snow − 18·night − altitude…): SnowyForest +14 (snowy, so still cold, but trees block the wind), SnowyPlains +4 (open snowfield: coldest), DeepForest −3 (shady). Being on the ground in a forest region (`IsSheltered`) adds +6.

## Survival

Hunger and Thirst run from 100 (full) to 0. Warmth runs from 0 to 100: below 25 is **cold**, below 10 is **freezing**.

* Drain per second = rate/60 × activity, where activity = 1 + 0.5 (flying) + 0.5 (flapping, boosting or sprinting). Hunger drains ×1.3 more while cold.
* HP loss: starving 0.8/s, dehydrated 1.0/s, freezing 0.7/s × (1 − coldResist/2). HP regenerates at 0.5/s when hunger > 50, thirst > 50 and warmth > 40.
* Ambient warmth target = 78 − 70×snow − 18×night − 0.22×(altitude − 50 m) + 6 in forest shelter − 15 in water.
  Warmth falls toward the target at 1.6/s × (1 − 0.75×coldResist) and rises at 2.5/s. Eating gives 20 s of 2.5× faster warming.
* Cold slows stamina regeneration: ×0.6 when cold, ×0.35 when freezing.
* Death shows "YOUR BIRD HAS FALLEN" and the cause. Respawning at the nest restores 60 % HP, 60 hunger and 60 thirst, and loses half of every item stack except feathers.
* There is no sleeping system.

Day/night: `WorldClock`, 20 minutes per day. Night lasts from 0.78 to 0.22 (time of day). Surviving from nightfall to sunrise counts as "survived a night".

## Items

Items spawn at `ForestValley.ResourceSpawns` and come back after a respawn time. Press E to pick one up; Tab opens the inventory (12 slots); click an item to use it.

| Item | Food | Water | Warmth | Stack | Respawn |
|---|---|---|---|---|---|
| Berries | +16 | +6 | +2 | 10 | 90 s |
| Water (puddle, carried) | – | +30 | – | 5 | 60 s |
| Seeds | +12 (pigeon +18) | – | +2 | 15 | 70 s |
| Acorns | +26 | −2 | +6 | 10 | 120 s |
| Ice crystals (melted) | – | +18 | −5 | 10 | 100 s |
| Feathers | collectible (achievements) | | | 99 | 240 s |
| Lake sip (E at a lake or shore) | – | +25 | – | – | 0.9 s between sips |
| Frozen lake (E on the ice) | – | +15 | −3 | – | 0.9 s between sips |

Raven Cunning multiplies food and positive water values by 1.25.

## NPC birds

There are about 52 birds at Medium effects (×0.75 at Low, ×1.25 at High). States: Perched, Flying, Foraging, Resting, NestVisit, Alert, Flee, Curious.

| Species | Count | Regions | Notes |
|---|---|---|---|
| Blue Jay | 10 | Forest | Loud. When it flees it plays an alarm call: birds within 20 m become alert, and 40 % of them flee. |
| Woodpecker | 6 | Forest | Prefers high perches and drums (`birds/woodpecker_drum`) every 4–10 s. |
| Owl | 4 | Forest, Winter | Nocturnal: rests on high perches by day and is active at night. |
| Robin | 12 | Forest, Plains | Spends 70 % of its time foraging and pecking on the ground. Skittish. |
| Wild Goose | 12 (groups of 4) | Plains, lake shores | Walks in groups and honks. The whole group flees together. |
| Magpie | 8 | all | Curious (60 %): approaches slow, quiet players. |

How NPCs notice the player:
notice radius = species radius (12–22 m) × visibility (Shadow Flight 0.25) × (Mimicry 0.6) × (1 + speed/20).
Inside that radius a bird becomes alert. It flees if the player is fast (> 7 m/s) or within 45 % of the radius, rolling against its skittishness; curious species may approach instead.

Reactions to sound:
* **F call**, within 32 m: 40 % answer, 25 % become alert, curious species may come over.
* **Microphone** (hold V, Settings › Audio › Microphone on): a level ≥ 0.55 reaches birds within 40 m (35 % flee, 35 % alert, 30 % answer). A level ≥ 0.2 reaches birds within 22 m (50 % alert, 30 % answer). Audio is never recorded or sent anywhere.

Performance: birds farther than 110 m update every 0.25 s. NPCs are drawn only within min(140 m, 0.4 × view distance), capped at the nearest 12/20/32 for effects Low/Medium/High.

## Achievements (diamonds — shown only in the Shop)

| Id | Goal | Reward |
|---|---|---|
| first_flight | Take off once | 5 |
| feathers_10 | Collect 10 feathers | 15 |
| explorer | Visit Forest, Winter and Plains | 15 |
| survive_night | Survive a night | 20 |
| ability_10 | Use your ability 10 times | 10 |
| frozen_lake_drink | Drink from the frozen lake | 10 |
| forager | Eat 25 food items | 10 |
| long_flight | Fly 2000 m in total | 15 |
| bird_friend | 5 NPC answers to your calls or voice | 10 |
| high_flyer | Fly 150 m above the ground | 10 |
| first_knockout | Knock out a bird | 10 |
| knockouts_25 | Knock out 25 birds | 25 |
| hawk_hunter | Defeat 3 hawks | 25 |
| critical_10 | 10 critical hits | 10 |
| combo_master | 10 combo finishers | 10 |
| dive_bomber | 5 dive hits | 15 |
| dodge_master | Dodge 25 times | 10 |
| pvp_first | Knock out a player (multiplayer, PvP on) | 15 |
| ranked_first_win | Win a 5x5 Ranked or Duel match | 20 |
| ranked_wins_10 | Win 10 ranked matches | 50 |
| duel_first_win | Win a Duel | 15 |
| rank_gold | Reach Gold (800 Elo) | 40 |

The in-game toast reads: "Achievement unlocked: X / +N (reward added to your Shop balance)". The balance is never shown during gameplay. The starting balance is 150.

Shop catalog: 8 feather colors (30–60) and 8 accessories (20–90). Only one color can be equipped per bird; accessories stack. Everything is cosmetic.

## 0.3: new birds, the bird economy and cases

Code: `Gameplay/Cases.cs` (BirdEconomy, CaseCatalog, CaseService), `Gameplay/VampireDrain.cs`, `Scenes/CasesScene.cs`
(scene name `cases`, reached from the Shop: CASES & BIRDS), `Scenes/GameScene.Drain.cs`.

**New birds:** Crow and Flamingo (free), Bullfinch, Woodpecker, Kiwi (cannot fly), Phoenix (cases only, the strongest bird:
150 HP, fast, Fire Nova = ring of fire hitting every enemy within 4.5 m, passive Born of Fire = immune to cold, heals 1.5 HP/s).

**Hummingbird buff:** its hitbox is 0.55× its size (harder to hit, also in multiplayer). Second ability on **E**,
Vampire Drain: next to an enemy (≤ 3.2 m) it latches on and drains about 15 HP/s for 5 s (75 HP), healing itself by
the same amount; cooldown 18 s. Without an enemy nearby, E keeps its normal job (pick up, drink). NPC hummingbirds in
5x5/Duel use it too.

**Getting birds** (owned birds are `bird_<id>` entries in `profile.json` → `OwnedItems`):

| How | Birds |
|---|---|
| Free | Crow, Flamingo |
| Shop (diamonds) | Parrot 150, Raven 180, Bullfinch 200, Ostrich 250, Kiwi 260, Woodpecker 280, Falcon 300, Snowy Owl 300 |
| Cases only | Eagle, Pigeon, Penguin, Toucan, Hummingbird (rare), Phoenix (very rare) |

Profiles from 0.2 keep the bird they played last. A won 5x5 Ranked or Duel match gives **5–50 diamonds**.

**Cases** (prices in diamonds; a drop the player already owns is paid back: bird = half its price, Hummingbird 400,
Phoenix 1500, skin 40, colour/accessory 20). "Random skin" = a feather colour or accessory not owned yet;
"random bird" = any bird except free and rare ones. The Common and Uncommon tables as given add up to 101 % and
110 %, so their chances are normalised (shown on the case screen):

| Case | Price | Drops |
|---|---|---|
| Common | 100 | random skin 72 %, Eagle 4 %, Pigeon 23 %, skin "Galaxy Night" (Hummingbird) 1 %, 240 diamonds 0.7 %, Hummingbird 0.3 % |
| Uncommon | 200 | random skin 43 %, skin "Acid" (Eagle) 34 %, Penguin 32.5 %, Hummingbird 0.5 % |
| Epic | 400 | Penguin 50 %, Eagle 45 %, skin "Robot" (Woodpecker) 4 %, Hummingbird 0.945 %, Phoenix 0.055 % |
| Mythic | 800 | random bird 85 %, skin "Who Respects Bees..." (Hummingbird) 10 %, Hummingbird 4.7 %, Phoenix 0.3 % |
| Legendary | 1500 | random bird 75 %, Hummingbird 10 %, Hummingbird + skin "Rainbow Hummingbird" 5 %, 1000 diamonds 9 %, Phoenix 1 % |
| New Year (25 Nov 2026 – 14 Jan 2027) | 500 | skin "Happy New Year 2027!" (Eagle or Penguin) 70 %, skin "Father Frost" (Hummingbird) 20 %, Hummingbird 8.5 %, Phoenix 1.5 % |
| Halloween (24 Oct – 5 Nov 2027) | 500 | skin "Ghost Pigeon" 45 %, Hummingbird 20 %, Phoenix 5 %, skin "Zombie Crow" 27.5 %, skin "Pumpkin Eagle" 2.5 % |

Skins are equipped on the SKINS tab (one per bird). Automation: `--scene cases --set tab=birds|skins --set case=ID --set open=T --set date=YYYY-MM-DD`.

## 5x5 Ranked and Duel

Code: `Gameplay/Ranked.cs` (ranks, Elo, the round flow), `Gameplay/Arena.cs` (the local arena and its NPC fighters),
`Scenes/GameScene.Match.cs` (arena, HUD, result screen), `Net/GameServer.Match.cs` (the multiplayer side).

**Rules (both modes).** Two teams: blue and red. Each round, every fighter respawns with full HP (2× the species HP,
so rounds last long enough to be fun). A round ends when one team is fully knocked out. The first team to win
**3 rounds** wins the match. Each round has a 4 s countdown (nobody can move or attack), then up to 150 s of fighting.
At the time limit, the team with more HP in % wins the round; an exact tie replays the round and nobody scores. Between
rounds the result shows for 4 s. A knocked-out player watches a living teammate until the next round. The fight
takes place in a round arena (radius 80 m, ceiling 40 m; Duel: 58 m and 30 m) on a flat, dry spot near the map spawn.
Leaving the arena pushes you back. There is no friendly fire. Survival stats (hunger, thirst, cold), items,
the inventory and saving are off in a match.

| Mode | Local Mode | Multiplayer |
|---|---|---|
| **5x5 Ranked** | You + 4 NPC allies vs 5 NPC enemies. Species are random for every NPC; teams are drawn fresh each match | Up to 10 players. Teams are balanced on join (5 vs 5 max); the host starts the match (Enter), or a full lobby starts by itself after 6 s |
| **Duel** | You vs 1 NPC that adapts to your Elo (see below), and inside the match: +0.07 skill each time you win a round, −0.05 each time you lose one | 2 players, 1 vs 1 |

**NPC skill** (0.12 … 1.0) is set by the player's Elo: `0.12 + 0.68 × Elo/3000` up to 3000 Elo, then it climbs to 1.0 at
10000 Elo. In 5x5 every NPC gets a random ±0.06 on top. Skill controls reaction time (0.65 → 0.08 s), aim error,
strafing, air chases, charged attacks, dodging, and the damage multiplier (0.7 + 0.45 × skill).
NPC fighters that can fly also make **attack runs**: every 5–15 s (more often for better bots) they take off, climb
6–11 m above their target while circling, then dive onto it (dive strikes hit harder) and land to keep fighting.
They use their **species ability** when it helps: Quick Dash / Power Sprint to close in, Sky Dive / Stoop Strike
from above, Air Brake next to the target, Belly Slide and Beak Bash at close range, Shadow Flight / Silent Swoop
(next hit critical) and Echo Call when engaging. NPC abilities deal the same damage as the player's.

**Elo.** It starts at 0 and never goes below 0. The amount is random in each range:

| Result | 5x5 Ranked (local and MP), Duel (MP) | Duel vs NPC (×0.75) |
|---|---|---|
| Win | +30 … +80 | +23 … +60 |
| Loss | −10 … −86 | −8 … −65 |

Leaving a running match counts as a loss. Elo is stored in `profile.json` (`Elo`, `BestElo`, `RankedWins`,
`RankedLosses`, `DuelWins`, `DuelLosses`, `LastEloChange`). In multiplayer, each player's own game updates that
player's Elo when the server reports the end of the match.

**Ranks**

| Elo | Rank (ru) |
|---|---|
| 0–100 | Novice (Новичок) |
| 100–200 | Novice II |
| 200–300 | Novice III |
| 300–500 | Silver (Сильвер) |
| 500–700 | Silver II |
| 700–800 | Silver III |
| 800–1000 | Gold (Золото) |
| 1000–1300 | Gold II |
| 1300–1600 | Gold III |
| 1600–2000 | Pro League (Профессиональная Лига) |
| 2000–2500 | Pro League II |
| 2500–3000 | Pro League III |
| 3000–5000 | Grandmaster (Грандмастер) |
| 5000–7000 | Grandmaster II |
| 7000–10000 | Grandmaster III |
| 10000+ | Elite League (Элитная Лига) |

The lower bound belongs to the rank (100 Elo = Novice II). The emblems are `assets/textures/ui/ranks/<id>.png`
(Texture agent). The result screen counts the Elo change up, shows the new rank, and shows RANK UP / rank lost.

## Saves

Saves are local JSON in `GamePaths.SaveSlotFile(1)`. A save holds:
* bird, position, yaw, flying state
* HP, hunger, thirst, stamina, warmth
* inventory slots
* time of day and day number
* discovered regions
* per-save stats and depleted item respawn timers

The game autosaves every 2 minutes, on "Save and quit to menu", and when the scene exits (including closing the window). The game does not save while the bird is dead.

## Controls

WASD move. Mouse orbits the camera and steers in flight. Wheel zooms.

| Key | Action |
|---|---|
| Space | Take off, flap or climb (ostrich: jump) |
| Ctrl | Descend |
| Shift | Sprint on the ground, boost in the air |
| LMB (tap / hold) | Attack / charged attack |
| RMB | Dodge |
| Q | Ability |
| E | Pick up, drink, peck ice |
| F | Bird call |
| Tab | Inventory |
| T | Chat (Enter sends, Esc closes; sent to the server in multiplayer) |
| M | Big map (corner minimap per Settings › Interface) |
| P (hold) | Player list (multiplayer) |
| V | Push-to-talk microphone (local loudness only) |
| Esc | Pause |
| F1 | Hide HUD |
| F3 | FPS / debug |

All keys except F1/F3 can be rebound in Settings › Controls.

## Interface (0.5)

* Look: `BirdEngine/UI/Theme.cs` holds every colour, the type scale and the surface / card helpers. Dark glass, hairlines, one accent colour (main action, selection, focus). `ButtonStyle.Green` / `Gold` = the main action, at most one per screen.
* Layout: authored for 1280x720 and scaled by height; margins 40; BACK bottom left (`UiKit.Back`), main action bottom right, title top left, diamonds top right (`UiKit.Title`). Labels that are too long for a button or tab shrink; use `UiKit.Clamped` elsewhere.
* Pictures: `MenuStage` (turning bird on a plinth), `CaseStage` and `IconRenderer` render the real models in a studio, independent of the graphics preset. Call `IconRenderer.Shared.Pump()` once per frame before `UI.Begin`.
* Keyboard: arrows / Enter / Esc on main menu, map select, bird select and cases; Space or Enter skips a case opening.

## Automation flags (`--set key=value`, for screenshots and tests)

| key | meaning |
|---|---|
| `spawn=x,z` or `spawn=x,y,z` | Start position (y defaults to the ground) |
| `yaw=deg` | Bird and camera heading |
| `camyaw=deg` | Camera yaw relative to the bird (180 = look at its face) |
| `campitch=deg` | Camera pitch |
| `camdist=m` | Camera distance |
| `time=0..1` | Time of day |
| `timescale=N` | Clock speed multiplier |
| `fly=1` / `fly=H` | Start airborne (20 m or H m above the ground) |
| `hud=0` | Hide the HUD |
| `f3=1` | Show the debug overlay |
| `inventory=1` | Open the inventory |
| `give=berries:3,seeds:2` | Add items (ids: berries, water, seeds, acorns, ice_crystals, feathers) |
| `chat=1` | Open the chat with a demo message (`chatmsg=` text, `chattext=` typed text) |
| `pause=1` | Open the pause menu |
| `settings=1` | Open the in-game settings |
| `dead=1` | Kill the bird (death screen) |
| `hp=` `hunger=` `thirst=` `warmth=` `stamina=` | Set survival stats |
| `hold=W,Space,ShiftLeft` | Hold keys from `holdat` seconds (default 0.2); `release=T` releases them at T |
| `ability=T` | Press Q at T seconds |
| `call=T` | Press F at T seconds |
| `interact=T` | Press E at T seconds |
| `npcdemo=1` | Put one bird of each NPC species around the player |
| `npcdemo=flock` | 40 NPCs of all species 4–34 m in front of the player (performance view) |
| `matchrim=T` | Local match: put the player next to the arena boundary at T s |
| `skip=T`, `drop=N` | Cases with `open=T`: skip to the reward, force the N-th drop (nothing is saved) |
| `matchseed=N` | Repeatable birds and AI in a local match |
| `perf=1` | Log one `PERF game` line and quit; `perfat=SECONDS` (default 1), `perfframes=N` (default 12). See `docs/BIRD_PERF.md` |
| `mic=0.8` | Simulated microphone level (test only; marks the voice as active) |
| `continue=1` | With `--scene game`: load save slot 1 |
| `tab=audio\|controls\|language` | Settings scene tab |
| `tab=accessories\|challenges` | Shop scene tab |
| `item=ID` | Shop: preselect an item |
| `confirm=1` | Shop: open the purchase dialog |
| `map=ID` | Map for a new game: `forest_valley`, `snowy_fall`, `endless_forest`, `amber_canyon`, `gull_coast`, `ashen_peak`, `lavender_hills`, `coral_crown`, `ruby_autumn`, `sunfire_savanna` |
| `attack=T` / `attackcharge=T` / `dodge=T` | Tap attack / charged attack / dodge at T seconds |
| `attackrepeat=N` | Attack every N seconds (combat screenshots) |
| `hostile=1` | Make nearby NPCs attack the player |
| `bigmap=1` | Open the big map |
| `playerlist=1` | Show the player list |
| `sendchat=text` / `sendchatat=T` | Send a chat message (through the server in multiplayer) |
| `mode=ranked5v5\|duel` | With `--scene game` (no `mp=`): start a local NPC match. With `mp=host`: host a 5x5 / Duel server |
| `matchstart=T` | Host of a match server: start the match at T seconds |
| `ranked_play=ranked5v5\|duel` | `--scene ranked`: press PLAY on that card at once |
| `mp=…`, `mpname=…` etc. | Multiplayer flags, see `docs/MULTIPLAYER.md` |
