# Multi-zone facility (plan, 2026-12-10)

User decisions: several Light Containment zones cluster together. Checkpoints connect them to several
Heavy Containment zones, which lead out to several Entrance Zones, and every Entrance Zone ends in a gate
(A, B, C, D...).

- Zone counts are seeded: 2-4 LCZ, 2-3 HCZ, 2-3 EZ.
- Gates C and on reuse the Gate A/B scenes and endings under their own letter.
- CB's SCP rooms appear once each, spread over the zones of their type. The player starts in the LCZ with 173.
- Inside each zone, the layout is built like one of CB's zone bands.
- New zone types are allowed if they match the lore.
- CB seed parity is given up: a seed no longer reproduces CB's map.

## World layout

```
 margin row (Gate A surface at y=500 above it; dimension1499 at y=800)
 [ EZ 0 ][ EZ 1 ][ EZ 2 ]          top tier: each EZ has its gate in its top rows
   |cp2     |cp2    |cp2           1-row gap: checkpoint2 cells where an HCZ and an EZ overlap
 [ HCZ 0  ][  HCZ 1  ]             middle tier
   |cp1   |cp1   |cp1              1-row gap: checkpoint1 cells
 [ LCZ 0 ]-[ LCZ 1 ]-[ LCZ 2 ]     bottom tier; same-tier neighbours joined by a corridor through the 1-column gap
 margin row (173 intro, pocket dimension in its corners)
```

- Each region is 18 x 7 cells, about CB's band plus a row for annex rooms. A tier's regions are
  centred over the widest tier. Grid y still grows downward (LCZ at the bottom), as in CB.
- Every region links to each region it horizontally overlaps in the next tier, through one
  checkpoint cell each. Same-tier neighbours link through one corridor cell. Every region therefore
  has a way up and a way down, and there are several escape routes.
- Per cell: `_t` (CB room-type grid), `_reg[x,y]` (region id or -1), and each region's type (0 LCZ,
  1 HCZ, 2 EZ, as CB's `GetZone`). `RoomInstance.Zone` stays the type (1..3), so the 157 existing
  reads keep working. A new `RoomInstance.Region` holds the instance.

## Inside a region (CB's band algorithm, scaled to one zone)

1. Carve: start at the region's bottom port, then alternate CB's horizontal runs
   (width 10-15) with vertical rises carrying 4-5 hallways, until the top row. Every other port
   (side links, extra checkpoints) is joined to the nearest carved cell by an L-shaped corridor.
2. Count room shapes for the region, then CB's forcing steps per region: at least 5 ROOM1s, one
   ROOM4 and one ROOM2C.
3. Named rooms: each CB room of the zone's type goes to one region of that type (seeded),
   at CB's fractional slot within that region's shape counts. LCZ 0 always holds "start",
   "room2closets" and "lockroom" (the intro path). Gates: Gate A (gateaentrance + room1lifts),
   Gate B (exit1), then C, D... (more gateaentrance rooms sharing the one Gate A surface, each
   remembering its letter) go to the EZs in turn, in the region's top rows.
4. Annex rooms: PlaceAnnex uses the per-cell zone instead of rows, so clusters can land in any
   region of the module's zone.

## Phases

1. **Generator** behind `--multizone`: world grid, regions, carve, ports, counts, named rooms,
   checkpoints and doors. `--multizone-mapcheck=N` checks connectivity (every region reachable from
   start, every gate reachable), that each named room is placed once, and overlaps. `--mapdump=png`
   draws the layout.
2. **Game systems:** zone by room rather than by z (AudioDirector.PlayerZone, door kinds), the special
   rooms moved into the margins, the S-NAV map size, Population (an LCZ -> HCZ -> EZ -> gate route over
   any regions), and the guards' known SCP rooms per region.
3. **Gates:** an event per gate room (CreateEvent for every gateaentrance and exit1). The
   gatea surface remembers which entrance was used. Ending and death texts name the letter. 079's
   remote gate unlock applies to every gate.
4. **Annex:** clusters spread over the regions; mapcheck with every module.
5. **Default on:** `--multizone` becomes the default, and the old 18x18 path stays as `--cbmap`.
   Check load time and fps on the larger map (about 3x the rooms).

### Status (2026-12-10)

All five phases are done.
- **Phase 3:**
  - every gate room has its own event;
  - `WorldState.EscapeGate` records the gate used, shown on the ending screen and in the Apache death text;
  - the MTF come in through the nearest Gate A-type entrance;
  - `World/GateSign.cs` re-letters the GATE A sign for C to H.
- **Phase 4 (user design 2026-12-10):**
  - Most annex SCPs stand alone, as a T off a straight hallway or turning a 3-way junction into a 4-way.
  - One cluster per zone type: exactly three SCPs of one object class (`AnnexModule.ObjectClass`, kept in step with the module's document and `tools/annex_assets/labels.py`).
  - Each region gets an extra branch point, filled with a junction room of its own zone.
  - Singles go to the zone's emptiest region first.
  - `--annex-mapcheck=40` on the multi-zone map: 0 problems, 0 spilled, about 1 in 12 regions with no annex room (the EZ has only four modules).
- **Phase 5:**
  - A save regenerates the map it was made on, using its MapW.
  - Load time: about 290 ms to generate and 2.3 s to build, against 0.3 s and 1.7 s for the classic map.
  - 60 fps on both.
