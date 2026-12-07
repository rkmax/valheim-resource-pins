using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ResourcePins;

[BepInPlugin(Guid, Name, Version)]
public class Plugin : BaseUnityPlugin
{
    public const string Guid = "rkmax.resourcepins";
    public const string Name = "ResourcePins";
    public const string Version = "0.4.2";

    internal static ManualLogSource Log;

    internal static ConfigEntry<bool> Enabled;
    internal static ConfigEntry<string> Items;
    internal static ConfigEntry<string> Blocklist;
    internal static ConfigEntry<float> ScanRadius;
    internal static ConfigEntry<float> ScanInterval;
    internal static ConfigEntry<float> MergeRadius;
    internal static ConfigEntry<Minimap.PinType> PinIcon;
    internal static ConfigEntry<Minimap.PinType> PlaceIcon;
    internal static ConfigEntry<string> Dungeons;
    internal static ConfigEntry<string> Camps;
    internal static ConfigEntry<string> Spawners;
    internal static ConfigEntry<string> Bosses;
    internal static ConfigEntry<string> Traders;
    internal static ConfigEntry<string> LootStands;
    internal static ConfigEntry<bool> NotifyAdded;
    internal static ConfigEntry<bool> NotifyRemoved;
    internal static ConfigEntry<bool> NotifyRegrow;
    internal static ConfigEntry<bool> NotifyPlaces;
    internal static ConfigEntry<bool> LogEvents;
    internal static ConfigEntry<bool> Sync;
    internal static ConfigEntry<bool> ExportExplored;
    internal static ConfigEntry<KeyboardShortcut> FilterKey;
    internal static ConfigEntry<bool> FilterPanel;
    internal static ConfigEntry<bool> Vision;
    internal static ConfigEntry<bool> MapSync;
    internal static ConfigEntry<float> VisionInterval;
    internal static ConfigEntry<float> VisionMinRange;
    internal static ConfigEntry<float> VisionMaxRange;
    internal static ConfigEntry<int> WalkedRadius;

