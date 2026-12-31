using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;

namespace SupplyBarrels
{
    internal enum PieceKind
    {
        Barrel,
        PotionShelf,
        MaterialStack,
        BanquetTable,
        WaterBarrel,
        WoodHolder,
        WeaponRack,
        ArrowQuiver,
        IngotPallet,
        EggCrate,
        SupplyBarrel,
    }

    internal sealed class BarrelDef
    {
        public string Prefab;
        public string DisplayName;
        public string Item;
        public int ItemAmount;
        public bool FromValharvest;
        public PieceKind Kind;
        public bool IsPotionShelf => Kind == PieceKind.PotionShelf;
        public bool IsMaterialStack => Kind == PieceKind.MaterialStack;
        public bool IsBanquetTable => Kind == PieceKind.BanquetTable;
        public bool IsWaterBarrel => Kind == PieceKind.WaterBarrel;
        public bool IsWoodHolder => Kind == PieceKind.WoodHolder;
        public bool IsWeaponRack => Kind == PieceKind.WeaponRack;
        public bool IsArrowQuiver => Kind == PieceKind.ArrowQuiver;
        public bool IsIngotPallet => Kind == PieceKind.IngotPallet;
        public bool IsEggCrate => Kind == PieceKind.EggCrate;
        public bool IsSupplyBarrel => Kind == PieceKind.SupplyBarrel;
        public bool HasCustomGrid => Kind != PieceKind.Barrel && Kind != PieceKind.WaterBarrel && Kind != PieceKind.SupplyBarrel;
        public bool SkipLegacySizeMigration => HasCustomGrid;
        public int DefaultColumns;
        public int DefaultRows;
        public string DefaultCosts;
    }

    /// <summary>Same names and values as OdinsFoodBarrels' PieceManager "Build Table Category" dropdown.</summary>
    internal enum BuildTableCategory
    {
        Misc = 0,
        Crafting = 1,
        BuildingWorkbench = 2,
        BuildingStonecutter = 3,
        Furniture = 4,
        DeepNorth = 5,
        Feasts = 6,
        Food = 7,
        Meads = 8,
        All = 100,
        Custom = 99,
    }

