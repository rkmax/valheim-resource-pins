# ResourcePins

Pins resources on your map while you explore: ore, Black Marble, giant remains, berries, mushrooms, dragon eggs and more. It also pins dungeons, camps, boss altars and traders, and crosses out (**X**) a dungeon or camp once its loot is taken. It never touches the pins you add yourself.

**Nothing to install on the server.** Each player installs it in their game. The server is optional, only to share pins between players who are not online at the same time (see [Sharing](#sharing)).

## Install

You need [BepInExPack Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/). If you already play with mods from r2modman or Thunderstore Mod Manager you have it.

Download `ResourcePins-<version>.zip` from [Releases](../../releases), then:

- **r2modman / Thunderstore Mod Manager:** Settings > Import local mod, pick the zip.
- **Manual:** copy `plugins/ResourcePins.dll` from the zip into `BepInEx/plugins` of your Valheim folder.

## What it does

- Every 2 s it checks the nodes 40 m around you and adds a pin named after the item (Copper ore, Raspberries, etc).
- Nodes of the same item within 12 m of a pin join that pin instead of adding another one. The distance is always to the first node of the pin, so a long vein doesn't turn into one huge pin.
- When you come back near a pin and all its nodes are gone (mined out, picked for good), the pin is removed.
- A berry pin gets the **X** while all the bushes are picked and regrowing, and the X goes away when they are ready again, even if you are far. If you toggle the X yourself, the mod leaves it alone until the next pick or regrow.
- If you delete one of its pins, the mod stops pinning that item around the pin's spot.
- New and removed pins show in the game's message feed (top left) with the item's icon, grouped per scan ("Pin: Copper ore x3"; in Spanish: "Marcador: Mineral de cobre x3"). Pins you already had when you log in are not announced.

### Places

- A place is pinned once you are in its zone or the next one (zones are 64 m), with its own icon (`PlaceIcon`). The pin has the name the game shows when you enter (Burial Chambers, Troll Cave, etc), or the category when the game has no name for it (Camp, Boss altar, Trader).
- A dungeon or camp gets the **X** when every loot chest the game filled is empty and every loot stand (`LootStands`, by default the Black Core stands in infested mines) is picked. For a dungeon the chests are the ones inside; for a camp the ones in the location's area. The X can show up without going in, as long as you are close enough for the game to send you the chests. Toggling the X by hand works like for berries.
- Place pins stay on the map, looting a place never removes it. If you delete one it never comes back.
- No place pin is added when there is another pin not made by the mod within 5 m (your own marker, a Vegvisir boss pin, a teammate's pin).
- "Pin: Burial Chambers" when a place gets pinned and "Burial Chambers: looted" when it gets the X, in the same message feed.

### Map filter

With the big map open, press `F` to show only places, or only one item (Copper ore, Raspberries...), and press again to go on; `Shift+F` goes back. The list on the left shows every filter with its pin count, grouped by places and by biome; click one to pick it. The minimap follows the same filter. It only hides pins on screen, and it resets when you load a world.

### Exploring

The map shows what you really saw, not a circle around you:

- Ground you walk on gets explored like always, a strip about 36 m wide (`WalkedRadius`). On a ship, swimming or going through a portal it doesn't count.
- Ground you only see, from a ship along a coast or from a hilltop, shows faint, the same style as what a teammate shared at a cartography table. Hills hide what is behind them, and fog makes you see less (from `VisionMinRange` to `VisionMaxRange`). Trees and buildings don't hide anything.
- Hovering faint ground on the large map shows no biome name. Walk there and it becomes normal explored ground with its name.
- What you explored before installing the mod stays explored.
- The game's button to hide shared map data also hides the faint ground.

Turn it off with `Vision` and the game explores as usual. Inside dungeons and caves you see nothing new, and with the no-map world modifier the mod leaves the map alone.

Players with the mod share the map live: what anyone walked is walked for all, what anyone saw is seen for all (`MapSync`, see [Sharing](#sharing)).

If something that is not a resource gets a pin, add its name to `Blocklist`. With `Log = true` every pin change goes to `BepInEx/ResourcePins/log.csv`.

## Configuration

File: `BepInEx/config/rkmax.resourcepins.cfg`. Default value in parentheses.

### General

- `Enabled` (true): adds and updates pins.
- `Items`: item prefab names to pin (case-sensitive). Unknown names go to the log and are ignored. `Sap` pins the ancient roots for the Sap Extractor. A list still at the default of an older version gets the new default when you update; a list you edited stays as it is, so add new names by hand. Taking an item out removes its pins from your map.
- `Blocklist` (`dvergrprops_pickaxe,dvergrprops_crate,dvergrprops_lantern,dvergrtown_*,prop_*,*trashpile*,barrell*,morgenhole*,morkhalla_*,PropFeast*`): prefab names that never get a pin, `*` matches anything.

### Scan

- `ScanRadius` (40): meters around you that are scanned and checked for removals.
- `ScanInterval` (2): seconds between scans.

### Pins

- `MergeRadius` (12): meters where a node joins an existing pin.
- `PinIcon` (Icon3): map icon for resource pins.
- `PlaceIcon` (Icon1): map icon for place pins. Icon0, Icon1, Icon2 or Icon4, and not the same as `PinIcon`. Otherwise it uses Icon1 (Icon0 if `PinIcon` is Icon1) and logs a warning.

### Places

Location prefab names (exact, case-sensitive) for each kind of place.

- `Dungeons`: loot chests are the ones inside, or the ones in the location's area for the ones without interior (CharredFortress, HalfBurried_ForestCrypt, Hildir_plainsfortress).
- `Camps`: loot chests are the ones in the location's area. A camp the game gives no name is called after the creature it spawns most ("Dvergr camp").
- `Spawners`: creature spawners with no interior and no loot, called after the creature ("Surtling spawner"), no X. A location listed here and in another list counts as a spawner.
- `Bosses`: boss altars, no X.
- `Traders`: traders, no X.
- `LootStands` (`Pickable_BlackCoreStand`): pickable prefab names that count as loot of a place like its chests, searched where the chests are. The place gets the X once they are picked too. Infested mines have no chests, so without this their pin never gets the X.

### Notices

Messages in the top-left feed.

- `Added` (true): with the item's icon when a resource gets a pin.
- `Removed` (true): when a pin is removed because the resource is gone.
- `Regrow` (false): when a regrowing resource is picked or ready again.
- `Places` (true): when a place gets a pin and when it's looted.

### Map

- `FilterKey` (F): key that cycles the large map filter; with Shift it goes back. See [Map filter](#map-filter).
- `FilterPanel` (true): shows the list of filters on the left of the large map.
- `Vision` (true): explores only what you walk on and shows faint what you see. See [Exploring](#exploring).
- `MapSync` (true): shares the explored map with other players that have the mod. Separate from pin sharing.
- `VisionInterval` (0.5): seconds between looks at what the camera sees.
- `VisionMinRange` (60): meters you always see, even in thick fog.
- `VisionMaxRange` (1000): meters you see at most, on a clear day.
- `WalkedRadius` (1): map pixels (12 m each) around you explored while you walk. 1 is the one you stand on and the 8 around it.

### Sync

- `Enabled` (true): shares the mod's pins live with other players that have the mod. See [Sharing](#sharing).
- `ExportExplored` (false): dedicated server only. Writes the area explored on cartography tables to `BepInEx/ResourcePins/<world>_explored.bin`, for tools outside the game.

### Debug

- `Log` (false): writes the index and pin changes to the log.

<details>
<summary>Default lists</summary>

- `Items`: `CopperOre, TinOre, IronScrap, SilverOre, Obsidian, BlackMarble, Softtissue, FlametalOreNew, Raspberry, Blueberries, Cloudberry, Mushroom, MushroomYellow, DragonEgg, Sap, Tar, Fiddleheadfern, MushroomSmokePuff, QueenBee, SulfurStone, ProustitePowder, Vineberry, Ice, GoldOre, Lingonberry, KaleSeeds, Snowball, Chitin`
- `Dungeons`: `Crypt2, Crypt3, Crypt4, SunkenCrypt4, HalfBurried_ForestCrypt, TrollCave02, MountainCave02, BearCave, Mistlands_DvergrTownEntrance1, Mistlands_DvergrTownEntrance2, Mistlands_DvergrBossEntrance1, MorgenHole1, MorgenHole2, MorgenHole3, TheHole01, TheDarkestHole, Hildir_crypt, Hildir_cave, Hildir_plainsfortress, CharredFortress, MorkBorg`
- `Camps`: `GoblinCamp2, GoblinCamp2_1, Greydwarf_camp1, LumberCamp, Mistlands_Harbour1, Mistlands_Excavation1, Mistlands_Excavation2, Mistlands_Excavation3, Mistlands_Lighthouse1_new, Mistlands_RockSpire1, Mistlands_GuardTower1_ruined_new, Mistlands_GuardTower3_ruined_new, FrozenShip01_DN, FrozenShip02_DN, FrozenShip03_DN, DN_hut01`
- `Spawners`: `FireHole`
- `Bosses`: `Eikthyrnir, GDKing, Bonemass, Dragonqueen, GoblinKing, FaderLocation, DN_Bossroom`
- `Traders`: `Vendor_BlackForest, Hildir_camp, BogWitch_Camp`

</details>

## Limits

- It only sees what your game has loaded, so a node gets a pin once you have been near it.
- Pins are saved in your character file like any other pin. The mod keeps its own list per world and character in `BepInEx/ResourcePins/<world>_<character>.json`.
- A dungeon's chests only exist after some player was close enough for the game to build the interior. Before that the mod knows no chest and the pin has no X.
- If the game crashes before saving, pins added since the last save are lost. They come back when you pass by again.

## Sharing

Players that have the mod share its pins live: a pin someone adds shows on your map, a pin someone mines out goes away, and the X follows picked berries and looted places. This works on any server, nothing to install there: the server just pass the messages, and players without the mod never see them. When you join, you and every player already online with the mod swap everything you know, also what you found playing alone.

The only case where the server helps is when you play in groups that are not online at the same time (two players today, other two tomorrow). Without the mod on the server, pins only travel between players online together. With the mod also on a dedicated server, the server keeps every player's pins in `BepInEx/ResourcePins/<world>_server.json`, saved with the world, and sends them to whoever joins. The server needs BepInEx and the same `ResourcePins.dll` in `BepInEx/plugins`, nothing else.

A pin you delete by hand stays deleted only for you. Turn sharing off with `Enabled` under `[Sync]`.

The explored map is shared the same way (`MapSync` under `[Map]`): when you join you send your map and get back the map of one player already online, or of the server if it has the mod, and then everyone sends what they walk and see. A dedicated server with the mod keeps everyone's map in `BepInEx/ResourcePins/<world>_map.bin`, saved with the world.

The cartography table shares the mod's pins like any other pin, X included.

A dedicated server with the mod and `ExportExplored` on (under `[Sync]`, off by default) also writes what the cartography tables have explored to `BepInEx/ResourcePins/<world>_explored.bin` when it saves the world, only the explored area, no pins. It's for tools outside the game, like a web map; the format is described in `src/ResourcePins/ExploredMask.cs`.

## For mod authors

`ResourcePins.ResourceApi.Query(float x, float z, float radius, string filter)` returns the mod's pins within `radius` meters of x, z, nearest first, as JSON: `{"pins":[{"prefab","name","kind":"resource"|"place","x","z","count","readyIn","looted"}]}`, or `{"error":"..."}` when no world is loaded. `filter` (null or empty for all) is a case-insensitive part of the prefab or the shown name. `count` is the nodes under the pin (1 for a place). `readyIn` is the seconds until a bush is ready, only while the pin shows the X, else null. `looted` is for places whose chests are known, else null. It uses only plain types so it can be called by reflection, from the main thread.

## Build

```sh
dotnet build src/ResourcePins -c Release -p:Deploy=true   # close the game first
dotnet test tests/ResourcePins.Tests
./scripts/package.sh                                       # release zip in dist/
```

Valheim installed somewhere else: add `-p:ValheimDir=<path to Valheim>`. `scripts/package.sh` needs bash (Linux, macOS or WSL).

## More mods

Part of [NO fun mods](https://rkmax.github.io/valheim-no-fun-mods/), the index of my Valheim mods: each one removes something the game makes you suffer.

## Credits

Inspired by [Carturs Map Pins](https://thunderstore.io/c/valheim/p/Cartur/Carturs_Map_Pins/) by Cartur (pins for dungeons, camps and chests) and [OneMapToRuleThemAll](https://thunderstore.io/c/valheim/p/DrummerCraig/OneMapToRuleThemAll/) by DrummerCraig (a map shared between players). The code is new; none of it comes from those mods.

## License

[MIT](LICENSE)
