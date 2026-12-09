![PoV Mirror Well](https://cdn.hexium.gg/upload/3514/images/6108ee82ffc26a745d399dde.png)

# PoV Mirror Well

> **Unofficial sub mod** by Valheim_Senfdeckel. It is not part of Path of Valheiman and is not made, supported or endorsed by treextr or by the authors of the other mods it works with.

Unofficial add-on for **Path of Valheiman 7** (7.5.1): a buildable Mirror Well. Put in a full rare ring and pay 25 Divine Azurite Dust; the well shows two reflections of the ring and you keep one.

## Features

- Takes a rare ring with all six properties (3 prefixes, 3 suffixes; identified, not corrupted, not mirrored, not equipped).
- Each reflection: 1.5 % chance that all values are doubled; otherwise 2 to 3 of the 6 lines (2 to 4 of 7 with a divine line) are inverted (×−1) and the rest doubled. Never all inverted.
- You must keep one of the two. You can postpone the choice; the ring stays locked until you decide.
- The kept ring turns purple, is labelled "Reflected Ring" and counts as Mirrored: no runes, Runic Anvil or enchanting afterwards. Effect properties, procs and implicits stay unchanged.
- Since 1.2.2, Path of Valheiman 7.1 or newer: PoV's Looking-Glass anvil takes no reflected or mirrored item, no ring with a choice still waiting at the well and no item with a divine property, neither as the rare nor as the unique item. The anvil gets the reason as its error text, forges nothing and consumes nothing; the items stay in the anvil.
- The game saves right after paying and right after choosing.
- With SeneaL API installed, the window uses SeneaL's look.
- Build with the Hammer (Crafting), near a Galdr table: 12 Black Marble, 8 Crystal, 4 Silver. Own model: stone basin, silver bands, floating amethyst.

## Installation

Install with a mod manager (for example Gale), or put the DLL into `BepInEx/plugins/Valheim_Senfdeckel-PoV_Mirror_Well/`.

**Install on the server and on every player, same version.** Jötunn checks on connect that everyone has the mod, but it compares only the first two numbers of the version: it does not notice 1.2.2 next to 1.2.4. Update the server and every player yourself: under PoV 7.4 or newer a game still on 1.2.2 or older shows no purple tooltip header, and one on 1.2.0 has no Looking-Glass lock.

Works on its own. **Optional: PoV Divine Orb** (1.2.0 or newer, the author's own mod). If it is installed too, a ring's divine line counts as a seventh line and is doubled or inverted with the others (2 to 4 of 7 lines inverted), and the Divine Orb also refuses Mirrored rings. A lock that PoV Divine Orb has already set is left to it (from its 1.3.3 on this includes the Looking-Glass lock); the well sets the others itself.

## Configuration

`BepInEx/config/senfdeckel.povmirrorwell.cfg` (the descriptions in the file are in German for now). Cost, Rolls and Piece come from the server (Jötunn, admin only); Look and Model are local to each player:

| Section | Setting | Default |
|---|---|---|
| Cost | Item, Amount | PT_DivineAzuriteDust, 25 |
| Rolls | All doubled chance | 0.015 |
| Rolls | Inverted min / max (6 lines) / max (7 lines) | 2 / 3 / 4 |
| Rolls | Doubled factor / Inverted factor | 2 / −1 |
| Piece | Requirements | BlackMarble:12,Crystal:8,Silver:4 |
| Piece | Crafting station | piece_magetable |
| Look | Purple, Purple light | colours of reflected rings |
| Model | Normal maps | true |

## Compatibility

- Requires Path of Valheiman 7 and Jötunn. Optional: SeneaL API, PoV Divine Orb. PoV 7 is not on Hexium yet, so this package lists only Jötunn: install PoV 7 yourself. **PoV 6 is no longer supported;** older versions listed PoV 6.0.16 as a dependency.
- **Path of Valheiman 7.5.1: use 1.2.4.** Live on our server since 2026-12-09 (our Version 3.0.0), on the server and on every player, together with PoV Divine Orb 1.3.5.
  - Server run without players: 77 plugins loaded, 0 failed. Free test by one player, about 17 minutes: the client loaded 101 plugins, 0 failed, with no error line of this mod. Its log shows the well active, the purple tooltip header (on PoV's cards) switched on, and the locks and value protection handed over to PoV Divine Orb.
  - Offline: all test runs pass against the PoV 7.5.1 file, with the same counts as under 7.5.0 (alone and together with PoV Divine Orb 1.3.5); they also pass against 7.4.0 and 7.3.0.
  - Read from the code of PoV 7.5.0 and checked offline with the items of a character copy: reflected rings from older PoV versions keep their values, and a choice still waiting at the well stays valid.
  - **Not tested in game under 7.5.1:** reflecting a ring, the purple header, the locks and the value protection.
- **PoV 7.4 and newer:** use 1.2.4 or newer. With 1.2.2 the purple tooltip header and the word "Reflected" of reflected rings are missing there.
- PoV 7 recalculates item values when a character is loaded for the first time, and again after a PoV update with a new loot table. Since 1.2.0 the well protects the doubled and inverted values of reflected rings by itself, without PoV Divine Orb; since 1.2.1 also on a legendary item that the Looking-Glass anvil made from a reflected ring.
- Install the mod on the server and on every player **before the first load under PoV 7**, and keep it installed across PoV updates, or reflected rings lose their values.
- With PoV Divine Orb installed, the well hands the value protection over to it. Under PoV 7.1 or newer use PoV Divine Orb 1.3.3 or newer for that; 1.3.1 does not protect properties added by the Looking-Glass anvil.
- **Earlier checks of 1.2.2:** automated offline tests against the PoV 7.0.2, 7.1.2 and 7.2.1 files (value protection and Looking-Glass lock, alone and together with PoV Divine Orb 1.3.3), and it loads without errors on a local test server and a test client under PoV 7.2.1 together with PoV Divine Orb 1.3.3. **Not tested in game:** the Looking-Glass lock, the well's own locks and value protection without PoV Divine Orb, and reflecting a ring under PoV 7.2.1 or 7.3.0. Version 1.2.2 ran on our server from 2026-12-07 to 2026-12-09, first with PoV 7.2.1 and from that evening with PoV 7.3.0; the offline binding tests also pass against the PoV 7.3.0 file. Version 1.1.1 was tested in game under PoV 7.0.2.
- The mod does not check PoV's version number. If a PoV version lacks something the mod needs, it writes that to the log and leaves that part out (lock, value protection or, at worst, reflecting: the well can then be built but does not open).
- Rings, wells and settings from 1.1.x and older 1.2.x versions stay valid, including a choice still waiting at the well.
- **Do not remove the mod while wells are built.** They become invisible.

## Credits

- [Path of Valheiman](https://valheim.hexium.gg/mods/treextr/PathOfValheiman) by treextr. This is an **unofficial add-on**, not affiliated with or endorsed by treextr. It ships no Path of Valheiman code or graphics and hooks into PoV at runtime.
- Icons and models are original work, rendered with the author's own tools.

## Source in this repository

- `src-1.2.4`: the current line (1.2.4) that this page describes, built for Path of Valheiman 7.5.1. Build it with `Build-PoVMirrorWell-1.2.4.ps1`.
- `src-pov721`: the earlier line (1.2.2) for Path of Valheiman 7.2.1 and 7.3.0.

## Download

Releases are on Hexium: https://valheim.hexium.gg/mods/Valheim_Senfdeckel/PoV_Mirror_Well

## Building

C# 5, compiled with `csc` from .NET Framework 4 by the `Build-*.ps1` script in this repository. The script expects a
local Valheim dedicated server with BepInEx (and Path of Valheiman where needed) in a `server` folder next to the
`Tools` folder this project came from; adjust the paths to build elsewhere. Offline tests, where present, are in `test/`.

The model code uses the mesh kit from [PoV_Recycler](https://github.com/brombytestudios/PoV_Recycler) (`model/src`); the build script looks for it in `Tools\PoVRecycler\model\src`.

## License

All rights reserved. The source is published for reading and reference; no permission is granted to copy, modify or
redistribute it. See `LICENSE`.
