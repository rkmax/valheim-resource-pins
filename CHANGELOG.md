# Changelog

## 0.4.2 (2026-12-07)

- The dedicated server writes `<world>_explored.bin` only when `ExportExplored` is on (default off).

## 0.4.1 (2026-12-07)

- In-game text is in English, or in Spanish when the game language is Spanish.

## 0.4.0

- The map shows what you really saw. Ground you walk on is explored like always; ground you only see from a ship or a hilltop shows faint, and hills hide what is behind them. Turn it off with `Vision`.
- Players with the mod share the explored map live (`MapSync`). A dedicated server with the mod keeps it for who joins later, in `<world>_map.bin`.
- Chitin is in the default `Items`: Leviathans get a pin. A config still at the 0.3.2 default takes the new one.
- Works on Valheim 1.0.30: 0.3.2 can't read the game's location names there, so dungeon, camp and boss pins stop working.
- No pin sync protocol change: works with 0.3.x players and servers. They just don't get the shared map.

## 0.3.2

- Frostwood is out of the default `Items`: Deep North has too many trees. A config still at the 0.3.1 default takes the new one.
- Pins of an item that is not in your `Items` leave your map, also the ones other players or the server send. Nothing is marked gone, so players who still pin that item keep their pins.

## 0.3.1

- Deep North: new default items Ice, GoldOre, Frostwood, Lingonberry, KaleSeeds and Snowball, and new default places: the frozen ships and DN_hut01 (camps) and DN_Bossroom (boss). Deep North furniture (`morkhalla_*`, `PropFeast*`) is blocklisted.
- A list in your config file that still has the default of an older version (`Items`, `Blocklist`, `Camps`, `Bosses`) now takes the new default. Lists you edited keep their values.
- No sync protocol change: works with 0.3.0 players and servers.

## 0.3.0

Includes 0.2.1, which was never released on GitHub.

- **Breaking:** sync protocol 3. Every player and the server must update to share pins. Registry files are migrated on the first save and the old file is kept as `.v2.bak`; to go back to an older version, restore it.
- Large map: a filter panel on the left groups the filters by biome, and the minimap shows a legend. `FilterKey` (F) cycles the filter, Shift+F goes back; `FilterPanel` turns the list off.
- Dungeons and places use the names the game gives them. Places with no name are called after the creature they spawn, and creature spawners have their own `Spawners` list.
- Mod pins are no longer written to cartography tables.
- Pins are keyed by position. This fixes duplicate pins after server restarts and hand-deleted pins coming back; a deleted pin now hides that item around its spot.
- New default items: Tar, Fiddleheadfern, MushroomSmokePuff, QueenBee, SulfurStone, ProustitePowder, Vineberry. New default places: MorkBorg, three Mistlands camps and the Molten Core and Surtling Core stands. The `Blocklist` default no longer hides `dvergrprops_crate_ashlands`. Existing config files keep their values.
- `ResourcePins.ResourceApi.Query` returns the mod's pins near a point as JSON, for other mods.
- Dedicated server: writes the area explored on the cartography tables to `<world>_explored.bin`.

## 0.2.0

First release.

- Pins for resource nodes, removed when the resource is gone. X on picked berries while they regrow.
- Pins for dungeons, camps, boss altars and traders, with an X when looted.
- Messages in the top-left feed for new and removed pins.
- Share pins live with other players that have the mod.
- Optional server store: the mod on a dedicated server keeps the pins and sends them to who joins later.
