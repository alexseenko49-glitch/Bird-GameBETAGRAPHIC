# BIRD GAME — Multiplayer (0.2 Beta, Code agent)

Code: `src/BirdGame/Net/` (`Protocol.cs`, `GameServer.cs`, `GameClient.cs`, `NetLaunch.cs`),
`Scenes/ServerBrowserScene.cs`, `Scenes/HostSetupScene.cs`, `Scenes/GameScene.Net.cs`.
Tests: `tests/BirdGame.Tests/MultiplayerTests.cs` (a loopback server with two clients). The code builds and runs on both net48 and net8.0.
It uses only `System.Net.Sockets`; no extra packages.

## What it is (and what it is not)

* **Host-authoritative, peer-hosted.** "Create Server" runs the server *inside the host's game process*. The host plays as player 0.
  There is **no central server, no account and no internet lobby**. Local Mode never opens a socket.
* **LAN:** servers on the same network appear in the Server Browser automatically (UDP broadcast discovery).
* **Internet:** this works only if the host forwards **TCP 47777** (or the port they chose) on their router to their PC, and allows it in their firewall.
  Friends then use *Direct connect* with the host's public IP. We do no NAT punch-through, UPnP or relay, so many home and mobile networks (CGNAT) cannot host for internet play at all.
  The browser and host screens say this in plain words.
* **Firewall:** on Windows, the first time you host, the firewall asks whether BirdGame may accept connections. Allow "Private networks" for LAN play.
  Discovery uses UDP 47778. If it is blocked, LAN servers are not listed, but direct connect still works.
* **Server ID.** Every server gets a new random ID when it starts, for example `K7QF-M2XA`. It is 8 characters from an alphabet without
  0/O and 1/I/L, so it can be read aloud, and it is made with a cryptographic random generator. The ID is shown in the server list (gold tag
  next to the name), in the host's chat when the server starts, in the player list (P) and in the log. Typing the ID into *Direct connect*
  (any case, with or without the dash) joins that server if it is on your network. The ID does not reach servers over the internet: there is
  no central server that could look it up, so internet play still needs the host's IP.
* **Voice chat is never sent.** The microphone stays local and only scares nearby birds. Text chat is sent.
* **Multiplayer sessions are not saved.** The Local Mode save is never touched while in a multiplayer game. Diamonds and achievements still count, because they are profile-wide.

## Flow

* Main menu **MULTIPLAYER** → `GameApp.Go("servers")` → **Server Browser** (music `music/multiplayer`):
  * Your name field (saved to `Settings.Multiplayer.PlayerName`, max 16 characters).
  * LAN list: name, map, players/max, ping and a PvP tag. Incompatible versions are greyed out. The list refreshes automatically every 6 s and with REFRESH.
  * Select a server, then JOIN → bird select → game.
  * If no servers are found, the list shows "No servers found" and a **Create your own server** button.
  * **Direct connect** takes `IP`, `IP:PORT` (default port 47777) or a **server ID** (searched on the LAN for up to 3.5 s; "No server with ID … on your network" otherwise). It is saved as `LastDirectAddress`.
* **CREATE SERVER** → `MapSelectScene("host")` → **Host setup** (`"host"`):
  * map + change map
  * server name (≤ 32)
  * max players 2–16 (default 8)
  * PvP on/off
  * TCP port
  * Then CHOOSE BIRD → bird select → game. The server starts during loading. If the port is in use, the error is shown on the loading screen and Esc goes back.
* In game:
  * **P** (hold) shows the player list (name, bird, host star, your ping).
  * **T** opens chat (sent to everyone).
  * Remote players have floating name tags and appear on the minimap.
  * The HUD shows "N online".
* **Server shutdown:**
  * When the host quits (menu, window close or scene exit), the server sends `Shutdown(host_left)`, and clients see a "Disconnected — the host left" overlay with a button back to the server browser.
  * The server also stops when no players remain for 2 s (`EmptyShutdownDelay`).
