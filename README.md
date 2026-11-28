# SCPCB-D

SCP - Containment Breach v1.3.11 rebuilt in **Godot 4.7 (.NET / C#)**. The long-term goal is a
containment room and gameplay for every SCP on the wiki, designed to support multiplayer.

Licensing: the original game and its source are CC BY-SA 3.0 (Regalis11/scpcb), and so is
SCP Wiki content. This project follows the same license, and every wiki article used must
credit its authors.

## Layout

| Path | What |
|---|---|
| `game/` | Godot project (`ScpcbD.csproj`) |
| `game/src/Formats/` | Engine-independent parsers: rmesh, .b3d, .x (text/binary/MSZIP), INI, rooms.ini |
| `game/src/Sim/` | Engine-independent simulation: Blitz RNG, CreateMap, FillRoom, forest, InitNewGame/InitEvents, items |
| `game/src/World/` | Godot scenes from original assets: rooms, models (incl. skinned .b3d + animation), doors, items, waypoints, NPCs |
| `game/src/Player/` | Player (MovePlayer/MouseLook/blink port), inventory, door-button interaction |
| `game/src/Game/` | Game root, HUD, inventory/keypad screens, events, audio |
| `game/src/Core/` | Units/coordinates (Blitz LH to Godot RH, 1 Blitz unit = 2 m), data paths, messages |
| `game/src/Tools/` | Dev tools (room/model viewer) |
| `tools/RMeshCheck/` | Console checker: parses every rmesh/model, dumps maps (`--map <seed>`) and models (`--model <path>`) |
| `reference/scpcb-src/` | Upstream Blitz3D source (git-ignored; `git clone https://github.com/Regalis11/scpcb`) |
| `SCP - Containment Breach v1.3.11/` | Original install (git-ignored); assets are loaded from here at runtime |

## Running

Requires the Godot 4.7.2 .NET build and the .NET 8 SDK.

```powershell
cd game
dotnet build
Godot_v4.7.2-stable_mono_win64.exe --path . -- --seed=d9341
```

Controls (CB defaults): WASD move, Shift sprint, Ctrl crouch (toggle), Space blink (hold to keep
the eyes shut), click buttons and items, Tab inventory (drag to move or drop, double-click to
use), right-click to put the held item away, R restart the seed after death.
Debug: N noclip, F2 debug view, F3 fog.

Options after `--`: `--seed=<text>` (random if omitted), `--spawn=<room>` (default: CB's start
spot), `--topdown`, `--items`, `--give=key3,nav:S-NAV 310 Navigator`, `--no173`, `--no106`.
Test hooks used for scripted screenshots: `--screenshot=<png> --shotframe=<n>`, `--usedoor`,
`--openinv`, `--hold=<slot>`, `--dblclick=<slot>`, `--dragout=<slot>`, `--look=<deg>`, `--pick`,
`--goto-item=<name>`, `--goto-door=<n>`, `--keypad[=code|right]`, `--173near`, `--blinkat=<n>`,
`--log173`, `--tesla`, `--infect=<0..100>`, `--radiochn=<1..5>`, `--ride=<door>:<obj>`, `--049near [--zombie]`, `--mtfnear`, `--log939`, `--log049`, `--logcp`, `--unlockexits`, `--remotedoor=off`, `--log079`, `--logend`, `--nukeoff`, `--contained106`, `--femurtest[=fail|talk]`, `--914test=<setting>`, `--log012`, `--log205`, `--open205`, `--walktest=<x>,<z>,<yaw>[,<feetY>]`, `--obj-view=<n>:<dx>:<dz>[:<feetY>]`, `--obj-view=<n>:<dx>:<dz>`, `--logprops`, `--wear=gas|nv`, `--106now`, `--waypoints`, `--096near`, `--intro173[=trigger]`.

```powershell
# room / model viewer (PgUp/PgDn cycle rooms; --model shows one model, --frame=N poses it)
Godot_v4.7.2-stable_mono_win64.exe res://scenes/RoomViewer.tscn --path . -- --room=room2
Godot_v4.7.2-stable_mono_win64.exe res://scenes/RoomViewer.tscn --path . -- "--model=GFX\npcs\106_2.b3d" --frame=300
# parser regression check, map dump (layout, events, item/door totals)
dotnet run --project ..\tools\RMeshCheck -- "..\SCP - Containment Breach v1.3.11"
dotnet run --project ..\tools\RMeshCheck -- "..\SCP - Containment Breach v1.3.11" --map d9341
```

Use the GUI exe, not `_console.exe`, for scripted runs: the console wrapper doesn't forward
the child process's output, so runs look like they hang.
The game finds the original data via `--data=<dir>`, the `SCPCB_DATA` env var, or a
`SCP - Containment Breach v1.3.11` folder next to the project/executable.

## SCP annex (new SCPs, test wing)

New SCPs from `docs/scp-registry.md` are built in a separate test wing first (map integration comes
later). Start it with `--annex` (implies `--no173 --no106`; add `--annex-scps` to keep them), or
`--annex=NNN` to start at SCP-NNN's door, or `--annex=NNN@x,z,yaw` for a spot inside a module
(module-local metres, yaw 0 = facing into the module).

- Code: `game/src/Annex/`. `AnnexKit` builds rooms from CB textures and props (walls with door and
  window holes, glass, lights, signs); `AnnexModule` is one SCP's module (local frame: entrance door
  at the origin, interior toward +z); `Annex` lays out the corridor and modules and runs clickable
  spots; `AnnexUi` has the dialog box (number keys), the text document reader, tints and fades;
  `AnnexItems` adds item templates after CB's table (documents use tempname `adoc`).
