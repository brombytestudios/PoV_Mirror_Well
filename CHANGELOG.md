# Changelog

## 1.2.4 (2026-12-08)
- Path of Valheiman 7.5: PoV removed the classic tooltip style. The purple tooltip header of reflected rings is drawn on PoV's cards ("PoV 2.0") as in 1.2.3, and the false warning about the missing classic header at every start is gone.
- Otherwise the same as 1.2.3. Checked offline against PoV 7.5.0, 7.4.0 and 7.3.0, later also against 7.5.1. Live on our server since 2026-12-09 with PoV 7.5.1.
- The package no longer lists Path of Valheiman 6.0.16 as a dependency (Jötunn stays). PoV 6 is no longer supported.

## 1.2.3 (2026-12-08)
- Not published on its own; included in 1.2.4.
- Path of Valheiman 7.4: PoV draws the tooltip header in a new place, so the purple header and the word "Reflected" of reflected rings were missing. Both are back in both tooltip styles of PoV 7.4 ("PoV 2.0" and "PoV"); up to PoV 7.3.0 as before.
- Anything the well cannot hook is now also written to the log as a warning.
- Otherwise the same as 1.2.2.

## 1.2.2 (2026-12-06)
- Made for Path of Valheiman 7.2.1 (beta).
- Path of Valheiman 7.1 or newer: PoV's Looking-Glass anvil takes no reflected or mirrored items, no rings with a choice still waiting at the well and no items with a divine property, as the rare or as the unique item. Nothing is forged or consumed; the items stay in the anvil. If PoV Divine Orb (1.3.3) has already set this lock, the well leaves it to the Divine Orb.
- Checked with offline tests against PoV 7.0.2, 7.1.2 and 7.2.1 and loaded on a test server and client under 7.2.1; the lock is not tested in game yet.

## 1.2.1 (2026-12-05)
- Not published on its own; included in 1.2.2.
- Path of Valheiman 7.1 or newer: the well's own value protection also covers a legendary item that the Looking-Glass anvil made from a reflected ring. The ring's doubled and inverted values are kept; the properties taken over from the unique item stay as they are.

## 1.2.0 (2026-12-04)
- No longer needs PoV Divine Orb. The well brings its own ring checks and its own "Mirrored" lock (runes, Runic Anvil, enchanting, tooltip line). With PoV Divine Orb installed, both work together as before.
- Path of Valheiman 7 (beta, not tested yet): without PoV Divine Orb the well protects reflected values against PoV's recalculation on load itself.

## 1.1.1 (2026-12-04)
- Path of Valheiman 7: reflected rings register with PoV Divine Orb 1.3.1, so PoV's recalculation on load keeps their values.

## 1.1.0 (2026-12-03)
- New model. Price is now 25 Divine Azurite Dust (old configs are migrated). Window in SeneaL UI style. Fixed the ring text mapping.

## 1.0.0 (2026-12-03)
- First version.
