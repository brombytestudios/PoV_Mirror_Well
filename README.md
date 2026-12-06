![PoV Mirror Well](https://cdn.hexium.gg/upload/3514/images/6108ee82ffc26a745d399dde.png)

# PoV Mirror Well

> **Unofficial sub mod** by Valheim_Senfdeckel. It is not part of Path of Valheiman and is not made, supported or endorsed by treextr or by the authors of the other mods it works with.

Unofficial add-on for **Path of Valheiman 6.0.16**, also runs with **7.0.2 (beta)**: a buildable Mirror Well. Put in a full rare ring and pay 25 Divine Azurite Dust; the well shows two reflections of the ring and you keep one.

## Features

- Takes a rare ring with all six properties (3 prefixes, 3 suffixes; identified, not corrupted, not mirrored, not equipped).
- Each reflection: 1.5 % chance that all values are doubled; otherwise 2 to 3 of the 6 lines (2 to 4 of 7 with a divine line) are inverted (×−1) and the rest doubled. Never all inverted.
- You must keep one of the two. You can postpone the choice; the ring stays locked until you decide.
- The kept ring turns purple, is labelled "Reflected Ring" and counts as Mirrored: no runes, Runic Anvil or enchanting afterwards. Effect properties, procs and implicits stay unchanged.
- The game saves right after paying and right after choosing.
- With SeneaL API installed, the window uses SeneaL's look.
- Build with the Hammer (Crafting), near a Galdr table: 12 Black Marble, 8 Crystal, 4 Silver. Own model: stone basin, silver bands, floating amethyst.

## Installation

Install with a mod manager (for example Gale), or put the DLL into `BepInEx/plugins/Valheim_Senfdeckel-PoV_Mirror_Well/`.

**Install on the server and on every player, same version.** Jötunn checks this when you connect.

Works on its own. **Optional: PoV Divine Orb** (1.2.0 or newer, the author's own mod). If it is installed too, a ring's divine line counts as a seventh line and is doubled or inverted with the others (2 to 4 of 7 lines inverted), and the Divine Orb also refuses Mirrored rings.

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

- Requires Path of Valheiman 6.0.16 and Jötunn. Optional: SeneaL API, PoV Divine Orb.
- **Path of Valheiman 7.0.2 (beta): tested in game with version 1.1.1.** PoV 7 is not on Hexium yet, so the dependency still points to 6.0.16; if you play the beta, install PoV 7 yourself.
  - PoV 7 recalculates item values when a character is loaded for the first time. Since 1.2.0 the well protects the doubled and inverted values of reflected rings by itself, without PoV Divine Orb. This own protection is not tested in game yet.
  - Install the mod on the server and on every player **before the first load under PoV 7**, or reflected rings lose their values.
- Rings, wells and settings from 1.1.x stay valid, including a choice still waiting at the well.
- **Do not remove the mod while wells are built.** They become invisible.

## Credits

- [Path of Valheiman](https://valheim.hexium.gg/mods/treextr/PathOfValheiman) by treextr. This is an **unofficial add-on**, not affiliated with or endorsed by treextr. It ships no Path of Valheiman code or graphics and hooks into PoV at runtime.
- Icons and models are original work, rendered with the author's own tools.

## Source in this repository

- `src`: the released line that this page describes.
- `src-pov721`: the development line for Path of Valheiman 7.2.1, not released yet. Build it with `Build-PoVMirrorWell-pov721.ps1`.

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