* **Client disconnect:** a lost connection shows the same overlay with the reason (`net.reason.*`: version, full, protocol, host_left, empty, timeout, refused, unreachable, lost…).

## Authority — what is synced

| Thing | Who simulates | How |
|---|---|---|
| Player movement | each client (own bird) | `PlayerState` 20 Hz → server → `PlayerSnapshot` 20 Hz to the others. Remote birds are interpolated 100 ms behind. |
| NPC birds | **server only** | Host and clients spawn the same NPC list: multiplayer forces NPC density 1.0 and NPC seed = world seed + 7. The server sends `NpcSnapshot` at 10 Hz with the NPCs within 240 m of each client; clients smooth them and run no NPC AI. |
| Items | server | Pickups are `PickupRequest` → `PickupGranted` (first come first served); an item bitset (`ItemState`) every 1 s keeps everyone in sync. |
| Combat | **server** | Clients send `Attack` (kind, damage, range, position, forward). The server sanitizes it (damage ≤ 120, range ≤ 4 m, knockback ≤ 30, stun ≤ 2 s, crit ×≤ 3, position within 8 m of the last known state), resolves the hits against NPCs and players (players only with PvP on, and dodge/spawn i-frames respected), and broadcasts `Hit`. |
| Chat | server relays | ≤ 120 characters, control characters stripped, sender name set by the server. |
| Time of day | host | Sent in Welcome. |
| Survival (hunger, thirst, warmth, lava burns) | each client | Not authoritative; HP is reported in the state for name tags and the player list. |

The host's own actions go straight into the server object (no socket). Clients never run the NPC or item simulation; Esc opens the pause menu, but the world keeps running.

## 5x5 Ranked and Duel servers

CREATE SERVER has a **Mode** selector: Free roam / 5x5 Ranked / Duel. A match server forces PvP on and sets max
players to 10 (5x5) or 2 (Duel). The server list shows a mode tag on each match server.

* The host (`GameServer.Match.cs`) gives each joining player a team (whichever has fewer players) and runs the round
  flow (`MatchState`: 4 s countdown, fight up to 150 s, 4 s round result, first to 3 rounds, 12 s result screen, then
  back to the lobby). The host starts a match with **Enter** once both teams have a player; a full lobby starts by
  itself after 6 s.
* At the start of every round the server sends a roster: team, "in this round" and a spawn point per player. Each
  game revives its own bird at its spawn point. Players who join during a match wait for the next round.
* Attacks are ignored outside the fight phase, by players not in the round, against teammates, and against NPCs.
  NPC density is halved during a match.
* A round is lost when every player of a team reports HP 0 / knocked out. At the time limit, HP % decides. A team
  with no players left forfeits the match.
* Elo: each game applies its own Elo change (+30…80 / −10…86) when the match ends. Elo is shown in the player list
  (with team and rank) and sent in `Hello` so everyone sees everyone's rank.

## Same world on every PC

Host and clients generate the map from its id; only the item list is sent. So every build (.NET Framework x64 and x86, .NET 8) must generate the same world:

* The 32-bit runtime calculates with x87 precision, so the last bits of a float can differ. Scatter positions are therefore calculated in double and rounded to 1/256 m (`ProceduralWorld.Site`), and choices between equal candidates need a clear winner. Do not compare two nearly equal floats to decide where something goes, and do not cast `length / 1.6f` to an int without a small epsilon.
* Heights may differ by less than 1 mm between x86 and x64. This is harmless.
* `BirdGame.exe --world-hash FILE` writes one line of hashes per map (spawn, heights, biome, instances, colliders, perches, nests, resources) and the data as `FILE.bin`. `BirdGame.exe --world-compare A B REPORT` compares two such files: `IDENTICAL`, `COMPATIBLE` (5 cm tolerance; nests and items must all match) or `DIFFERENT` (exit code 1).
* `build/smoke_test.ps1` runs this with the packaged x64 and x86 exe; look for `WORLD DETERMINISM: PASS` or `FAIL` in `smoke_log.txt`.

## Wire protocol (version 7)

