<p align="center"><img src="docs/images/logo.png" alt="SCP - Containment Breach Unlimited" width="620"></p>

<p align="center"><b>SCP - Containment Breach v1.3.11, rebuilt in Godot 4 (C#), with a much bigger facility,
174 new SCPs, a living population of staff and Class-D, and co-op for up to four players.</b></p>

<p align="center">
<a href="docs/video/trailer.mp4"><img src="docs/images/trailer-preview.gif" alt="Gameplay trailer: click to watch" width="720"></a><br>
<b><a href="docs/video/trailer.mp4">Watch the trailer</a></b> (1:34, with sound)
</p>

<p align="center">
<img src="docs/images/gallery/main-menu.jpg" alt="Main menu" width="400">
<img src="docs/images/gallery/scp097.jpg" alt="SCP-097" width="400">
<img src="docs/images/gallery/multizone-map.jpg" alt="The multi-zone facility" width="400">
</p>

## Install

### Installer (recommended)

1. **Download** `SCPCB-Unlimited-Setup-0.32.3.exe` from the [Releases](https://github.com/chanman0619/scpcb-unlimited/releases) page.
2. **Run it.** It installs everything the game needs:
   - the game
   - its .NET runtime
   - the original SCP - Containment Breach data

   There is nothing else to download and no admin rights are needed.
3. **Play** from the desktop shortcut. Your saves and settings are kept in `%APPDATA%\Godot\app_userdata\SCPCB-D`, so they survive reinstalls.

To uninstall, use *Apps & features* in Windows, or the uninstaller in the Start menu.

### Build from source

1. **Get the original game.** SCP - Containment Breach v1.3.11 is free from [scpcbgame.com](https://www.scpcbgame.com/).
   Put its `SCP - Containment Breach v1.3.11` folder in the repository root, next to `game/`.
   Alternatively, set the `SCPCB_DATA` environment variable to wherever it is.
2. **Install the tools:**
   - [Godot 4.7.2 .NET](https://godotengine.org/download/windows/)
   - [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
3. **Build and run:**
   ```powershell
   git clone https://github.com/chanman0619/scpcb-unlimited.git
   cd scpcb-unlimited/game
   dotnet build
   Godot_v4.7.2-stable_mono_win64.exe --path .
   ```
4. **To build the installer yourself,** you also need Godot's 4.7.2 .NET export templates and [Inno Setup 6](https://jrsoftware.org/isinfo.php). Then run `installer/build-installer.ps1`. The installer lands in `build/installer/`.

## System requirements

Targets 60 fps at 1080p with no issues. These are estimates: the game was measured at a steady 60 fps on a
Ryzen 9 7950X + RTX 4080, using about 4.5 GB of RAM at its busiest (every SCP loose, full NPC population). The
heaviest load is on the CPU: a large facility, about 80 NPCs with their own AI, and many SCP rooms ticking at once.

| | Minimum | Recommended |
|---|---|---|
| OS | Windows 10 64-bit | Windows 10/11 64-bit |
| CPU | 6 cores, e.g. Ryzen 5 3600 / Core i5-9600K | 8 cores, e.g. Ryzen 7 5800X / Core i7-10700K or newer |
| RAM | 8 GB | 16 GB |
| GPU | Vulkan 1.2, 4 GB VRAM, e.g. GTX 1060 6 GB / RX 580 | 8 GB VRAM, e.g. RTX 2070 / RX 6700 XT or newer |
| Storage | 1 GB free (HDD) | 1 GB free on an SSD (shorter load times) |

New games take about 10 to 15 seconds to load on the test machine. Allow longer on slower CPUs and hard drives.

## Major features

### The facility

- **The whole original game.** Every room, event, ending and SCP of v1.3.11, rebuilt.
- **174 new SCPs,** from SCP-002 to SCP-200. Each has a room built from its article's containment procedures, with documents to read and its own effects. Many can get out, and many affect each other.
- **A much bigger facility,** different with every seed:
  - six Light Containment areas and a ring of Heavy Containment zones
  - Super Heavy Containment, behind Level 4 doors
  - Entrance Zones and Living Quarters
  - checkpoints between them, and several gates that lead out
- **Hazard wings.** Containment is divided into Biological, Dangerous, Cognitive, Anomalous and Sentient wings, with signs and outlines on the maps.
- **Lower levels** under crowded zones, reached by lifts and emergency stairwells. Lifts can break down and be repaired.
- **Trams** between zones. Each line needs its power switched on from a control room first.
- **New rooms:** catwalk crossroads, giant fan rooms, new hallways, storerooms, armories, vaults and private quarters.
- **Zone maps, signs and the S-NAV,** which can hold waypoints and be drawn on. The Ultimate version tracks dangerous SCPs.

### The SCPs

- **24 event rooms.** Once certain hostile SCPs have breached containment, opening the door of their event room shows what they can do. Each happens once.
- **SCPs roam the whole site.** They travel between zones, hunt staff as well as players, and stay where they are when you save and load.
- **Recontainment.** Loose SCPs can be put back with the controls in their rooms.
- **SCP-079 has an opinion of you.** At Safe it may open a storage room for you. At Keter it shuts doors in your face and lets other SCPs out. Talk to it, plug it in, or pull the plug.
- **Many more SCP-914 and SCP-030 recipes.**
- **SCP-158 moves souls.** Take them from people and 25 SCPs, and put them in other bodies.

### The people

- **A living population** of Class-D, researchers, guards and Mobile Task Forces, with the numbers you choose.
  - They form groups with leaders and know only parts of the map.
  - They look for keycards, weapons and first aid, and remember where they saw them.
  - They learn how each SCP works, and try to escape or do their jobs.
- **Guard squads** patrol, look into noises and bodies, call for help, and recontain SCPs.
- **Mobile Task Forces,** including Omega-7 with SCP-105 and SCP-076-2.
- **Your own group.** Persuade Class-D to follow you and give them orders.
- **Stealth.** Guards have a field of view and hearing. Sneak, hide or wear a disguise.

### Surviving

- **Weapons:** the P90, tranquilliser gun and flame projector, hand-to-hand fighting and knockouts.
- **Equipment:** vests, bandoliers, wallets, clipboards, medical bags and fire extinguishers. Every body can be searched.
- **Cover your ears** to resist SCPs that work through sound, and **rest on beds** to recover.
- **Effects you can read,** with an icon for each and sounds from your own body as they get worse.
- **First-person hands** for every item, and first-person death animations.

### Ways to play

- **Co-op multiplayer (beta)** for up to four players, through Steam or by address. It has custom characters, text, voice and radio chat, reviving, spectating, and saves that players can rejoin.
- **Chaos difficulty.** Every hostile SCP is out from the start, and there is no saving.
- **New Game+.** Carry your inventory and achievements into a new facility on the next difficulty up.
- **Many new achievements.**

### Comfort

- **Gamepad support,** with every button and key rebindable.
- **Options** for video, audio and controls, and screenshots with F12.
- **In-game updates,** an installer with everything included, and crash reports.
- **Short loading times** and a steady frame rate, even with every SCP loose.

## New SCPs

<details>
<summary>All 174 new SCPs (click to expand)</summary>

| SCP | Title |
|---|---|
| SCP-002 | The Living Room |
| SCP-003 | Biological Motherboard |
| SCP-004 | The 12 Rusted Keys and the Door |
| SCP-005 | Skeleton Key |
| SCP-006 | Fountain of Youth |
| SCP-007 | Abdominal Planet |
| SCP-009 | Red Ice |
| SCP-010 | Collars of Control |
| SCP-011 | Sentient Civil War Memorial Statue |
| SCP-013 | Blue Lady Cigarettes |
| SCP-014 | The Concrete Man |
| SCP-015 | Pipe Nightmare |
| SCP-016 | Sentient Microorganism |
| SCP-017 | Shadow Person |
| SCP-018 | Super Ball |
| SCP-019 | The Monster Pot |
| SCP-020 | Unseen Mold |
| SCP-021 | Tattoo Dragon |
| SCP-022 | The Morgue |
| SCP-023 | Black Shuck |
| SCP-024 | Game Show of Death |
| SCP-025 | Broken Wardrobe |
| SCP-026 | Afterschool Retention |
| SCP-027 | The Vermin God |
| SCP-028 | Knowledge |
| SCP-030 | The Homunculus |
| SCP-031 | What is Love? |
| SCP-032 | Brothers' Bride |
| SCP-033 | The Missing Number |
| SCP-034 | Obsidian Ritual Knife |
| SCP-037 | Dwarf Star |
| SCP-038 | The Everything Tree |
| SCP-039 | Proboscis Monkeys |
| SCP-040 | Evolution's Child |
| SCP-041 | Thought-Broadcasting Patient |
| SCP-042 | A Formerly Winged Horse |
| SCP-043 | The Beatle |
| SCP-044 | World War II Era Molecular-Fission Cannon |
| SCP-046 | "Predatory" Holly Bush |
| SCP-047 | Microbial Mutagen |
| SCP-048 | The Cursed SCP Number |
| SCP-051 | Japanese Obstetrical Model |
| SCP-052 | Time-Traveling Train |
| SCP-053 | Young Girl |
| SCP-054 | Water Nymph |
| SCP-055 | [unknown] |
| SCP-056 | A Beautiful Person |
| SCP-057 | The Daily Grind |
| SCP-058 | Heart of Darkness |
| SCP-059 | Radioactive Mineral |
| SCP-060 | Infernal Occult Skeleton |
| SCP-061 | Auditory Mind Control |
| SCP-062 | "Quantum" Computer |
| SCP-063 | "The World's Best TothBrush" |
| SCP-064 | Flawed von Neumann Structure |
| SCP-065 | Destroyed Organic Catalyst |
| SCP-067 | The Artist's Pen |
| SCP-068 | The Wire Figure |
| SCP-069 | Second Chance |
| SCP-070 | Iron Wings |
| SCP-072 | The Foot of the Bed |
| SCP-073 | "Cain" |
| SCP-074 | Quantum Woodlouse |
| SCP-075 | Corrosive Snail |
| SCP-076 | "Able" |
| SCP-077 | Rot Skull |
| SCP-078 | Guilt |
| SCP-080 | Dark Form |
| SCP-081 | Spontaneous Combustion Virus |
| SCP-082 | "Fernand" the Cannibal |
| SCP-084 | Static Tower |
| SCP-085 | Hand-drawn: "Cassy" |
| SCP-086 | The Administrator |
| SCP-087 | The Stairwell |
| SCP-088 | The Lizard King |
| SCP-090 | Apocorubik's Cube |
| SCP-091 | Nostalgia |
| SCP-092 | "The Best of The 5th Dimension" |
| SCP-093 | Red Sea Object |
| SCP-094 | Miniature Event Horizon |
| SCP-095 | The Atomic Adventures of Ronnie Ray-Gun |
| SCP-097 | Old Fairgrounds |
| SCP-098 | Bladed Crabs |
| SCP-099 | The Portrait |
| SCP-101 | Hungry Bag |
| SCP-103 | The Never-Hungry Man |
| SCP-104 | The Lonely Ball |
| SCP-105 | "Iris" |
| SCP-107 | The Turtle Shell |
| SCP-109 | Infinite Canteen |
| SCP-111 | Dragon-Snails |
| SCP-113 | The Gender-Switcher |
| SCP-114 | Bringer of Conflict |
| SCP-115 | Miniature Dump Truck |
| SCP-116 | The Broken Boy |
| SCP-117 | Complete Multitool |
| SCP-118 | Nuclear Protists |
| SCP-119 | Timecrowave |
| SCP-120 | Teleporting Paddling Pool |
| SCP-121 | Concrete Cradle |
| SCP-122 | no more monstɘrs. |
| SCP-123 | Contained Miniature Black Hole |
| SCP-124 | Fertile Soil |
| SCP-125 | Contagious Reflection |
| SCP-126 | Invisible Friend |
| SCP-127 | The Living Gun |
| SCP-128 | Kinetic Energy Entity |
| SCP-129 | Progressive Fungal Infection |
| SCP-131 | The "Eye Pods" |
| SCP-132 | Broken Desert |
| SCP-133 | Instant Hole |
| SCP-134 | Star-Eyed Child |
| SCP-135 | Universal Carcinogen |
| SCP-136 | Naked Doll |
| SCP-137 | The Real Toy |
| SCP-138 | The Ever-Living Man |
| SCP-139 | All Eyes on Lucian |
| SCP-140 | An Incomplete Chronicle |
| SCP-141 | Codex Damnatio |
| SCP-142 | One-Armed Bandit |
| SCP-143 | The Bladewood Grove |
| SCP-144 | Tibetan Rope to Heaven |
| SCP-145 | Man-Absorbing Phone |
| SCP-146 | Bronze Head of Shame |
| SCP-147 | Anachronistic Television |
| SCP-149 | The Blood Flies |
| SCP-150 | Ship of Theseus |
| SCP-151 | The Painting |
| SCP-152 | Book of Endings |
| SCP-153 | Drain Worms |
| SCP-154 | Offensive Bracelets |
| SCP-155 | Infinite Speed Computer |
| SCP-156 | Reanimating Pomegranate |
| SCP-157 | Mimetic Predator |
| SCP-158 | Soul Extractor |
| SCP-159 | The Perfect Lock |
| SCP-160 | Predator Drone |
| SCP-162 | Ball of Sharp |
| SCP-163 | An Old Castaway |
| SCP-164 | Squid Tumors |
| SCP-165 | The Creeping, Hungry Sands of Tule |
| SCP-167 | Infinite Labyrinth |
| SCP-168 | Sentient Calculator |
| SCP-169 | The Leviathan |
| SCP-170 | A Tube of Superglue |
| SCP-171 | Collective Brain Foam |
| SCP-172 | The Gearman |
| SCP-174 | Ventriloquist's Dummy |
| SCP-175 | Treasure Map |
| SCP-176 | Observable Time Loop |
| SCP-177 | Checkmate |
| SCP-178 | "3-D" Specs |
| SCP-179 | Sauelsuesor |
| SCP-180 | Identity Thieving Hat |
| SCP-181 | "Lucky" |
| SCP-182 | "Rider" |
| SCP-183 | "Weaver" |
| SCP-184 | The Architect |
| SCP-185 | The Radio |
| SCP-186 | To End All Wars |
| SCP-187 | Double Vision |
| SCP-188 | The Craftsman |
| SCP-189 | Hair-Imitating Parasite |
| SCP-190 | A Prize Toybox |
| SCP-191 | Cyborg Child |
| SCP-192 | Flawless X-Ray Machine |
| SCP-193 | The Tissue Snail |
| SCP-194 | Thank You For Your Cooperation |
| SCP-195 | A "Medicinal Whiskey" |
| SCP-196 | Time Paradox |
| SCP-197 | The Greenhouse |
| SCP-198 | Cup of Joe |
| SCP-199 | Spy Ferns |
| SCP-200 | Chrysalis |

</details>

### Reworked SCPs

These SCPs were already in the original game and have been reworked closer to their articles:

- **SCP-008:**
  - A dementia stage late in the infection.
  - Gunfire can't stop SCP-008-1.
  - The outbreak spreads to the guards it attacks.
  - SCP-006 also cures it.
- **SCP-012:**
  - Light is the trigger: it is safe while the room is dark.
  - Night vision is immune.
  - Puppets and Class-D get pulled in too.
- **SCP-035:** once freed, it roams as a second "player" with its own inventory, and trades or fights.
- **SCP-049:**
  - Lavender makes it hesitate.
  - It goes for the sick first and turns corpses into SCP-049-2.
- **SCP-066:**
  - "Are you Eric?" changes how it treats you.
  - New effects, and a gift if you play its notes right.
- **SCP-079:**
  - You can talk to it through a terminal.
  - You can let it out into the security network, or pull its plug.
- **SCP-096:**
  - It lives in its own airtight cell.
  - A photo or camera feed of its face triggers it.
  - It is truly unstoppable.

## Gallery

<p align="center">
<img src="docs/images/gallery/scp007.jpg" alt="SCP-007" width="400">
<img src="docs/images/gallery/scp011.jpg" alt="SCP-011" width="400">
<img src="docs/images/gallery/scp014.jpg" alt="SCP-014" width="400">
</p>
<p align="center">
<img src="docs/images/gallery/scp021.jpg" alt="SCP-021" width="400">
<img src="docs/images/gallery/scp023.jpg" alt="SCP-023" width="400">
<img src="docs/images/gallery/scp024-studio.jpg" alt="SCP-024" width="400">
</p>
<p align="center">
<img src="docs/images/gallery/scp026-dream.jpg" alt="SCP-026" width="400">
<img src="docs/images/gallery/scp030.jpg" alt="SCP-030" width="400">
<img src="docs/images/gallery/scp042.jpg" alt="SCP-042" width="400">
</p>
<p align="center">
<img src="docs/images/gallery/scp046.jpg" alt="SCP-046" width="400">
<img src="docs/images/gallery/scp054.jpg" alt="SCP-054" width="400">
<img src="docs/images/gallery/scp062.jpg" alt="SCP-062" width="400">
</p>
<p align="center">
<img src="docs/images/gallery/scp072.jpg" alt="SCP-072" width="400">
<img src="docs/images/gallery/scp074.jpg" alt="SCP-074" width="400">
<img src="docs/images/gallery/scp078.jpg" alt="SCP-078" width="400">
</p>
<p align="center">
<img src="docs/images/gallery/scp082.jpg" alt="SCP-082" width="400">
<img src="docs/images/gallery/scp009.jpg" alt="SCP-009" width="400">
<img src="docs/images/gallery/npc-groups.jpg" alt="An MTF group and its leader" width="400">
</p>
<p align="center">
<img src="docs/images/gallery/death-screen.jpg" alt="The death screen" width="400">
<img src="docs/images/gallery/credits.jpg" alt="The credits" width="400">
<img src="docs/images/gallery/audio-options.jpg" alt="Audio options" width="400">
</p>

## Changelog

The full version history is in **[Changelog.txt](Changelog.txt)**, written in the original game's format.

## Credits and license

- **The original game:** SCP - Containment Breach is by Regalis11 and the Undertow Games team ([source](https://github.com/Regalis11/scpcb)).
- **The SCPs:** they are based on works of the [SCP Foundation](https://scp-wiki.wikidot.com/) community. Every article and its authors are listed in the in-game credits, and in `game/assets/credits.txt`.
- **License:** the game, its source and SCP Wiki content are licensed under [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/), and so is this project.

## Developer notes

### Layout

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

### Running

Requires the Godot 4.7.2 .NET build and the .NET 8 SDK.

```powershell
cd game
dotnet build
Godot_v4.7.2-stable_mono_win64.exe --path . -- --seed=d9341
```

Controls (CB defaults): WASD move, Shift sprint, Ctrl crouch (toggle), Space blink (hold to keep
the eyes shut), click buttons and items, Tab inventory (drag to move or drop, double-click to
use), right-click to put the held item away, H cover your ears. Dying opens the death menu (load or quit).
Debug: N noclip, F2 debug view, F3 fog.

Options after `--`: `--seed=<text>` (random if omitted), `--spawn=<room>` (default: CB's start
spot), `--topdown`, `--items`, `--give=key3,nav:S-NAV 310 Navigator`, `--no173`, `--no106`.
Performance: every debug launch appends frame spikes to `spikes.log` (HITCH/LOW/STAT lines, F8 = MARK; `--no-spikelog` turns it off,
`python tools/spikes_summary.py --last` summarises). `--slidebench=x,y,z[;...]` times NPC collision moves at Blitz points,
`--logcoll` prints each room's collision triangle stats, `--profev` gives per-NPC timers. Allocation hunting: `--allocprobe[=s]`
(top allocated types to `allocprobe.log`), `--allocbisect` (pauses each script type in turn, writes the drop to `allocbisect.log`). Physics runs on Jolt (Godot Physics
took up to 400 ms for one NPC move against some room meshes).

Test hooks used for scripted screenshots: `--screenshot=<png> --shotframe=<n>`, `--usedoor`,
`--openinv`, `--hold=<slot>`, `--dblclick=<slot>`, `--dragout=<slot>`, `--look=<deg>`, `--pick`,
`--goto-item=<name>`, `--goto-door=<n>`, `--keypad[=code|right]`, `--173near`, `--blinkat=<n>`,
`--log173`, `--tesla`, `--infect=<0..100>`, `--radiochn=<1..5>`, `--ride=<door>:<obj>`, `--049near [--zombie]`, `--mtfnear`, `--log939`, `--log049`, `--logcp`, `--unlockexits`, `--remotedoor=off`, `--log079`, `--logend`, `--nukeoff`, `--contained106`, `--femurtest[=fail|talk]`, `--914test=<setting>`, `--log012`, `--log205`, `--open205`, `--walktest=<x>,<z>,<yaw>[,<feetY>]`, `--obj-view=<n>:<dx>:<dz>[:<feetY>]`, `--obj-view=<n>:<dx>:<dz>`, `--logprops`, `--wear=gas|nv`, `--106now`, `--waypoints`, `--096near`, `--intro173[=trigger]`.

Guns and NPC combat (2026-12-09): the P90 is an item (`p90`, State = magazine, State2 = spare rounds). Guards spawn with a Level 3 card and a P90, researchers with a Level 2 card (LCZ) or 3 (elsewhere), Nine-Tailed Fox with a Level 4 card, a first aid kit and a P90, all searchable on the body. Double-click the P90 to hold it (LMB fire, R reload, RMB put away). NPCs knock out at 25 health and die at 0, close doors behind them and vary their routes. Test hooks: `--gun[=fireFrame[,rounds]]` (a P90 in hand, auto-fire), `--gunat=human|mtf` (target 4 m ahead), `--gunlog`, `--gunside` (gun in profile), `--gunprofile`, `--bigholes`, `--injuries=<n>` (bleeding), `--bones`, `--collardebug`, `--annex-test=010:crouchview|standview`, `--npcclimb`, `--tesla=<units>`, `--goto-event=<name>`, `--970walk [--970start=<0..1>] [--970back]` (with `--goto-event=room2storage`: auto-walk SCP-970's loop, logs each wrap), `--punchtest [--punchhold]` (two Class-D fight in front of you; the loser carries a Level 3 card to be looted), `--teslanpc [--teslarash]` (six Class-D sent through the nearest tesla gate; `--teslarash` makes them all rush it; `--poplog` logs `[TESLA]` lines). `--routetest=<room>|event=<name>:x,z:x,z` (an NPC walks between two room-local points; `--routerole=researcher|guard`, `--route049` drops SCP-049 6 m ahead of it to watch it flee), `--doorpair` (lockroom interlock check). Annex clusters and the overlap pass (2026-12-09): MapGenerator.PlaceAnnex first builds one cluster per zone with 2+ modules: a 6 m wide annex hallway (1-3 cells) off a spare CB corridor, ending in a 12 m hub hall with pillars; modules hang off the hub's sides and the hallway's (annex/AnnexHall.cs builds the cells: full-size hallway links, 4x3 m portals to modules, a door wall with an "SCP ANNEX" sign onto the CB room, SCP-NNN plates over portals, the zone's name in hubs). Hall cells are not CB rooms: CB's counts and named rooms don't see them (clusters keep off EZ corners, where room2ccont reaches past its cell). A module with no spot gets a winding hallway (up to 6 cells) off a spare corridor or an annex hall (HallRescue). After CB's rooms are placed, CompensateAnnex moves any module that runs into a CB room to free space reached by new hallway cells (its old cell becomes a hallway so CB's doorway still leads on) and places modules that still had no room. `--annex-mapcheck` reports hubs, hall cells, moved and rescued modules; `--annex-noclusters` turns clusters off; `--goto-annex=hub|hall|entrance|outside` starts at a cluster. Annex branch points (2026-12-09): when an Entrance Zone module finds no spare corridor to hang off, MapGenerator.AddBranchPoint pushes one of the zone's dead ends a cell further out (or round a corner); the cell it leaves becomes an uncounted annex corridor that modules may branch off (up to 4 per module). `--annex-mapcheck` reports them. SCP-013 (EZ, Level 2): records office with a washbasin mirror (a live reflection: `AnnexMirror`) and a camera whose feed is on the desk, and the Level 2 vault with the carton (click for a cigarette), a book of matches and Rivers' evidence shelf. Smoking one (needs the matches) makes every mirror and security feed show the Blue Lady where you stand (`Reflection`, render layer 19, hidden from the player's own camera), with occasional hair lines and rewritten death reports; permanent. Test hooks: `--annex-test=013:smoke|mirror|feed`, `--mirrordump=<png>`, `--reflog`. SCP-014 to SCP-020 (2026-12-09): 014 (LCZ, L2) Robert in his armchair, the gramophone to wind (he talks only while it plays; a cheered-up Robert hints at a nearby room), a camera feed on the desk; 015 (HCZ, L3) wrong pipes of flesh/bone/glass out of a maintenance room wall, growing unwatched, bursting (8 random contents) when you sprint or use an item nearby or touch one, sealant canisters cap them; 016 (HCZ, L4) cold lab with airlock showers: blood-contact infection, stages, one stress mutation, Code Sigma panel (a guard who shoots the infected), cured by 500/006; 017 (HCZ, L4) shadow person in an acrylic cage under 8 arc lamps that fail one by one: your shadow on it kills, out of the cage it drifts after you through the dark, spare lamps (hold one, click a dead lamp) reseal it; 018 (HCZ, L3) the super ball loose in its chamber, faster every bounce (~40 s to 40 m/s), hurts by speed (death text gives the real impact speed), breaks lights and the booth glass, goo stops it, pick it up and throw it; 019 (HCZ, L4) the vase on the grate: packs of SCP-019-2 (shootable, `IShootable`; some half transparent without NVG), incinerator button (30 min quiet), cooling panel slows the waves, an item in the vase floods them out; 020 (HCZ, L4) BRA-12: mold only on cameras (render layer 18, culled from the player's camera), spore level with stages, decon shower, readout, Dr. Rossi in his steamy office pulls a scalpel (`NpcHuman.AttackPlayer(berserk)`, `PunchInjury`). Test hooks: `--annex-test=014:silent|wind|talk`, `015:burstN|grow`, `016:touch|late|sigma|cure|mutate`, `017:dark|relight|shadow|lamp`, `018:fast|settle|hitNN`, `019:wave|fire|opendoor`, `020:spores|late|knife|cure`. A zone now gets up to 3 clusters, and a module that finds no spot in its own zone spills into the next (HCZ -> LCZ -> EZ; mapcheck reports the count). `--goto-annex=hub:NNN` starts in the hub SCP-NNN hangs off. The `--annex` test corridor holds only the batch under test (`Annex.TestBatch`, now 014-020); `--annex-set=all` or `--annex-set=002,005` builds others, and a module named by `--annex=NNN`, `--annex-test`, `--annex-photo` or `--annex-shots` is always added. The corridor has no NPCs (only those inside SCP rooms); `--annex-pop` brings back its old test population (two Class-D, a guard, two researchers). NPCs fall into SCP-106's sinkholes (Class-D walk in, researchers and guards steer round), everyone runs from roaming hostile SCPs (173, 106, 096, 049, 008/zombies, 939, 966), and NPCs press linked doors (checkpoints, lockrooms) properly so the interlock stays in step.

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

### SCP annex (new SCPs, test wing)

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
- SCP-010's remote: double-click it in the inventory to hold it; click for the tuned subject's orders
  (follow, stay and stare, give/take/drop items, rename, attack), double-click to send them where you're aiming,
  click another collared person to tune to them and open their orders, right-click to put it away. Each linked subject has its own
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
- Out in the facility (2026-12-09, `Annex/AnnexWorld.cs`, `World/Npcs/NpcHuman.Annex.cs`): annex SCPs
  reach past their rooms and act on the facility's people. `AnnexWorld` gives them the living (player and
  NPCs), a light level from the map's lamps (`--annex-lightscan` logs its spread over the waypoints), a
  route over CB's waypoints through open doors and a wall-sliding step. `NpcHuman.AddThreat` registers a
  loose annex thing: NPCs see it, run from it if hostile, and armed guards shoot at it if it's shootable
  (`[SHOOTSCP]`); `NpcHuman.Hurt`/`Vanish`/`ShootAt` are the hooks. 014: a nearby Class-D or researcher
  winds the run-down gramophone. 015: every 4-7 min, unwatched, a knot of pipes grows out of a wall of a
  nearby room (pipe rooms and tunnels first, up to 6); out there they burst for anyone running past, NPCs
  hurt by the contents. 016: NPCs catch it (the cold room, blood contact with carriers or their bodies,
  contact with an infected player; at the breach a nearby worker may already carry it), cough, bleed and
  die on the player's timeline; guards shoot anyone coughing blood. 017: out of its cage, it leaves through
  an open front door after the nearest living thing, moving only through dark (light < 0.06), engulfing
  NPCs without trace; relighting the cell calls it home. 018: outside its room it hits NPCs by speed (32+
  m/s kills), smashes the map's lights, and NPCs run from it when it's fast. 019: SCP-019-2 hunt the
  nearest living thing out through open doors and across the map, bite NPCs, and come back in after
  prey. 020: spores escape once the front door has stood open 20 s, spread room to room every 2.5-4 min
  (up to 10) and with heavy carriers; anyone breathing them takes a dose (player at a third of the lab
  rate), at 75% NPCs turn on whoever is nearest, at 100% they collapse. `--poplog` logs `[014]`..`[020]`.
  Checkpoints: an NPC stopped by a checkpoint in lockdown reads its monitor (`[MONITOR]`), searches rooms
  it hasn't been in for the control room (room2sl's lever for checkpoint1, SCP-008's lid for checkpoint2),
  works it (`[CONTROL]`), and goes back; NPCs on both sides of an interlocked pair take turns (4 s).
  Extra test hooks: `--cp-lockdown`, `--annex-test=015:spread`, `016:npc`, `017:loose`, `019:loose`, `020:spread`.
- Test hooks: `--annexlog` (state every ~second), `--annex-ft=<n>` (speed up module time),
  `--annex-test=NNN:arg` (scripted actions, e.g. `004:key7`, `003:fix`, `009:touch`, `010:follow`),
  `--annex-doorsize` (prints CB's door frame bounds), `--annex-show=model[:scale[:y[:yaw]]],...` (model
  showroom), `--annex-photo=NNN` (frames the label photo), `--annex-doc=<name>` (opens a document),
  `--annex-opendoors`, `--annex-platetest=<path>` (dumps plate textures).

### What is ported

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

### Parity notes

- Simulation runs at 70 physics ticks/s, CB's `FPSfactor` base, so CB constants port 1:1.
- Room shading reproduces DX7 fixed-function blending in gamma space:
  `(vertex*ambient*2 + lightmap) * diffuse * 2`.
- Blitz evaluates function arguments left to right and never short-circuits `And`/`Or`; both
  matter for the random draws and are kept.
- B3D quaternions are conjugated relative to System.Numerics (Blitz's quat-to-matrix negates w).
- Not reproducible: CB's AccessCode (drawn after timing-dependent loading-screen draws) and
  runtime randomness (gameplay draws use a separate generator).