- Modules so far: 002, 003, 004, 005, 006, 007, 009, 010. SCP-008's agreed changes live in the CB event
  (`Game/Events/EventSystem.Outbreak008.cs`: dementia stage, Protocol G2 incineration, the outbreak
  spreading to guards and MTF).
- Models are built in code (`AnnexMesh`, `AnnexModels`): items use `annexgen:<name>` model paths and get
  inventory icons rendered from the same model (`AnnexIcons`). Textures come from
  `tools/annex_assets/textures.py`; CB-style containment labels from `tools/annex_assets/labels.py`, which
  reuses CB's label art (header, hazard icons) and an in-game photo (`--annex-photo=NNN` + `--screenshot`).
  Both write to `game/assets/annex` (`.gdignore`d; loaded at runtime).
- SCP-010's remote: double-click it to hold it; left-click the floor to send the tuned subject there,
  left-click the subject for orders (follow, stay and stare, give/take/drop items, rename, attack), left-click
  another collared person to tune to them, right-click to put it away. Each linked subject has its own
  colour: name tag over its head and a meter row on the left above the player's.
- Doors sit in 0.4 m wall sections reaching 2.3 m to each side (CB's leaves slide ~1.4 m each way).
- Signs are CB-style plates (`AnnexPlates`: stencil lettering on black/caution/danger/hazard/white/steel
  plates); live displays are LCD readouts in CB's DS-Digital font. Documents are rendered as CB pages
  (`AnnexDocs`: CB's header and footer from `doc_template.png`, Courier New body, `**highlights**`, the
  SCP's photo; typed logs, Journal-font notes, sticky notes). `tools/annex_assets/doctemplate.py` makes
  the templates. Equipment (desks, consoles, lockers, vending machine, bed, bookcases, chess table,
  breaker boxes, light fixtures, vents, HCZ pipes) is in `AnnexModels2.cs`.
- Human NPCs blink (`NpcHuman.BlinkTimer`); a collared puppet holding a stare keeps SCP-173 frozen except
  while it blinks, and its blink meter shows above the player's.
- Test hooks: `--annexlog` (state every ~second), `--annex-ft=<n>` (speed up module time),
  `--annex-test=NNN:arg` (scripted actions, e.g. `004:key7`, `003:fix`, `009:touch`, `010:follow`),
  `--annex-doorsize` (prints CB's door frame bounds), `--annex-show=model[:scale[:y[:yaw]]],...` (model
  showroom), `--annex-photo=NNN` (frames the label photo), `--annex-doc=<name>` (opens a document),
  `--annex-opendoors`, `--annex-platetest=<path>` (dumps plate textures).

## What is ported

- Map: CreateMap, FillRoom (doors, locks, codes, buttons, items, every random draw), the
  SCP-860 forest's draws, InitNewGame's tail and InitEvents, all on the bit-exact Blitz RNG.
- Rooms, props, lights/fog (CB's LightVolume), doors (all kinds, UseDoor, keycards, scanners,
  keypad screen, timers, links, auto-close), items (131 templates, pickup, inventory, wearables,
  first aid, eyedrops, SCP-500, S-NAV, radio with all five channels and the code channel,
  battery swaps), player (movement, stamina, blinking, death, fall).
- NPCs: Apache helicopters, SCP-173 (incl. MTF boxing), SCP-106, SCP-096, SCP-049, SCP-049-2, SCP-939, Nine-Tailed Fox squads
  (UpdateMTFUnit, all ten states; UpdateMTF arrival and intercom announcements), Class-D/clerk/guard (shooting, bleeding), waypoint
  pathfinding, skeletal animation for .b3d models. Levers (UpdateLever), rmesh trigger boxes.
- Events: alarm (start room), lockroom173, room2doors173, testroom173, room2offices3,
  room2tesla, pocketdimension (main room, pillar room, throne with SCP-106's eyes, the trench and its
  sweeping shape, the trick room, exits), lockroom096, 096spawn, room2servers (+ lever puzzle),
  room1archive, room2trick, 682roar, room3door, room2poffices2, room2pit, room2pit106,
  room2closets, room2elevator(2), room3tunnel, toiletguard, buttghost, checkpoint (zone stingers,
  SCP-1048 cameo, lockdown monitors and locks tied to 008/room2sl), 008 (lid, window scare),
  room2fan, room2offices2 (the duck), room049 (blackout, levers, 049 release, the 049-2 ending
  with its MTF firing squad), room2nuke (elevator, levers), room3storage (Storage Area 6: three
  SCP-939 patrols, door levers, the pit), room2sl (monitor wall with the live hallway camera feed, SCP-079's checkpoint lever,
  locked at the start like CB; SCP-049's walk-in once you look at the camera screen), room2ccont (lighting and remote door
  control levers), room079 (SCP-079 talks once remote door control is off and unlocks both gates
  when it's back on), exit1 and gateaentrance (gate doors, elevators to the surface), Gate B's ending
  (UpdateEndings: terrain and sky, the circling helicopter and rooftop sniper, the SCP-682 battle,
  endings B2 and B3, the ending screen) and Gate A's (SCP-106 against the H.I.D. turret, the run
  for the tunnel and the Chaos Insurgency, endings A1 and A2). All four endings play through.
  room106 (femur breaker: lure subject, sound transmission, magnets and the moving chamber; SCP-106
  is contained or breaks out exactly as in CB), 914 (key and knob, the booths, every Use914 recipe,
  the player refined: killed, cut up, mouse inverted or superhuman), room012 (SCP-012's platform,
  the pull, the 86-second composition, blood texture stages), room205 (SCP-205's lamps: the
  woman and three shadow figures on the cycle, the camera screen; entering breaks it, fatally),
  and the small events: room3pitduck, room3pit1048 (SCP-1048's drawing), room3servers, room4,
  tunnel2smoke, tunnel2, tunnel106, 106victim, 106sinkhole, endroom106, room2pipes106, testroom,
  room4tunnels, room2gw_b, room2scps2, room2shaft. Smoke emitters (World/Smoke.cs).
- SCP-1048-A (1048a), SCP-008-1 in the medibay, SCP-1162, the gateway airlocks (room_gw), SCP-966
  (room966), SCP-035 with its tentacles (room035, room2offices035), SCP-1123's memory, SCP-895
  (coffin, coffin106: the camera feed, night vision, the falling guard), SCP-970 (room2storage's loop),
  SCP-860 (the forest built from CB's grid and heightmaps, SCP-860-2), the maintenance tunnels
  (room2tunnel maze, generated from the seed like CB), room1lifts, SCP-1499's dimension (the mask,
  endless chunks, SCP-1499-1, the king's court) and SCP-513-1 (ringing SCP-513).
  All 74 events are ported, the intro included (start with --intro).
- SCP items: SCP-714 (and the plain ring), SCP-427's locket (healing, then the transformation),
  SCP-1025 (its six diseases), SCP-420-J, the SCP-500 variants, syringes, cigarettes, pills, and the
  clipboard and wallet as containers. SCP-178 and the glasses are disabled in CB 1.3.11.
- SCP-372 (pj), SCP-066 (room2cafeteria) and SCP-294: two quarters, the keypad panel, every drink in
  Data\SCP-294.ini (colour, sound, messages, damage, vomiting, death timers, explosions), cups you can drink.
- Menus: CB's main menu (new game with seed, intro and difficulty; load game; options), the pause
  menu (options, achievements), loading screens.
- Difficulty: Safe/Euclid/Keter change the event odds, NPC speeds and persistence, the blink rate,
  SCP-914's keycard odds and saving (Safe: F5 anywhere; Euclid: click a readable monitor; Keter: on
  quit, deleted on death).
- Save/load (user://saves): the player, items, doors, every event's states, every NPC linked back to
  its event, achievements, the explored map. The 37 achievements with CB's pop-ups.
- Readable monitors (the rmesh screens), SCP-096's gate elevator ambush, growing decals and SCP-106's
  spreading corrosion, helicopter bullet holes, solid NPCs.
- SCP-066's Ninth deafens until SCP-500 or SCP-427 cures it (a change from CB's 45 seconds).
- Not ported: CB's developer console.
- The player and NPCs climb stair steps up to 0.2 units (CB's ellipsoid colliders ride up steps; Godot spheres
  don't), via NpcMotion.Slide.
- Elevators (UpdateElevators): rides move the player, NPCs and items between cabins.
- SCP-008 infection (UpdateInfect): overlay, voices, messages, the observation-room ending; SCP-500 cures it.
- Audio: zone music, SCP-106 music, ambient stingers, room sound emitters, door/item/NPC sounds.

## Parity notes

- Simulation runs at 70 physics ticks/s, CB's `FPSfactor` base, so CB constants port 1:1.
- Room shading reproduces DX7 fixed-function blending in gamma space:
  `(vertex*ambient*2 + lightmap) * diffuse * 2`.
- Blitz evaluates function arguments left to right and never short-circuits `And`/`Or`; both
  matter for the random draws and are kept.
- B3D quaternions are conjugated relative to System.Numerics (Blitz's quat-to-matrix negates w).
- Not reproducible: CB's AccessCode (drawn after timing-dependent loading-screen draws) and
  runtime randomness (gameplay draws use a separate generator).