    private void Awake()
    {
        Log = Logger;
        Enabled = Config.Bind("General", "Enabled", true, "Pins resource nodes around you on the map.");
        Items = Config.Bind("General", "Items",
            "CopperOre,TinOre,IronScrap,SilverOre,Obsidian,BlackMarble,Softtissue,FlametalOreNew,Raspberry,Blueberries," +
            "Cloudberry,Mushroom,MushroomYellow,DragonEgg,Sap,Tar,Fiddleheadfern,MushroomSmokePuff,QueenBee,SulfurStone," +
            "ProustitePowder,Vineberry,Ice,GoldOre,Lingonberry,KaleSeeds,Snowball,Chitin",
            "Item prefab names (case-sensitive) whose nodes get a pin. Unknown names are logged and ignored.");
        Blocklist = Config.Bind("General", "Blocklist", "dvergrprops_pickaxe,dvergrprops_crate,dvergrprops_lantern,dvergrtown_*,prop_*,*trashpile*,barrell*,morgenhole*,morkhalla_*,PropFeast*",
            "Prefab names that never get a pin, comma-separated; * matches anything, case-insensitive.");

        ScanRadius = Config.Bind("Scan", "ScanRadius", 40f,
            new ConfigDescription("Nodes within this many metres of you get pinned; pins this close are checked for removal.",
                new AcceptableValueRange<float>(10f, 120f)));
        ScanInterval = Config.Bind("Scan", "ScanInterval", 2f,
            new ConfigDescription("Seconds between scans.", new AcceptableValueRange<float>(0.5f, 30f)));
        MergeRadius = Config.Bind("Pins", "MergeRadius", 12f,
            new ConfigDescription("A node of the same item this close to an existing pin joins it instead of adding one.",
                new AcceptableValueRange<float>(0f, 50f)));
        PinIcon = Config.Bind("Pins", "PinIcon", Minimap.PinType.Icon3, "Map icon of the mod's pins.");
        PlaceIcon = Config.Bind("Pins", "PlaceIcon", Minimap.PinType.Icon1,
            "Map icon of place pins: Icon0, Icon1, Icon2 or Icon4, different from PinIcon (otherwise Icon1, or Icon0 if PinIcon is Icon1).");

        const string places = "Location prefab names (case-sensitive, comma-separated) that get a place pin. Unknown names are logged and ignored.";
        Dungeons = Config.Bind("Places", "Dungeons",
            "Crypt2,Crypt3,Crypt4,SunkenCrypt4,HalfBurried_ForestCrypt,TrollCave02,MountainCave02,BearCave," +
            "Mistlands_DvergrTownEntrance1,Mistlands_DvergrTownEntrance2,Mistlands_DvergrBossEntrance1,MorgenHole1,MorgenHole2," +
            "MorgenHole3,TheHole01,TheDarkestHole,Hildir_crypt,Hildir_cave,Hildir_plainsfortress,CharredFortress,MorkBorg",
            places + " Their loot chests are the ones in the interior.");
        Camps = Config.Bind("Places", "Camps",
            "GoblinCamp2,GoblinCamp2_1,Greydwarf_camp1,LumberCamp,Mistlands_Harbour1,Mistlands_Excavation1,Mistlands_Excavation2," +
            "Mistlands_Excavation3,Mistlands_Lighthouse1_new,Mistlands_RockSpire1,Mistlands_GuardTower1_ruined_new,Mistlands_GuardTower3_ruined_new," +
            "FrozenShip01_DN,FrozenShip02_DN,FrozenShip03_DN,DN_hut01",
            places + " Their loot chests are the ones within the location's radius.");
        Spawners = Config.Bind("Places", "Spawners", "FireHole",
            places + " Creature spawners with no interior and no loot, named after what they spawn. " +
            "A location listed here and in another list counts as a spawner.");
        Bosses = Config.Bind("Places", "Bosses", "Eikthyrnir,GDKing,Bonemass,Dragonqueen,GoblinKing,FaderLocation,DN_Bossroom", places);
        Traders = Config.Bind("Places", "Traders", "Vendor_BlackForest,Hildir_camp,BogWitch_Camp", places);
        LootStands = Config.Bind("Places", "LootStands", "Pickable_BlackCoreStand,Pickable_MoltenCoreStand,Pickable_SurtlingCoreStand",
            "Pickable prefab names (case-sensitive, comma-separated) that count as a place's loot like its chests: " +
            "the place gets the X once they are picked too. Unknown names are logged and ignored.");

        // Lists still at a default an older version shipped take the new default; lists a player edited keep theirs.
        UpgradeDefault(Items,
            "CopperOre,TinOre,IronScrap,SilverOre,Obsidian,BlackMarble,Softtissue,FlametalOreNew,Raspberry,Blueberries," +
            "Cloudberry,Mushroom,MushroomYellow,DragonEgg,Sap",
            "CopperOre,TinOre,IronScrap,SilverOre,Obsidian,BlackMarble,Softtissue,FlametalOreNew,Raspberry,Blueberries," +
            "Cloudberry,Mushroom,MushroomYellow,DragonEgg,Sap,Tar,Fiddleheadfern,MushroomSmokePuff,QueenBee,SulfurStone," +
            "ProustitePowder,Vineberry",
            "CopperOre,TinOre,IronScrap,SilverOre,Obsidian,BlackMarble,Softtissue,FlametalOreNew,Raspberry,Blueberries," +
            "Cloudberry,Mushroom,MushroomYellow,DragonEgg,Sap,Tar,Fiddleheadfern,MushroomSmokePuff,QueenBee,SulfurStone," +
            "ProustitePowder,Vineberry,Ice,GoldOre,Frostwood,Lingonberry,KaleSeeds,Snowball",
            "CopperOre,TinOre,IronScrap,SilverOre,Obsidian,BlackMarble,Softtissue,FlametalOreNew,Raspberry,Blueberries," +
            "Cloudberry,Mushroom,MushroomYellow,DragonEgg,Sap,Tar,Fiddleheadfern,MushroomSmokePuff,QueenBee,SulfurStone," +
            "ProustitePowder,Vineberry,Ice,GoldOre,Lingonberry,KaleSeeds,Snowball");
        UpgradeDefault(Blocklist,
            "dvergr*,prop_*,*trashpile*,barrell*,morgenhole*",
            "dvergrprops_pickaxe,dvergrprops_crate,dvergrprops_lantern,dvergrtown_*,prop_*,*trashpile*,barrell*,morgenhole*");
        UpgradeDefault(Camps,
            "GoblinCamp2,GoblinCamp2_1,Greydwarf_camp1,LumberCamp,Mistlands_Harbour1,Mistlands_Excavation1,Mistlands_Excavation2," +
            "Mistlands_Excavation3,Mistlands_Lighthouse1_new",
            "GoblinCamp2,GoblinCamp2_1,Greydwarf_camp1,LumberCamp,Mistlands_Harbour1,Mistlands_Excavation1,Mistlands_Excavation2," +
            "Mistlands_Excavation3,Mistlands_Lighthouse1_new,Mistlands_RockSpire1,Mistlands_GuardTower1_ruined_new,Mistlands_GuardTower3_ruined_new");
        UpgradeDefault(Bosses, "Eikthyrnir,GDKing,Bonemass,Dragonqueen,GoblinKing,FaderLocation");

        NotifyAdded = Config.Bind("Notices", "Added", true, "Shows a top-left message when a resource gets a pin.");
        NotifyRemoved = Config.Bind("Notices", "Removed", true, "Shows a top-left message when a pin goes away because its resource is gone.");
        NotifyRegrow = Config.Bind("Notices", "Regrow", false,
            "Shows a top-left message when a regrowing resource is picked (its pin gets the X) or ready again.");
        NotifyPlaces = Config.Bind("Notices", "Places", true,
            "Shows a top-left message when a place gets a pin and when all its loot is taken (its pin gets the X).");

        FilterKey = Config.Bind("Map", "FilterKey", new KeyboardShortcut(KeyCode.F),
            "Key that cycles the large map between all pins, only places and only one item (one press each); with Shift it goes back. " +
            "Only hides the mod's pins on screen, nothing is deleted. Your own pins always show.");
        FilterPanel = Config.Bind("Map", "FilterPanel", true,
            "Shows a list of the filters on the left of the large map: click one to show only those pins.");
        Vision = Config.Bind("Map", "Vision", true,
            "The map shows what you really saw: ground you walk on is explored as usual, ground you only see from afar " +
            "(from a ship, a hilltop) shows faint, like a teammate's map from the cartography table, and hills hide what is behind them. " +
            "Off, the game explores a circle around you as usual.");
        MapSync = Config.Bind("Map", "MapSync", true,
            "Shares the explored map live with other players who have the mod: what anyone walked is walked for all, what anyone saw " +
            "is seen for all. Separate from pin sharing ([Sync]). If the dedicated server has the mod, it also keeps the map for whoever joins later.");
        VisionInterval = Config.Bind("Map", "VisionInterval", 0.5f,
            new ConfigDescription("Seconds between looks at what the camera sees.", new AcceptableValueRange<float>(0.1f, 5f)));
        VisionMinRange = Config.Bind("Map", "VisionMinRange", 60f,
            new ConfigDescription("Metres you always see, even in the thickest fog.", new AcceptableValueRange<float>(12f, 500f)));
        VisionMaxRange = Config.Bind("Map", "VisionMaxRange", 1000f,
            new ConfigDescription("Metres you see at most, on a clear day.", new AcceptableValueRange<float>(100f, 3000f)));
        WalkedRadius = Config.Bind("Map", "WalkedRadius", 1,
            new ConfigDescription("Map pixels (12 m each) around you that get explored while you walk: 1 is the pixel you stand on and the 8 around it.",
                new AcceptableValueRange<int>(0, 8)));

        Sync = Config.Bind("Sync", "Enabled", true,
            "Shares the mod's pins live with other players who have the mod: new pins, pins whose resource is gone and the X. " +
            "Pins you delete by hand stay deleted only for you. Works on a vanilla server. If the dedicated server has the mod, " +
            "it also keeps every player's pins for whoever joins later.");

        ExportExplored = Config.Bind("Sync", "ExportExplored", false,
            "Dedicated server: write the area explored on cartography tables to BepInEx/ResourcePins/<world>_explored.bin, for tools outside the game.");

        LogEvents = Config.Bind("Debug", "Log", false,
            "Writes the resource index and every pin add, merge, removal and X change to BepInEx/ResourcePins/log.csv.");

        Items.SettingChanged += (_, _) => ResourceIndex.Reset();
        Blocklist.SettingChanged += (_, _) => ResourceIndex.Reset();
        Dungeons.SettingChanged += (_, _) => PlaceIndex.Reset();
        Camps.SettingChanged += (_, _) => PlaceIndex.Reset();
        Spawners.SettingChanged += (_, _) => PlaceIndex.Reset();
        Bosses.SettingChanged += (_, _) => PlaceIndex.Reset();
        Traders.SettingChanged += (_, _) => PlaceIndex.Reset();
        LootStands.SettingChanged += (_, _) => PlaceIndex.Reset();
        PlaceIcon.SettingChanged += (_, _) => PlaceIndex.Reset();
        PinIcon.SettingChanged += (_, _) => PlaceIndex.Reset();
        MapSync.SettingChanged += (_, _) => ResourcePins.MapSync.OnSettingChanged();

        new Harmony(Guid).PatchAll();
    }

    private void Update()
    {
        Tracker.Tick();
        MapFilter.Tick();
        ServerStore.Tick();
        ResourcePins.MapSync.Tick();
        PinSync.Flush();
    }

    private static void UpgradeDefault(ConfigEntry<string> entry, params string[] oldDefaults)
    {
        if (System.Array.IndexOf(oldDefaults, entry.Value) < 0)
            return;
        entry.Value = (string)entry.DefaultValue;
        Log.LogInfo($"{entry.Definition.Key}: updated to the new default list.");
    }
}