    internal sealed class BarrelRuntime
    {
        public BarrelDef Def;
        public ConfigEntry<bool> Enabled;
        public ConfigEntry<string> AllowedItems;
        public ConfigEntry<int> Columns;
        public ConfigEntry<int> Rows;
        public ConfigEntry<BuildTableCategory> TableCategory;
        public ConfigEntry<string> CustomCategory;
        public ConfigEntry<Piece.UsageTagFlags> MenuTags;
        public ConfigEntry<string> Tools;
        public ConfigEntry<string> CraftingCosts;
        public ConfigurationManagerAttributes CustomCategoryAttributes;
        public Piece.UsageTagFlags DefaultMenuTags;
        public bool MenuTagsBound;
        public GameObject PrefabObject;
        public Piece.Requirement[] NormalResources;   // banquet tables: last normally applied build costs
        public CraftingStation NormalStation;         // banquet tables: crafting station while not free
        public string[] ActiveTools = new[] { "Hammer" };
        public bool ToolsInitialized;
        public HashSet<string> AllowedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string AllowedRaw;
        public List<string> DetectedPotions;
    }

    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [BepInDependency("com.bepis.bepinex.configurationmanager", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(OdinFoodBarrelsGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.frenvius.Valharvest", BepInDependency.DependencyFlags.SoftDependency)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Patch)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.daeth.supplybarrels";
        public const string PluginName = "SupplyBarrels";
        public const string PluginVersion = "0.0.32";
        public const string Category = "Supply Barrels";
        public const string CategoryStacks = "Supply Stacks";
        public const string CategoryTables = "Display Tables";
        public const string CategoryRacks = "Racks & Holders";
        internal const string OdinFoodBarrelsGuid = "gravebear.odinsfoodbarrels";
        internal const string OdinCarrotBarrel = "OH_Carrots";

        internal static ManualLogSource Log;
        internal static Plugin Instance;

        internal const int DefaultColumns = 6;
        internal const int DefaultRows = 2;
        internal const string DefaultCraftingCosts = "BronzeNails:15:True,FineWood:6:True";
        internal static ConfigEntry<bool> ShowVisualItems;
        internal static ConfigEntry<float> VisualScale;
        internal static ConfigEntry<bool> EggCrateOneToOne;
        internal static ConfigEntry<bool> FreeBanquetBuilds;

        internal static readonly Dictionary<string, BarrelRuntime> BarrelsByPrefab =
            new Dictionary<string, BarrelRuntime>(StringComparer.Ordinal);

        private static readonly List<BarrelDef> Definitions = new List<BarrelDef>
        {
            // Valharvest produce (skipped if Valharvest's item prefab is not loaded)
            new BarrelDef { Prefab = "sb_barrel_apple",    DisplayName = "Apple Barrel",           Item = "apple",         ItemAmount = 10, FromValharvest = true },
            new BarrelDef { Prefab = "sb_barrel_tomato",   DisplayName = "Tomato Barrel",          Item = "tomato",        ItemAmount = 10, FromValharvest = true },
            new BarrelDef { Prefab = "sb_barrel_potato",   DisplayName = "Potato Barrel",          Item = "potato",        ItemAmount = 10, FromValharvest = true },
            new BarrelDef { Prefab = "sb_barrel_corn",     DisplayName = "Corn Barrel",            Item = "corn",          ItemAmount = 10, FromValharvest = true },
            new BarrelDef { Prefab = "sb_barrel_pumpkin",  DisplayName = "Pumpkin Barrel",         Item = "pumpkin",       ItemAmount = 10,  FromValharvest = true },
            new BarrelDef { Prefab = "sb_barrel_garlic",   DisplayName = "Garlic Barrel",          Item = "garlic",        ItemAmount = 10, FromValharvest = true },
            new BarrelDef { Prefab = "sb_barrel_pepper",   DisplayName = "Pepper Barrel",          Item = "pepper",        ItemAmount = 10, FromValharvest = true },
            new BarrelDef { Prefab = "sb_barrel_rice",     DisplayName = "Rice Barrel",            Item = "rice",          ItemAmount = 10, FromValharvest = true },
            // Vanilla substances and drops
            new BarrelDef { Prefab = "sb_barrel_resin",         DisplayName = "Resin Barrel",           Item = "Resin",         ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_greydwarfeye",  DisplayName = "Greydwarf Eye Barrel",   Item = "GreydwarfEye",  ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_bonefragments", DisplayName = "Bone Fragments Barrel",  Item = "BoneFragments", ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_coal",          DisplayName = "Coal Barrel",            Item = "Coal",          ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_tar",           DisplayName = "Tar Barrel",             Item = "Tar",           ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_chitin",        DisplayName = "Chitin Barrel",          Item = "Chitin",        ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_bloodbag",      DisplayName = "Bloodbag Barrel",        Item = "Bloodbag",      ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_entrails",      DisplayName = "Entrails Barrel",        Item = "Entrails",      ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_freezegland",   DisplayName = "Freeze Gland Barrel",    Item = "FreezeGland",   ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_surtlingcore",  DisplayName = "Surtling Core Barrel",   Item = "SurtlingCore",  ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_crystal",       DisplayName = "Crystal Barrel",         Item = "Crystal",       ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_flint",         DisplayName = "Flint Barrel",           Item = "Flint",         ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_feathers",      DisplayName = "Feathers Barrel",        Item = "Feathers",      ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_bronzenails",   DisplayName = "Bronze Nails Barrel",    Item = "BronzeNails",   ItemAmount = 10 },
            new BarrelDef { Prefab = "sb_barrel_ironnails",     DisplayName = "Iron Nails Barrel",      Item = "IronNails",     ItemAmount = 10 },
            // 0.0.23 single dynamic Supply Barrel: empty, locks to the first item type stored in it.
            new BarrelDef { Prefab = DynamicBarrel.Prefab, DisplayName = DynamicBarrel.DisplayName, Item = "", ItemAmount = 0, Kind = PieceKind.SupplyBarrel },
            // Wall-mounted Potion Shelf built from OdinsFoodBarrels' Spice Shelf.
            new BarrelDef { Prefab = PotionShelf.Prefab, DisplayName = PotionShelf.DisplayName, Item = "", ItemAmount = 0, Kind = PieceKind.PotionShelf, DefaultCosts = PotionShelf.DefaultCraftingCosts },
            // Water Barrel: OdinsFoodBarrels' larger (Cloudberry) barrel with a Water Well style surface.
            WaterBarrel.MakeDef(),
            // Wood Holders: 7 material tiers of the same firewood cradle; each stores wood and shows logs as it fills.
        };

        static Plugin()
        {
            Definitions.AddRange(BronzeWoodHolder.MakeDefs());
            // Weapon & Tool Racks: wall-mounted (6x1) and freestanding A-frame (4x2); store weapons, torches and tools.
            Definitions.AddRange(WeaponRacks.MakeDefs());
            // Wall Arrow Rack: two fine-wood wall hooks cradling one horizontal bundle of arrows/bolts (1x1).
            Definitions.Add(WallQuiver.MakeDef());
            // Ingot Pallet: low 1x1 timber pallet container (2x1 = 60 ingots) showing one stacked 1:1 bar per stored ingot.
            Definitions.Add(IngotPallet.MakeDef());
            // Egg Crate: Valharvest Food Crate clone (4x2) showing a pyramid of eggs, 1-to-1 by default, up to 50.
            Definitions.Add(EggCrate.MakeDef());
            // Banquet tables: vanilla tables turned into containers that accept any item; slot grids scale with tabletop area.
            foreach (var bt in BanquetTables.Definitions)
                Definitions.Add(new BarrelDef { Prefab = bt.Prefab, DisplayName = bt.DisplayName, Item = "", Kind = PieceKind.BanquetTable,
                    DefaultCosts = bt.DefaultCosts, DefaultColumns = bt.Columns, DefaultRows = bt.Rows });
        }

        private readonly HashSet<string> _registeredPrefabs = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _registeredStacks = new HashSet<string>(StringComparer.Ordinal);
        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            MigrateOldConfigName();
            BindConfig();
            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(Plugin).Assembly);
            // Register on main menu (Fejd) so Jotunn's RegisterCustomData adds pieces to the Hammer when entering a world.
            ItemManager.OnItemsRegisteredFejd += OnItemsRegisteredFejd;
            // Fallback for any mod items that only appear in ObjectDB inside the game scene.
            ItemManager.OnItemsRegistered += OnItemsRegisteredMain;
            SynchronizationManager.OnConfigurationSynchronized += OnConfigurationSynchronized;
            Log.LogInfo($"{PluginName} {PluginVersion} loaded");
        }

        /// <summary>
        /// Config layout mirrors OdinsFoodBarrels 1.4.2 (PieceManager + ContainerSizeMan):
        ///  - one section per barrel named by its display name, with Build Table Category, Custom Build Category,
        ///    Build Menu Tags, Tools, Crafting Costs (plus our Enabled and Allowed Items);
        ///  - a [Container Sizes] section with "&lt;Barrel&gt; - Columns" (1-8) and "&lt;Barrel&gt; - Rows" (1-20) per barrel.
        /// Plain BepInEx Config.Bind. Gameplay/balance settings are marked IsAdminOnly, so Jotunn's
        /// SynchronizationManager syncs them from the server to every client (only admins can change them
        /// on a server). Cosmetic settings (Show Items On Top, Visual Item Scale, Egg Crate 1:1 Mode) stay
        /// client-local. OnConfigurationSynchronized re-applies the synced values.
        /// </summary>
        private void BindConfig()
        {
            ShowVisualItems = Config.Bind("General", "Show Items On Top", true,
                new ConfigDescription("Show a mound of the stored item in the open top of each barrel.", null,
                    new ConfigurationManagerAttributes { IsAdminOnly = false }));
            EggCrateOneToOne = Config.Bind("Egg Crate", "Egg Crate 1:1 Mode", true,
                new ConfigDescription("Egg Crate: on (default) = one egg shown in the pyramid for each egg stored (up to the 50-egg pyramid). Off = the pyramid fills proportionally to how full the crate is.", null,
                    new ConfigurationManagerAttributes { IsAdminOnly = false }));
            EggCrateOneToOne.SettingChanged += (_, __) => Safe(EggCrateDisplay.RefreshAll, "Egg Crate 1:1 Mode");

            VisualScale = Config.Bind("General", "Visual Item Scale", 1f,
                new ConfigDescription("Multiplier for the size of the items shown in the barrels.", new AcceptableValueRange<float>(0.2f, 3f),
                    new ConfigurationManagerAttributes { IsAdminOnly = false }));
            ShowVisualItems.SettingChanged += (_, __) => RefreshAllVisuals("Show Items On Top");
            VisualScale.SettingChanged += (_, __) => RefreshAllVisuals("Visual Item Scale");
            FreeBanquetBuilds = Config.Bind("General", "Free Banquet Table Builds (Testing)", false,
                new ConfigDescription("Testing only: when true, all four Banquet Tables and the Stone Round Table are free to build and need no crafting station, so they are available in the Hammer from the start. Set to false to restore each table's normal Crafting Costs and crafting station (Workbench or Stonecutter).", null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true }));
            FreeBanquetBuilds.SettingChanged += (_, __) => Safe(ApplyFreeBanquetBuilds, "Free Banquet Table Builds (Testing)");
            DynamicBarrel.BindConfig(Config);

            // Carry over the old global size settings (Container Width / Container Height) as the default
            // for the new per-barrel sizes, so a size already chosen by the player is kept.
            int? legacyCols = ReadLegacyInt("Container Width", 1, 8);
            int? legacyRows = ReadLegacyInt("Container Height", 1, 20);
            var savedKeys = ReadSavedKeys();

            var allDefs = new List<BarrelDef>(Definitions);
            foreach (var sd in MaterialStacks.Definitions)
                allDefs.Add(new BarrelDef { Prefab = sd.Prefab, DisplayName = sd.DisplayName, Item = sd.Item, Kind = PieceKind.MaterialStack, DefaultCosts = MaterialStacks.DefaultCosts(sd.Item) });

            foreach (var def in allDefs)
            {
                var rt = new BarrelRuntime { Def = def };
                string sec = def.DisplayName;
                int order = 0;

                rt.TableCategory = Config.Bind(sec, "Build Table Category", BuildTableCategory.Custom,
                    new ConfigDescription($"Build Category where {sec} is available.", null,
                        new ConfigurationManagerAttributes { Order = --order, Category = sec, IsAdminOnly = true }));
                rt.CustomCategoryAttributes = new ConfigurationManagerAttributes
                {
                    IsAdminOnly = true, // shared by Custom Build Category and Tools
                    Order = --order,
                    Browsable = rt.TableCategory.Value == BuildTableCategory.Custom,
                    Category = sec
                };
                rt.CustomCategory = Config.Bind(sec, "Custom Build Category", CategoryOf(def),
                    new ConfigDescription("", null, rt.CustomCategoryAttributes));
                rt.MenuTags = Config.Bind(sec, "Build Menu Tags", def.IsMaterialStack ? Piece.UsageTagFlags.Misc : Piece.UsageTagFlags.Storage,
                    new ConfigDescription($"Tags {sec} is listed under in the build menu.", null,
                        new ConfigurationManagerAttributes { Order = --order, Category = sec, IsAdminOnly = true }));
                rt.Tools = Config.Bind(sec, "Tools", "Hammer",
                    new ConfigDescription($"Comma separated list of tools where {sec} is available.", null, rt.CustomCategoryAttributes));
                rt.CraftingCosts = Config.Bind(sec, "Crafting Costs", def.DefaultCosts ?? DefaultCraftingCosts,
                    new ConfigDescription($"Item costs to craft {sec}. Format: Item:Amount:Recover, comma separated.", null,
                        new ConfigurationManagerAttributes { Order = --order, Category = sec, IsAdminOnly = true }));

                // SupplyBarrels extras, kept below the OdinsFoodBarrels-style entries.
                rt.Enabled = Config.Bind(sec, "Enabled", true,
                    new ConfigDescription($"Show the {sec} in the Hammer menu. Already placed pieces keep working when this is off.", null,
                        new ConfigurationManagerAttributes { Order = --order, Category = sec, IsAdminOnly = true }));
                // Material stacks are not containers: no Allowed Items and no [Container Sizes] entry.
                if (!def.IsMaterialStack)
                rt.AllowedItems = Config.Bind(sec, "Allowed Items", def.IsPotionShelf || def.IsBanquetTable || def.IsWeaponRack || def.IsArrowQuiver || def.IsIngotPallet || def.IsEggCrate || def.IsSupplyBarrel ? PotionShelf.AutoAllowed : def.Item,
                    new ConfigDescription(def.Prefab == StoneRoundTable.Prefab
                        ? $"{sec}: always weapons only (swords, axes, maces, knives, spears, polearms, bows, crossbows, staves). \"auto\" = any weapon; a comma-separated list of item prefab names limits it further to those weapons."
                        : def.IsBanquetTable
                        ? $"{sec}: \"auto\" = any item (food, meads, trophies, materials, anything). Or a comma-separated list of item prefab names to limit the table to those items."
                        : def.IsWeaponRack
                        ? $"{sec}: \"auto\" = any normal weapon, torch or tool (swords, axes, maces, knives, spears, polearms, bows, crossbows, staves, torches, pickaxes, hammers, hoes, cultivators, scythes...; no shields). Or a comma-separated list of item prefab names to limit the rack to those items."
                        : def.IsEggCrate
                        ? $"{sec}: \"auto\" = all eggs (Chicken Egg, Asksvin Egg, plus any item whose prefab or name contains *egg*, except Dragon Eggs). Or a comma-separated list of item prefab names to limit the crate to those items."
                        : def.IsIngotPallet
                        ? $"{sec}: \"auto\" = all metal ingots (Tin, Copper, Bronze, Iron, Silver, Black Metal, Flametal, plus modded items named *ingot* or metal bars). Or a comma-separated list of item prefab names to limit the pallet to those items."
                        : def.IsArrowQuiver
                        ? $"{sec}: \"auto\" = all arrows and crossbow bolts (vanilla and modded). Or a comma-separated list of item prefab names to limit the rack to those items."
                        : def.IsPotionShelf
                        ? $"{sec}: comma-separated item prefab names allowed. \"auto\" = all Mead* potions (not MeadBase* fermenter bases) plus BarleyWine; detected at load and written here so it can be edited."
                        : def.IsSupplyBarrel
                        ? $"{sec}: \"auto\" = any item except weapons, tools and armor (unless Allow Weapons Tools And Armor is on). The barrel locks to the first item type stored. Or a comma-separated list of item prefab names to limit it to those items."
                        : $"Comma-separated item prefab names that may be stored in the {sec}.", null,
                        new ConfigurationManagerAttributes { Order = --order, Category = sec, IsAdminOnly = true }));

                if (rt.AllowedItems != null) rt.AllowedItems.SettingChanged += (_, __) => Safe(() => RefreshAllowed(rt), "Allowed Items");
                rt.Enabled.SettingChanged += (_, __) => Safe(() => ApplyEnabled(rt), "Enabled");
                rt.TableCategory.SettingChanged += (_, __) => Safe(() => ApplyCategory(rt), "Build Table Category");
                rt.CustomCategory.SettingChanged += (_, __) => Safe(() => ApplyCategory(rt), "Custom Build Category");
                rt.MenuTags.SettingChanged += (_, __) => Safe(() => ApplyMenuTags(rt), "Build Menu Tags");
                rt.Tools.SettingChanged += (_, __) => Safe(() => ApplyTools(rt), "Tools");
                rt.CraftingCosts.SettingChanged += (_, __) => Safe(() => ApplyCraftingCosts(rt), "Crafting Costs");
                if (def.IsMaterialStack) { MaterialStacks.StacksByPrefab[def.Prefab] = rt; continue; }
                if (def.IsPotionShelf) PotionShelf.RefreshAllowed(rt); else if (def.IsBanquetTable) BanquetTables.RefreshAllowed(rt); else RefreshAllowed(rt);
                BarrelsByPrefab[def.Prefab] = rt;
            }

            // [Container Sizes], barrels in alphabetical order like OdinsFoodBarrels orders its pieces by prefab name.
            foreach (var def in Definitions.OrderBy(d => d.Prefab, StringComparer.Ordinal))
            {
                var rt = BarrelsByPrefab[def.Prefab];
                string label = def.DisplayName;
                rt.Columns = Config.Bind("Container Sizes", label + " - Columns", def.HasCustomGrid ? def.DefaultColumns : DefaultColumns,
                    new ConfigDescription($"Number of columns (slots per row) in the {label} storage.", new AcceptableValueRange<int>(1, 8),
                        new ConfigurationManagerAttributes { IsAdminOnly = true }));
                rt.Rows = Config.Bind("Container Sizes", label + " - Rows", def.HasCustomGrid ? def.DefaultRows : DefaultRows,
                    new ConfigDescription($"Number of rows in the {label} storage.", new AcceptableValueRange<int>(1, 20),
                        new ConfigurationManagerAttributes { IsAdminOnly = true }));
                if (!def.SkipLegacySizeMigration && legacyCols.HasValue && !savedKeys.Contains("Container Sizes|" + label + " - Columns")) rt.Columns.Value = legacyCols.Value;
                if (!def.SkipLegacySizeMigration && legacyRows.HasValue && !savedKeys.Contains("Container Sizes|" + label + " - Rows")) rt.Rows.Value = legacyRows.Value;
                rt.Columns.SettingChanged += (_, __) => Safe(ContainerSize.UpdateLive, "Columns");
                rt.Rows.SettingChanged += (_, __) => Safe(ContainerSize.UpdateLive, "Rows");
            }

            MigrateBanquetSizes();
            MigrateStoneRoundTableSize();
            MigrateStoneRoundTableCosts();
            MigrateBuildCategories();
        }

        /// <summary>
        /// One-time move of pieces whose Custom Build Category is still the old single "Supply Barrels" tab
        /// onto the 0.0.17 Hammer tabs. Custom category names chosen by the player are kept.
        /// </summary>
        private void MigrateBuildCategories()
        {
            try
            {
                var done = Config.Bind("General", "Build Category Layout Version", 1,
                    new ConfigDescription("Internal: tracks the one-time Hammer tab split. Leave as is.", null,
                        new ConfigurationManagerAttributes { Browsable = false }));
                if (done.Value >= 2) return;
                foreach (var rt in BarrelsByPrefab.Values.Concat(MaterialStacks.StacksByPrefab.Values))
                {
                    if (rt?.CustomCategory == null || rt.Def == null) continue;
                    if (rt.CustomCategory.Value != Category) continue;
                    string next = CategoryOf(rt.Def);
                    if (next != Category) rt.CustomCategory.Value = next;
                }
                done.Value = 2;
            }
            catch (Exception e) { Log?.LogWarning($"SupplyBarrels: build-category migration failed: {e.Message}"); }
        }

        internal static string CategoryOf(BarrelDef def)
        {
            if (def == null) return Category;
            switch (def.Kind)
            {
                case PieceKind.MaterialStack:
                case PieceKind.IngotPallet:
                case PieceKind.EggCrate:
                    return CategoryStacks;
                case PieceKind.BanquetTable:
                    return CategoryTables;
                case PieceKind.WoodHolder:
                case PieceKind.WeaponRack:
                case PieceKind.ArrowQuiver:
                case PieceKind.PotionShelf:
                    return CategoryRacks;
                default:
                    return Category;
            }
        }

        private static void RefreshAllVisuals(string what)
        {
            Safe(PotionShelfDisplay.RefreshAll, what);
            Safe(BanquetTableVisuals.RefreshAll, what);
            Safe(WeaponRackDisplay.RefreshAll, what);
            Safe(WallQuiverDisplay.RefreshAll, what);
            Safe(IngotPalletDisplay.RefreshAll, what);
            Safe(EggCrateDisplay.RefreshAll, what);
            Safe(BronzeWoodHolderDisplay.RefreshAll, what);
            Safe(Visuals.RefreshLiveBarrels, what);
            Safe(BarrelContentsDisplay.RefreshAll, what);
            Safe(WaterBarrel.RefreshLive, what);
        }

        /// <summary>
        /// One-time move of banquet-table slot grids saved by the first banquet build (4x2, 3x3, 8x2, 6x2) to the denser
        /// defaults (4x4, 6x4, 8x4, 6x4). Only a size that still equals the old default is changed; custom sizes are kept.
        /// </summary>
        private void MigrateBanquetSizes()
        {
            try
            {
                var done = Config.Bind("General", "Banquet Layout Version", 1,
                    new ConfigDescription("Internal: tracks the one-time banquet table slot-grid update. Leave as is.", null,
                        new ConfigurationManagerAttributes { Browsable = false }));
                if (done.Value >= 2) return;
                foreach (var def in Definitions.Where(d => d.IsBanquetTable))
                {
                    if (!BarrelsByPrefab.TryGetValue(def.Prefab, out var rt) || rt.Columns == null || rt.Rows == null) continue;
                    if (!BanquetTables.PreviousDefaultSizes.TryGetValue(def.Prefab, out var old)) continue;
                    if (rt.Columns.Value == old.x && rt.Rows.Value == old.y && (old.x != def.DefaultColumns || old.y != def.DefaultRows))
                    {
                        Log?.LogInfo($"{def.DisplayName}: slot grid {old.x}x{old.y} updated to {def.DefaultColumns}x{def.DefaultRows}.");
                        rt.Columns.Value = def.DefaultColumns;
                        rt.Rows.Value = def.DefaultRows;
                    }
                }
                done.Value = 2;
            }
            catch (Exception e) { Log?.LogWarning($"SupplyBarrels: banquet size update skipped: {e.Message}"); }
        }

        /// <summary>
        /// One-time move of a Stone Round Table Crafting Costs saved by earlier builds (Stone:20 + Iron:4) to the new
        /// default (Stone:25, Stonecutter). Only a cost string that still equals the old default is changed; custom costs are kept.
        /// </summary>
        private void MigrateStoneRoundTableCosts()
        {
            try
            {
                var done = Config.Bind("General", "Stone Round Table Cost Version", 1,
                    new ConfigDescription("Internal: tracks the one-time Stone Round Table build-cost update. Leave as is.", null,
                        new ConfigurationManagerAttributes { Browsable = false }));
                if (done.Value >= 2) return;
                if (BarrelsByPrefab.TryGetValue(StoneRoundTable.Prefab, out var rt) && rt.CraftingCosts != null
                    && (rt.CraftingCosts.Value ?? "").Replace(" ", "") == "Stone:20:True,Iron:4:True")
                {
                    Log?.LogInfo($"Stone Round Table: Crafting Costs '{rt.CraftingCosts.Value}' updated to '{rt.Def.DefaultCosts}'.");
                    rt.CraftingCosts.Value = rt.Def.DefaultCosts;
                }
                done.Value = 2;
            }
            catch (Exception e) { Log?.LogWarning($"SupplyBarrels: Stone Round Table cost update skipped: {e.Message}"); }
        }

        /// <summary>
        /// One-time move of a Stone Round Table slot grid saved by the first Stone Round Table build (8x4) to the new
        /// default (4x3, 12 slots). Only a size that still equals the old 8x4 default is changed; custom sizes are kept.
        /// </summary>
        private void MigrateStoneRoundTableSize()
        {
            try
            {
                var done = Config.Bind("General", "Stone Round Table Layout Version", 1,
                    new ConfigDescription("Internal: tracks the one-time Stone Round Table slot-grid update. Leave as is.", null,
                        new ConfigurationManagerAttributes { Browsable = false }));
                if (done.Value >= 2) return;
                if (BarrelsByPrefab.TryGetValue(StoneRoundTable.Prefab, out var rt) && rt.Columns != null && rt.Rows != null
                    && rt.Columns.Value == 8 && rt.Rows.Value == 4)
                {
                    Log?.LogInfo($"Stone Round Table: slot grid 8x4 updated to {rt.Def.DefaultColumns}x{rt.Def.DefaultRows}.");
                    rt.Columns.Value = rt.Def.DefaultColumns;
                    rt.Rows.Value = rt.Def.DefaultRows;
                }
                done.Value = 2;
            }
            catch (Exception e) { Log?.LogWarning($"SupplyBarrels: Stone Round Table size update skipped: {e.Message}"); }
        }

        private static void Safe(Action action, string what)
        {
            try { action(); }
            catch (Exception e) { Log?.LogError($"SupplyBarrels: applying config change '{what}' failed (ignored): {e}"); }
        }

        private static bool HasSettings(string path)
        {
            foreach (var raw in System.IO.File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("[")) continue;
                if (line.Contains("=")) return true;
            }
            return false;
        }

