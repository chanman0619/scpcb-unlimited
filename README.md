# SCPCB-D

SCP – Containment Breach v1.3.11 rebuilt in **Godot 4.7 (.NET / C#)**. The long-term goal is a
containment room and gameplay for every SCP on the wiki, designed to support multiplayer.

Licensing: the original game and its source are CC BY-SA 3.0 (Regalis11/scpcb), and so is
SCP Wiki content. This project follows the same license, and every wiki article used must
credit its authors.

## Layout

| Path | What |
|---|---|
| `game/` | Godot project (`ScpcbD.csproj`) |
| `game/src/Formats/` | Engine-independent parsers (rmesh, INI, rooms.ini); also compiled into `tools/RMeshCheck` |
| `game/src/World/` | Builds Godot scenes from original assets (rmesh rooms, textures) |
| `game/src/Player/` | First-person controller tuned to CB's `MovePlayer` |
| `game/src/Core/` | Units/coordinate conversion (Blitz LH to Godot RH, 1 Blitz unit = 2 m), data paths |
| `game/src/Tools/` | Dev tools (room viewer) |
| `tools/RMeshCheck/` | Console checker that parses every rmesh in the original install |
| `reference/scpcb-src/` | Upstream Blitz3D source (git-ignored; `git clone https://github.com/Regalis11/scpcb`) |
| `SCP - Containment Breach v1.3.11/` | Original install (git-ignored); assets are loaded from here at runtime |

## Running

Requires the Godot 4.7.2 .NET build and the .NET 8 SDK.

```powershell
cd game
dotnet build
# the game: seeded facility (random seed if omitted). WASD/Shift/Ctrl, click door buttons,
# click items to pick up, Tab inventory (drag to move/drop, double-click to use), right-click
# to put an item away, N noclip, F2 debug view, F3 fog.
# --spawn=<room>, --topdown overview, --items (sample items at spawn), --give=key3,paper:Document SCP-173
# test hooks: --usedoor --openinv --hold=<slot> --look=<deg> --pick --screenshot=<png> --shotframe=<n>
Godot_v4.7.2-stable_mono_win64.exe --path . -- --seed=d9341 --spawn=room2closets
# room viewer (PgUp/PgDn cycle rooms, N noclip, F12 screenshot)
Godot_v4.7.2-stable_mono_win64.exe --path . -- --room=room2
# headless-style capture: renders, saves, quits
Godot_v4.7.2-stable_mono_win64.exe --path . -- --room=008 --screenshot=user://shots/008.png
# parser regression check over all 113 rmesh files
dotnet run --project ..\tools\RMeshCheck -- "..\SCP - Containment Breach v1.3.11"
```

Use the GUI exe, not `_console.exe`, for scripted runs: the console wrapper doesn't forward
the child process's output, so runs look like they hang.
The game finds the original data via `--data=<dir>`, the `SCPCB_DATA` env var, or a
`SCP - Containment Breach v1.3.11` folder next to the project/executable.

## Parity notes

- Simulation runs at 70 physics ticks/s, CB's `FPSfactor` base, so CB constants port 1:1.
- Room shading reproduces DX7 fixed-function blending in gamma space:
  `(vertex*ambient*2 + lightmap) * diffuse * 2`.