* **TCP 47777.** Each frame is an `int32` little-endian length (of type + payload), then a 1-byte `MsgType`, then the payload. Frames are at most 512 KB.
* The first client frame is `Hello`: magic `0x504D4742` ("BGMP"), protocol version, name, bird, cosmetics. The server answers in one of two ways:
  * `Welcome`: your id, server name, map id, world seed, PvP, max players, time of day, the player list, the item bits, the server ID, the match mode (0 free roam, 1 5x5 Ranked, 2 Duel) and the item list (kind, region, position), so an item index means the same thing everywhere.
  * `Reject`: one of `version`, `full` or `protocol`. Duplicate names get a "#2" suffix.
* Message types: Hello, Welcome, Reject, PlayerJoined, PlayerLeft, PlayerState, PlayerSnapshot, NpcSnapshot, Chat, Attack, Hit, PickupRequest, PickupGranted, ItemState, Shutdown, Ping/Pong (RTT shown in the player list), Goodbye, Respawn, MatchState (mode, phase, round, score, round/match winner, round serial, phase time, round-end reason, arena centre/radius/ceiling, roster). Player info carries Elo.
* **UDP 47778 discovery.** The client broadcasts `BGDISCOVER` + version to 255.255.255.255 and to loopback. Hosts answer `BGSERVER` with: name, map, players, max, PvP, version, TCP port, host name, the server ID and the match mode.
  Version 7 (item list in `Welcome`, lava; version 6 added the new maps and larger arenas) cannot talk to older versions; older servers are listed as incompatible.
* Threading: one blocking reader thread per socket. Messages queue into a `ConcurrentQueue` and are applied on the main thread in `GameServer.Tick` / `GameClient.Poll`, so the game state is never touched from another thread.

## Automation flags (`--set key=value`)

| key | meaning |
|---|---|
| `mp=host` | Start `--scene game` as a host (no UI). Optional: `servername=`, `maxplayers=`, `pvp=0`, `port=`, `map=`, `mode=ranked5v5\|duel`, `matchstart=T` (start the match at T s) |
| `mp=join:IP[:PORT]` | Start `--scene game` as a client of IP:PORT |
| `mp=join:K7QF-M2XA` | Find the server with this ID on the LAN (up to 4 s), then join it |
| `serverid=K7QF-M2XA` | Host: use this ID instead of a random one (tests) |
| `mpname=NAME` | Player name for this run (not saved) |
| `direct=IP:PORT` | Server Browser: prefill direct connect |
| `discoveryport=N` | Server Browser: use another discovery port (tests) |
| `sendchat=text`, `sendchatat=T` | Send a chat message at T seconds |
| `playerlist=1` | Show the player list |
| `netlog=1` | Every 2 s log this player's and every remote player's position, HP and on-screen state, and log received chat (used by the Lead's two-process test and the Windows CI smoke test) |
| `spawn=X,Z`, `yaw=DEG` | Start at a fixed point/heading (puts two test players next to each other for PvP) |
| `attack=T`, `attackcharge=T`, `dodge=T`, `attackrepeat=N`, `hostile=1` | Combat automation (see GAMEPLAY.md) |

Example (two processes on one machine; verified with screenshots, chat both ways, PvP hits both ways, join/leave, host shutdown and a killed host):

```
BirdGame --scene game --bird eagle  --set mp=host --set mpname=Alice --set servername=TestServer --set port=47790
BirdGame --scene game --bird toucan --set mp=join:127.0.0.1:47790 --set mpname=Bob --set sendchat=Hi --set playerlist=1
```

## Known limitations (0.2 Beta)

* There is no internet server list, NAT traversal or relay (see above), and no encryption or authentication. Play with people you trust.
* The host's machine runs the whole world. If the host lags or leaves, the session ends; there is no host migration.
* Survival stats are client-side. A modified client could cheat its own HP or hunger, but not damage dealt to others, which is sanitized on the server.
* Clients run no NPC AI. NPC calls and wing sounds are played locally from the snapshots, so distant NPC sounds can differ slightly between players.
* Clients cannot pause the world in multiplayer.