        /// <summary>Reads an old [General] key straight from the cfg file (unbound keys are not exposed by BepInEx).</summary>
        private int? ReadLegacyInt(string key, int min, int max)
        {
            try
            {
                string path = Config.ConfigFilePath;
                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return null;
                bool inGeneral = false;
                foreach (var raw in System.IO.File.ReadAllLines(path))
                {
                    var line = raw.Trim();
                    if (line.StartsWith("[")) { inGeneral = line == "[General]"; continue; }
                    if (!inGeneral || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0 || line.Substring(0, eq).Trim() != key) continue;
                    if (int.TryParse(line.Substring(eq + 1).Trim(), out int v)) return Mathf.Clamp(v, min, max);
                }
            }
            catch (Exception e) { Log?.LogWarning($"SupplyBarrels: could not read old '{key}' setting: {e.Message}"); }
            return null;
        }

        /// <summary>Set of "Section|Key" entries already present in the cfg file.</summary>
        private HashSet<string> ReadSavedKeys()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                string path = Config.ConfigFilePath;
                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return set;
                string section = "";
                foreach (var raw in System.IO.File.ReadAllLines(path))
                {
                    var line = raw.Trim();
                    if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2); continue; }
                    if (line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq > 0) set.Add(section + "|" + line.Substring(0, eq).Trim());
                }
            }
            catch (Exception e) { Log?.LogWarning($"SupplyBarrels: could not read saved config keys: {e.Message}"); }
            return set;
        }

        private void OnDestroy()
        {
            try { SynchronizationManager.OnConfigurationSynchronized -= OnConfigurationSynchronized; } catch (Exception) { }
        }

        /// <summary>
        /// Jotunn applied server-synced (IsAdminOnly) config values, or restored local defaults after leaving a server.
        /// SettingChanged normally fires for each changed entry; re-apply everything here as well so enabled flags,
        /// recipes, categories, tools, allowed items and container sizes match the synced values.
        /// </summary>
        private void OnConfigurationSynchronized(object sender, ConfigurationSynchronizationEventArgs e)
        {
            try
            {
                var guids = e?.UpdatedPluginGUIDs;
                if (guids != null && guids.Count > 0 && !guids.Contains(PluginGuid)) return;

                foreach (var rt in BarrelsByPrefab.Values.Concat(MaterialStacks.StacksByPrefab.Values).Distinct())
                {
                    var r = rt;
                    Safe(() => ApplyPieceSettings(r), "synced piece settings");
                    if (!r.Def.IsMaterialStack) Safe(() => RefreshAllowed(r), "synced Allowed Items");
                }
                Safe(ApplyFreeBanquetBuilds, "synced Free Banquet Table Builds (Testing)");
                Safe(ContainerSize.UpdateLive, "synced Container Sizes");
                Safe(DynamicBarrel.HideFromHammer, "synced Hide Legacy Specialized Barrels");
                Log?.LogInfo($"SupplyBarrels: server-synced configuration applied (initial: {e?.InitialSynchronization}).");
            }
            catch (Exception ex)
            {
                Log?.LogError($"SupplyBarrels: applying synced configuration failed: {ex}");
            }
        }

        internal static int ColumnsOf(BarrelRuntime rt) => Mathf.Clamp(rt?.Columns?.Value ?? DefaultColumns, 1, 8);
        internal static int RowsOf(BarrelRuntime rt) => Mathf.Clamp(rt?.Rows?.Value ?? DefaultRows, 1, 20);

        internal static void RefreshAllowed(BarrelRuntime rt)
        {
            if (rt.Def.IsMaterialStack || rt.AllowedItems == null) return;
            if (rt.Def.IsPotionShelf) { PotionShelf.RefreshAllowed(rt); return; }
            if (rt.Def.IsBanquetTable) { BanquetTables.RefreshAllowed(rt); return; }
            var raw = rt.AllowedItems.Value ?? "";
            if (raw == rt.AllowedRaw) return;
            rt.AllowedRaw = raw;
            rt.AllowedSet = new HashSet<string>(
                raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()),
                StringComparer.OrdinalIgnoreCase);
        }

        private static void ApplyEnabled(BarrelRuntime rt)
        {
            var prefab = PrefabManager.Instance.GetPrefab(rt.Def.Prefab);
            var piece = prefab != null ? prefab.GetComponent<Piece>() : null;
            if (piece != null)
            {
                bool hideLegacy = DynamicBarrel.IsLegacySpecialized(rt.Def)
                    && (DynamicBarrel.HideLegacyBarrels == null || DynamicBarrel.HideLegacyBarrels.Value);
                piece.m_enabled = hideLegacy ? false : rt.Enabled.Value;
            }
        }


        // ---- OdinsFoodBarrels-style per-barrel piece settings, applied at registration and live on change ----

        private static Piece PieceOf(BarrelRuntime rt)
        {
            var go = rt.PrefabObject ?? PrefabManager.Instance.GetPrefab(rt.Def.Prefab);
            return go != null ? go.GetComponent<Piece>() : null;
        }

        internal static void ApplyPieceSettingsSafe(BarrelRuntime rt) => Safe(() => ApplyPieceSettings(rt), "piece settings");

        private static void ApplyPieceSettings(BarrelRuntime rt)
        {
            ApplyCategory(rt);
            ApplyMenuTags(rt);
            ApplyCraftingCosts(rt);
            ApplyTools(rt);
            ApplyEnabled(rt);
        }

        private static void ApplyCategory(BarrelRuntime rt)
        {
            var piece = PieceOf(rt);
            if (piece == null) return;
            var cat = rt.TableCategory.Value;
            if (cat == BuildTableCategory.Custom)
            {
                string name = string.IsNullOrWhiteSpace(rt.CustomCategory.Value) ? CategoryOf(rt.Def) : rt.CustomCategory.Value.Trim();
                piece.m_category = PieceManager.Instance.AddPieceCategory(name);
            }
            else
            {
                piece.m_category = (Piece.PieceCategory)(int)cat;
            }
            if (rt.CustomCategoryAttributes != null)
                rt.CustomCategoryAttributes.Browsable = cat == BuildTableCategory.Custom;
        }

        private static void ApplyMenuTags(BarrelRuntime rt)
        {
            var piece = PieceOf(rt);
            if (piece == null) return;
            if (!rt.MenuTagsBound)
            {
                rt.DefaultMenuTags = piece.m_usage;
                rt.MenuTagsBound = true;
            }
            // Leave the built-in tags alone while the setting is at its default.
            piece.m_usage = rt.MenuTags.Value == (Piece.UsageTagFlags)rt.MenuTags.DefaultValue ? rt.DefaultMenuTags : rt.MenuTags.Value;
        }

        private static Piece.Requirement[] ParseCosts(string raw)
        {
            var list = new List<Piece.Requirement>();
            if (ObjectDB.instance == null) return null;
            foreach (var part in (raw ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var bits = part.Split(':');
                string item = bits[0].Trim();
                if (item.Length == 0) continue;
                int amount = 1;
                if (bits.Length > 1) int.TryParse(bits[1].Trim(), out amount);
                bool recover = true;
                if (bits.Length > 2 && bool.TryParse(bits[2].Trim(), out bool rec)) recover = rec;
                var prefab = ObjectDB.instance.GetItemPrefab(item);
                if (prefab == null) prefab = MaterialStacks.ResolveItem(item); // case-insensitive fallback
                var drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (drop == null)
                {
                    Log?.LogWarning($"SupplyBarrels: crafting cost item '{item}' not found; skipped.");
                    continue;
                }
                list.Add(new Piece.Requirement { m_resItem = drop, m_amount = amount, m_recover = recover });
            }
            return list.ToArray();
        }

        private static void ApplyCraftingCosts(BarrelRuntime rt)
        {
            var piece = PieceOf(rt);
            if (piece == null) return;
            // ObjectDB may not be ready on the main menu; Jotunn resolves requirements later, so retry is not needed
            // unless items exist. If ObjectDB isn't loaded, leave Jotunn's requirements (same defaults).
            if (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab("Wood") == null) return;
            var reqs = ParseCosts(rt.CraftingCosts.Value);
            if (reqs != null)
            {
                piece.m_resources = reqs;
                foreach (var other in Resources.FindObjectsOfTypeAll<Piece>())
                {
                    if (other != null && other.m_name == piece.m_name) other.m_resources = reqs;
                }
            }
            // Testing toggle: free banquet tables override the costs just applied (no-op for other pieces).
            if (rt.Def.IsBanquetTable) BanquetTables.ApplyBuildRequirements(rt, piece);
        }

        /// <summary>Re-applies costs/station to every banquet table after the free-build testing toggle changes.</summary>
        private static void ApplyFreeBanquetBuilds()
        {
            foreach (var rt in BarrelsByPrefab.Values)
            {
                if (!rt.Def.IsBanquetTable) continue;
                var r = rt;
                Safe(() => ApplyCraftingCosts(r), "Crafting Costs");
                var piece = PieceOf(r);
                if (piece != null) BanquetTables.ApplyBuildRequirements(r, piece);
            }
            Log?.LogInfo($"Free Banquet Table Builds (Testing) = {FreeBanquetBuilds?.Value}");
        }

        private static PieceTable TableOfTool(string tool)
        {
            if (ObjectDB.instance == null || string.IsNullOrWhiteSpace(tool)) return null;
            var prefab = ObjectDB.instance.GetItemPrefab(tool.Trim());
            var drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            return drop != null ? drop.m_itemData?.m_shared?.m_buildPieces : null;
        }

        private static string[] ParseTools(string raw)
        {
            var t = (raw ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
            return t.Length > 0 ? t : new[] { "Hammer" };
        }

        private static void ApplyTools(BarrelRuntime rt)
        {
            var go = rt.PrefabObject ?? PrefabManager.Instance.GetPrefab(rt.Def.Prefab);
            if (go == null) return;
            var newTools = ParseTools(rt.Tools.Value);
            if (!rt.ToolsInitialized)
            {
                rt.ToolsInitialized = true;
                var current = new List<string>();
                if (ObjectDB.instance != null)
                {
                    foreach (var item in ObjectDB.instance.m_items)
                    {
                        var d = item != null ? item.GetComponent<ItemDrop>() : null;
                        var t = d?.m_itemData?.m_shared?.m_buildPieces;
                        if (t != null && t.m_pieces.Contains(go) && !current.Contains(item.name)) current.Add(item.name);
                    }
                }
                if (current.Count > 0) rt.ActiveTools = current.ToArray();
                if (newTools.SequenceEqual(new[] { "Hammer" })) { rt.ActiveTools = rt.ActiveTools ?? newTools; return; }
            }
            var oldTools = rt.ActiveTools ?? new[] { "Hammer" };
            bool resolvedAny = false;
            foreach (var t in oldTools)
            {
                var table = TableOfTool(t);
                if (table == null) continue;
                resolvedAny = true;
                table.m_pieces.Remove(go);
            }
            foreach (var t in newTools)
            {
                var table = TableOfTool(t);
                if (table == null) continue;
                resolvedAny = true;
                if (!table.m_pieces.Contains(go)) table.m_pieces.Add(go);
            }
            // If no tool table could be resolved yet (early load), keep Jotunn's Hammer registration.
            if (resolvedAny || oldTools.SequenceEqual(newTools)) rt.ActiveTools = newTools;
        }

        private void OnItemsRegisteredFejd()
        {
            try
            {
                RegisterBarrels(inMainScene: false);
            }
            catch (Exception e)
            {
                Log.LogError($"SupplyBarrels failed to register barrels on Fejd: {e}");
            }
        }

        private void OnItemsRegisteredMain()
        {
            try
            {
                RegisterBarrels(inMainScene: true);
            }
            catch (Exception e)
            {
                Log.LogError($"SupplyBarrels failed to register barrels in main: {e}");
            }
        }

        private void RegisterBarrels(bool inMainScene)
        {
            try { PotionShelf.PopulateAllowed(); } catch (Exception e) { Log.LogWarning($"Potion Shelf allowed-items detection failed: {e.Message}"); }
            // Stacks register independently of the barrels (their own done-check).
            try { MaterialStacks.RegisterAll(_registeredStacks, inMainScene); }
            catch (Exception e) { Log.LogError($"SupplyBarrels failed to register material stacks: {e}"); }
            BanquetTables.RegisterAll(_registeredPrefabs, inMainScene);
            DynamicBarrel.RegisterSupplyBarrel(_registeredPrefabs, inMainScene);
            DynamicBarrel.OverrideOdin(inMainScene);
            DynamicBarrel.HideFromHammer();
            if (_registeredPrefabs.Count >= Definitions.Count) return;
            RegisterPotionShelf(inMainScene);
            RegisterWaterBarrel(inMainScene);
            RegisterBronzeWoodHolder(inMainScene);
            RegisterWeaponRacks(inMainScene);
            RegisterWallQuiver(inMainScene);
            RegisterIngotPallet(inMainScene);
            RegisterEggCrate(inMainScene);

            // Prefer OdinsFoodBarrels' Carrot Barrel so we get its open-top barrel model, size and collider.
            string baseName = OdinCarrotBarrel;
            GameObject basePrefab = FindOdinCarrotBarrel();
            if (basePrefab != null && basePrefab.GetComponent<Container>() == null) basePrefab = null;
            if (basePrefab == null)
            {
                baseName = "piece_chest_barrel";
                basePrefab = PrefabManager.Instance.GetPrefab(baseName);
            }
            if (basePrefab == null)
            {
                baseName = "piece_chest_wood";
                basePrefab = PrefabManager.Instance.GetPrefab(baseName);
            }
            if (basePrefab == null)
            {
                if (inMainScene) Log.LogError("None of OH_Carrots, piece_chest_barrel or piece_chest_wood found; no barrels registered.");
                return;
            }

            int made = 0;
            foreach (var def in Definitions)
            {
                if (def.Kind != PieceKind.Barrel) continue;
                if (_registeredPrefabs.Contains(def.Prefab)) continue;
                var rt = BarrelsByPrefab[def.Prefab];
                GameObject itemPrefab = FindItemPrefab(def.Item);
                if (itemPrefab == null || itemPrefab.GetComponent<ItemDrop>() == null)
                {
                    if (inMainScene)
                    {
                        Log.LogWarning($"Skipping {def.DisplayName}: item prefab '{def.Item}' not found" +
                                       (def.FromValharvest ? " (is Valharvest installed?)" : "") + ".");
                    }
                    continue;
                }

                try
                {
                    if (BuildBarrel(def, rt, baseName, itemPrefab, inMainScene))
                    {
                        _registeredPrefabs.Add(def.Prefab);
                        made++;
                    }
                }
                catch (Exception e)
                {
                    Log.LogError($"Failed to create {def.DisplayName}: {e}");
                }
            }
            if (made > 0)
            {
                Log.LogInfo($"SupplyBarrels registered {made} barrels (total {_registeredPrefabs.Count}/{Definitions.Count}, base: {baseName}, main={inMainScene}).");
            }
            DynamicBarrel.HideFromHammer();
        }

        private void RegisterPotionShelf(bool inMainScene)
        {
            if (_registeredPrefabs.Contains(PotionShelf.Prefab)) return;
            try
            {
                if (PotionShelf.Register(BarrelsByPrefab[PotionShelf.Prefab], inMainScene))
                    _registeredPrefabs.Add(PotionShelf.Prefab);
            }
            catch (Exception e) { Log.LogError($"Failed to create Potion Shelf: {e}"); }
        }

        private void RegisterWaterBarrel(bool inMainScene)
        {
            if (_registeredPrefabs.Contains(WaterBarrel.Prefab)) return;
            try
            {
                if (WaterBarrel.Register(BarrelsByPrefab[WaterBarrel.Prefab], inMainScene))
                    _registeredPrefabs.Add(WaterBarrel.Prefab);
            }
            catch (Exception e) { Log.LogError($"Failed to create Water Barrel: {e}"); }
        }

        private void RegisterBronzeWoodHolder(bool inMainScene)
        {
            foreach (var tier in BronzeWoodHolder.Tiers)
            {
                if (_registeredPrefabs.Contains(tier.Prefab)) continue;
                try
                {
                    if (BronzeWoodHolder.Register(BarrelsByPrefab[tier.Prefab], inMainScene))
                        _registeredPrefabs.Add(tier.Prefab);
                }
                catch (Exception e) { Log.LogError($"Failed to create {tier.DisplayName}: {e}"); }
            }
        }

        private void RegisterWeaponRacks(bool inMainScene)
        {
            foreach (var d in WeaponRacks.Defs)
            {
                if (_registeredPrefabs.Contains(d.Prefab)) continue;
                try
                {
                    if (WeaponRacks.Register(BarrelsByPrefab[d.Prefab], inMainScene))
                        _registeredPrefabs.Add(d.Prefab);
                }
                catch (Exception e) { Log.LogError($"Failed to create {d.DisplayName}: {e}"); }
            }
        }

        private void RegisterWallQuiver(bool inMainScene)
        {
            if (_registeredPrefabs.Contains(WallQuiver.Prefab)) return;
            try
            {
                if (WallQuiver.Register(BarrelsByPrefab[WallQuiver.Prefab], inMainScene))
                    _registeredPrefabs.Add(WallQuiver.Prefab);
            }
            catch (Exception e) { Log.LogError($"Failed to create {WallQuiver.DisplayName}: {e}"); }
        }

        private void RegisterEggCrate(bool inMainScene)
        {
            if (_registeredPrefabs.Contains(EggCrate.Prefab)) return;
            try
            {
                if (EggCrate.Register(BarrelsByPrefab[EggCrate.Prefab], inMainScene))
                    _registeredPrefabs.Add(EggCrate.Prefab);
            }
            catch (Exception e) { Log.LogError($"Failed to create {EggCrate.DisplayName}: {e}"); }
        }

        private void RegisterIngotPallet(bool inMainScene)
        {
            if (_registeredPrefabs.Contains(IngotPallet.Prefab)) return;
            try
            {
                if (IngotPallet.Register(BarrelsByPrefab[IngotPallet.Prefab], inMainScene))
                    _registeredPrefabs.Add(IngotPallet.Prefab);
            }
            catch (Exception e) { Log.LogError($"Failed to create {IngotPallet.DisplayName}: {e}"); }
        }

        /// <summary>
        /// The plugin GUID changed to com.daeth.supplybarrels, which renames the cfg file. If the new cfg does not
        /// exist yet, copy the newest older *supplybarrels.cfg so saved settings (e.g. container sizes) carry over.
        /// </summary>
        private void MigrateOldConfigName()
        {
            try
            {
                string path = Config.ConfigFilePath;
                if (string.IsNullOrEmpty(path)) return;
                if (System.IO.File.Exists(path) && HasSettings(path)) return;
                string dir = System.IO.Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(dir) || !System.IO.Directory.Exists(dir)) return;
                string best = null;
                foreach (var f in System.IO.Directory.GetFiles(dir, "*" + PluginName.ToLowerInvariant() + ".cfg"))
                {
                    if (string.Equals(f, path, StringComparison.Ordinal)) continue;
                    if (best == null || System.IO.File.GetLastWriteTimeUtc(f) > System.IO.File.GetLastWriteTimeUtc(best)) best = f;
                }
                if (best == null) return;
                System.IO.File.Copy(best, path, true);
                Config.Reload();
                Log.LogInfo($"SupplyBarrels: copied settings from {System.IO.Path.GetFileName(best)} to {System.IO.Path.GetFileName(path)}.");
            }
            catch (Exception e) { Log.LogWarning($"SupplyBarrels: config migration skipped: {e.Message}"); }
        }

        /// <summary>
        /// OdinsFoodBarrels (PieceManager) loads OH_Carrots from its asset bundle in its Awake and only adds it to
        /// ZNetScene when a world loads, so on the main menu Jotunn's GetPrefab may not see it. Fall back to a
        /// search of all loaded GameObjects for the prefab asset (not a scene instance).
        /// </summary>
        /// <summary>Jotunn's GetPrefab, falling back to a search of loaded prefab assets (see FindOdinCarrotBarrel).</summary>
        internal static GameObject FindPrefabAnywhere(string name) => FindPrefabAnywhere(name, false);

        internal static GameObject FindOdinCarrotBarrel() => FindPrefabAnywhere(OdinCarrotBarrel, true);

        private static GameObject FindPrefabAnywhere(string prefabName, bool requireContainer)
        {
            var go = PrefabManager.Instance.GetPrefab(prefabName);
            if (go != null) return go;
            try
            {
                foreach (var candidate in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (candidate == null || candidate.name != prefabName) continue;
                    if (candidate.scene.IsValid()) continue;
                    if (requireContainer && (candidate.GetComponent<Container>() == null || candidate.GetComponent<Piece>() == null)) continue;
                    return candidate;
                }
            }
            catch (Exception e)
            {
                Log.LogWarning($"SupplyBarrels: search for {prefabName} failed: {e.Message}");
            }
            return null;
        }

        internal static GameObject FindItemPrefab(string name)
        {
            if (ObjectDB.instance != null)
            {
                var go = ObjectDB.instance.GetItemPrefab(name);
                if (go != null) return go;
            }
            return PrefabManager.Instance.GetPrefab(name);
        }

        /// <summary>
        /// True for items that already have a classic SupplyBarrels barrel, such as Tar, Resin and Coal.
        /// Mods can retag those supplies as tools or weapons; they must still go into a Supply Barrel.
        /// </summary>
        internal static bool IsDefinedSupplyItem(string itemPrefab, string sharedName = null)
        {
            if (string.IsNullOrEmpty(itemPrefab) && string.IsNullOrEmpty(sharedName)) return false;
            foreach (var def in Definitions)
            {
                if (def == null || string.IsNullOrEmpty(def.Item)) continue;
                if (!string.IsNullOrEmpty(itemPrefab) && def.Item.Equals(itemPrefab, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (!string.IsNullOrEmpty(sharedName) && def.Item.Equals(sharedName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            if (!string.IsNullOrEmpty(itemPrefab) && itemPrefab.Equals("Tar", StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrEmpty(sharedName) && (sharedName.Equals("Tar", StringComparison.OrdinalIgnoreCase) || sharedName.Equals("$item_tar", StringComparison.OrdinalIgnoreCase)))
                return true;
            return false;
        }

        private bool BuildBarrel(BarrelDef def, BarrelRuntime rt, string baseName, GameObject itemPrefab, bool inMainScene)
        {
            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(def.Prefab, baseName);
            if (clone == null) return false;

            var container = clone.GetComponent<Container>();
            if (container == null)
            {
                Log.LogError($"{baseName} has no Container component; cannot build {def.DisplayName}.");
                return false;
            }
            container.m_width = ColumnsOf(rt);
            container.m_height = RowsOf(rt);
            container.m_name = def.DisplayName;

            var itemDrop = itemPrefab.GetComponent<ItemDrop>();
            Sprite icon = null;
            var icons = itemDrop.m_itemData?.m_shared?.m_icons;
            if (icons != null && icons.Length > 0) icon = icons[0];

            var piece = clone.GetComponent<Piece>();
            if (piece != null)
            {
                // Clear any station inherited from the base; the Workbench is set through PieceConfig below.
                piece.m_craftingStation = null;
                piece.m_name = def.DisplayName;
                piece.m_description = $"Storage barrel for {itemDrop.m_itemData?.m_shared?.m_name ?? def.Item}.";
                if (icon != null) piece.m_icon = icon;
                piece.m_enabled = rt.Enabled.Value;
            }

            bool openTop = baseName == OdinCarrotBarrel;
            // 0.0.23: every specialized storage barrel uses the same uniform 1x1 circular barrel.
            try { UniformBarrel.Apply(clone); openTop = true; }
            catch (Exception e) { Log.LogWarning("Could not apply the uniform barrel to " + def.DisplayName + ": " + e.Message); }
            if (openTop)
            {
                try
                {
                    int removed = Visuals.RemoveCarrots(clone);
                    if (removed == 0)
                    {
                        // 0.0.23+: UniformBarrel.Apply already hides the cloned OH_Carrots shell, so a clean
                        // clone with no leftover carrot children is expected and is not a warning.
                        if (UniformBarrel.IsUniform(clone))
                            Log.LogDebug($"No carrot objects found on the {OdinCarrotBarrel} clone for {def.DisplayName}; uniform barrel shell is already clean.");
                        else
                            Log.LogWarning($"No carrot objects found on the {OdinCarrotBarrel} clone for {def.DisplayName}.");
                    }
                }
                catch (Exception e) { Log.LogWarning($"Could not remove carrots from {def.DisplayName}: {e.Message}"); }
            }

            if (ShowVisualItems.Value && !DynamicBarrel.IsLegacySpecialized(def))
            {
                try
                {
                    if (string.Equals(def.Item, "rice", StringComparison.OrdinalIgnoreCase))
                        Visuals.AddRiceFill(clone, itemPrefab, VisualScale.Value, openTop);
                    else if (Visuals.IsOatItem(def.Item))
                        Visuals.AddOatFill(clone, itemPrefab, VisualScale.Value, openTop);
                    else
                    {
                        Visuals.AddItemPile(clone, itemPrefab, VisualScale.Value, openTop, def.Item);
                        var fill = clone.transform.Find(Visuals.HolderName);
                        if (fill != null) Visuals.SeatFillBed(clone, fill.gameObject, def.Item);
                    }
                }
                catch (Exception e) { Log.LogWarning($"Could not add top visuals to {def.DisplayName}: {e.Message}"); }
            }

            // Build-menu icon: a snapshot of the filled barrel, like OdinsFoodBarrels' barrel icons.
            Sprite barrelIcon = BarrelIcons.Render(clone, def.DisplayName);
            if (barrelIcon != null)
            {
                icon = barrelIcon;
                if (piece != null) piece.m_icon = barrelIcon;
            }

            var cfg = new PieceConfig
            {
                Name = def.DisplayName,
                Description = piece != null ? piece.m_description : "",
                PieceTable = PieceTables.Hammer,
                Category = CategoryOf(def),
                Icon = icon,
                Enabled = rt.Enabled.Value,
            };
            // Every barrel costs 15 Bronze Nails + 6 Fine Wood (set Dec 23, 2026), fully refunded on removal.
            cfg.CraftingStation = CraftingStations.Workbench; // piece_workbench
            cfg.AddRequirement("BronzeNails", 15, true);
            cfg.AddRequirement("FineWood", 6, true);

            var customPiece = new CustomPiece(clone, false, cfg);
            bool ok = PieceManager.Instance.AddPiece(customPiece);
            if (!ok)
            {
                Log.LogError($"Jotunn refused to add piece {def.Prefab}.");
                return false;
            }
            DynamicBarrel.PrepareLegacy(rt, clone);
            rt.PrefabObject = clone;
            Safe(() => ApplyPieceSettings(rt), "piece settings");

            if (inMainScene)
            {
                try
                {
                    PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, CategoryOf(def));
                }
                catch (Exception e)
                {
                    Log.LogWarning($"Late PieceTable registration note for {def.Prefab}: {e.Message}");
                }
            }
            return true;
        }
    }
}
