using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// 0.0.23 single dynamic "Supply Barrel" (sb_barrel_supply): starts empty, locks to the first item type put in,
    /// shows a mound of that item above the rim and a dark charcoal stencil icon + name on all four sides.
    /// Option A compatibility: the 23 legacy sb_barrel_* barrels and OdinsFoodBarrels' OH_* food barrels stay
    /// registered (placed ones keep their items), get the same uniform barrel, mound and stencil, and are hidden
    /// from the Hammer so only the single Supply Barrel is offered.
    /// </summary>
    internal static class DynamicBarrel
    {
        public const string Prefab = "sb_barrel_supply";
        public const string DisplayName = "Supply Barrel";

        internal static ConfigEntry<bool> AllowEquipment;
        internal static ConfigEntry<bool> OverrideOdinBarrels;
        internal static ConfigEntry<bool> HideLegacyBarrels;

        /// <summary>OdinsFoodBarrels 1.4.2 food barrel prefab -> stored item prefab (from its CreateBuildPiece calls).
        /// OH_Seedbag, OH_Meat_Freezer and OH_Spice_Shelf are not barrels and are left alone.</summary>
        internal static readonly Dictionary<string, string> OdinBarrelItems = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["OH_Raspberries"] = "Raspberry", ["OH_Blue_Mushrooms"] = "MushroomBlue", ["OH_Blueberries"] = "Blueberries",
            ["OH_Carrots"] = "Carrot", ["OH_CloudBerries"] = "Cloudberry", ["OH_Fish"] = "FishRaw", ["OH_Honey"] = "Honey",
            ["OH_Red_Mushrooms"] = "Mushroom", ["OH_Turnips"] = "Turnip", ["OH_Yellow_Mushrooms"] = "MushroomYellow",
            ["OH_Thistle"] = "Thistle", ["OH_Dandelion"] = "Dandelion", ["OH_Barley"] = "Barley", ["OH_BarleyFlour"] = "BarleyFlour",
            ["OH_Flax"] = "Flax", ["OH_Ooze_Barrel"] = "Ooze", ["OH_Onions"] = "Onion", ["OH_Guck_Barrel"] = "Guck",
            ["OH_Egg_Basket"] = "ChickenEgg", ["OH_JotunPuffs_Basket"] = "MushroomJotunPuffs", ["OH_Magecap"] = "MushroomMagecap",
            ["OH_RoyalJelly"] = "RoyalJelly", ["OH_Sap_Barrel"] = "Sap", ["OH_Fiddlehead_Basket"] = "Fiddleheadfern",
            ["OH_SmokePuffs_Basket"] = "MushroomSmokePuff", ["OH_Vineberries"] = "Vineberry", ["OH_Volture_Eggs"] = "VoltureEgg",
            ["OH_Bukeberries"] = "Pukeberries", ["OH_Bzerker_Mushrooms"] = "MushroomBzerker", ["OH_Kale"] = "Kale",
            ["OH_Poteitr"] = "Poteitr", ["OH_Oats"] = "Oat", ["OH_LingonBerries"] = "Lingonberry",
        };

        /// <summary>Overridden OH_* prefab -> its dedicated item prefab name.</summary>
        internal static readonly Dictionary<string, string> OverriddenOdin = new Dictionary<string, string>(StringComparer.Ordinal);

        private static bool _supplyRegistered;

        public static void BindConfig(ConfigFile config)
        {
            AllowEquipment = config.Bind("Supply Barrel", "Allow Weapons Tools And Armor", false,
                new ConfigDescription("Supply Barrel: off (default) = weapons, tools, torches, shields and armor cannot be stored (they belong on Weapon Racks and Armor Stands). On = any item can be stored.", null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true }));
            OverrideOdinBarrels = config.Bind("Supply Barrel", "Override OdinsFoodBarrels Barrels", true,
                new ConfigDescription("When OdinsFoodBarrels is installed: give its OH_* food barrels the uniform 1x1 Supply Barrel look, mound and stencil label, and hide them from the Hammer. Placed barrels and their items stay.", null,
                    new ConfigurationManagerAttributes { IsAdminOnly = false }));
            HideLegacyBarrels = config.Bind("Supply Barrel", "Hide Legacy Specialized Barrels", true,
                new ConfigDescription("Hide the 23 older specialized sb_barrel_* barrels from the Hammer so only the single Supply Barrel is offered. Placed ones stay and keep their items.", null,
                    new ConfigurationManagerAttributes { IsAdminOnly = false }));
            HideLegacyBarrels.SettingChanged += (_, __) => HideFromHammer();
            OverrideOdinBarrels.SettingChanged += (_, __) => { OverrideOdin(true); HideFromHammer(); };
        }

        public static bool IsLegacySpecialized(BarrelDef def) =>
            def != null && def.Prefab != null && def.Prefab.StartsWith("sb_barrel_", StringComparison.Ordinal)
            && def.Prefab != Prefab && !def.IsWaterBarrel && !def.IsSupplyBarrel;

        // ------------------------------------------------------------ registration

        public static void RegisterSupplyBarrel(HashSet<string> registered, bool inMainScene)
        {
            if (_supplyRegistered || registered.Contains(Prefab)) { _supplyRegistered = true; }
            try
            {
                if (!Plugin.BarrelsByPrefab.TryGetValue(Prefab, out var rt)) return;
                if (!_supplyRegistered)
                {
                    string baseName = Plugin.OdinCarrotBarrel;
                    GameObject basePrefab = Plugin.FindOdinCarrotBarrel();
                    if (basePrefab != null && basePrefab.GetComponent<Container>() == null) basePrefab = null;
                    if (basePrefab == null) { baseName = "piece_chest_barrel"; basePrefab = PrefabManager.Instance.GetPrefab(baseName); }
                    if (basePrefab == null) { baseName = "piece_chest_wood"; basePrefab = PrefabManager.Instance.GetPrefab(baseName); }
                    if (basePrefab == null)
                    {
                        if (inMainScene) Plugin.Log?.LogError("Supply Barrel: no base container prefab found.");
                        return;
                    }
                    GameObject clone = PrefabManager.Instance.CreateClonedPrefab(Prefab, baseName);
                    if (clone == null) return;
                    var container = clone.GetComponent<Container>();
                    if (container == null) { Plugin.Log?.LogError("Supply Barrel: base has no Container."); return; }
                    container.m_width = Plugin.ColumnsOf(rt);
                    container.m_height = Plugin.RowsOf(rt);
                    container.m_name = DisplayName;
                    var piece = clone.GetComponent<Piece>();
                    if (piece != null)
                    {
                        piece.m_craftingStation = null;
                        piece.m_name = DisplayName;
                        piece.m_description = "Storage barrel that takes on whatever supply item you put in it. Holds one item type at a time.";
                        piece.m_enabled = rt.Enabled == null || rt.Enabled.Value;
                    }
                    UniformBarrel.Apply(clone);
                    if (baseName == Plugin.OdinCarrotBarrel) { try { Visuals.RemoveCarrots(clone); } catch (Exception) { } }
                    RemoveStaticFill(clone);
                    if (clone.GetComponent<BarrelContentsDisplay>() == null) clone.AddComponent<BarrelContentsDisplay>();

                    Sprite icon = BarrelIcons.Render(clone, DisplayName);
                    if (icon != null && piece != null) piece.m_icon = icon;
                    var cfg = new PieceConfig
                    {
                        Name = DisplayName,
                        Description = piece != null ? piece.m_description : "",
                        PieceTable = PieceTables.Hammer,
                        Category = Plugin.CategoryOf(rt.Def),
                        Icon = icon,
                        Enabled = rt.Enabled == null || rt.Enabled.Value,
                    };
                    cfg.CraftingStation = CraftingStations.Workbench;
                    cfg.AddRequirement("BronzeNails", 15, true);
                    cfg.AddRequirement("FineWood", 6, true);
                    if (!PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg)))
                    {
                        Plugin.Log?.LogError("Jotunn refused to add piece " + Prefab + ".");
                        return;
                    }
                    rt.PrefabObject = clone;
                    Plugin.ApplyPieceSettingsSafe(rt);
                    _supplyRegistered = true;
                    registered.Add(Prefab);
                    Plugin.Log?.LogInfo($"SupplyBarrels: registered {DisplayName} ({Prefab}), base {baseName}.");
                }
                if (inMainScene && rt.PrefabObject != null)
                {
                    try { PieceManager.Instance.RegisterPieceInPieceTable(rt.PrefabObject, PieceTables.Hammer, Plugin.CategoryOf(rt.Def)); }
                    catch (Exception e) { Plugin.Log?.LogWarning($"Late PieceTable registration note for {Prefab}: {e.Message}"); }
                }
            }
            catch (Exception e) { Plugin.Log?.LogError($"Failed to create {DisplayName}: {e}"); }
        }

        /// <summary>Removes a baked sb_visuals fill (legacy fills are rebuilt at runtime only when the barrel holds something).</summary>
        internal static void RemoveStaticFill(GameObject go)
        {
            var t = go.transform.Find("sb_visuals");
            if (t != null) { t.gameObject.SetActive(false); UnityEngine.Object.DestroyImmediate(t.gameObject); }
            WearGuard.Sync(go);
        }

        /// <summary>Legacy sb_barrel_* prefab: keep registered, strip baked fill, add runtime display, hide from Hammer.</summary>
        public static void PrepareLegacy(BarrelRuntime rt, GameObject clone)
        {
            if (rt == null || clone == null || !IsLegacySpecialized(rt.Def)) return;
            try
            {
                RemoveStaticFill(clone);
                if (clone.GetComponent<BarrelContentsDisplay>() == null) clone.AddComponent<BarrelContentsDisplay>();
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Legacy barrel prep failed for {rt.Def.Prefab}: {e.Message}"); }
        }

        // ------------------------------------------------------------ OdinsFoodBarrels override

        public static void OverrideOdin(bool inMainScene)
        {
            if (OverrideOdinBarrels != null && !OverrideOdinBarrels.Value) return;
            try
            {
                var candidates = new Dictionary<string, GameObject>(StringComparer.Ordinal);
                var scene = ZNetScene.instance;
                if (scene != null)
                    foreach (var p in scene.m_prefabs)
                        if (p != null && p.name.StartsWith("OH_", StringComparison.Ordinal)) candidates[p.name] = p;
                foreach (var kv in OdinBarrelItems)
                {
                    if (candidates.ContainsKey(kv.Key)) continue;
                    var p = Plugin.FindPrefabAnywhere(kv.Key);
                    if (p != null) candidates[kv.Key] = p;
                }
                int done = 0;
                foreach (var kv in candidates)
                {
                    var go = kv.Value;
                    if (go == null || OverriddenOdin.ContainsKey(kv.Key)) continue;
                    if (go.GetComponent<Container>() == null || go.GetComponent<Piece>() == null) continue;
                    // Known list, or any other OH_* container whose name says barrel/basket (future Odin barrels).
                    bool known = OdinBarrelItems.ContainsKey(kv.Key);
                    string lower = kv.Key.ToLowerInvariant();
                    if (!known && !(lower.Contains("barrel") || lower.Contains("basket"))) continue;
                    if (lower.Contains("seedbag") || lower.Contains("freezer") || lower.Contains("shelf")) continue;
                    try
                    {
                        UniformBarrel.Apply(go);
                        try { Visuals.RemoveCarrots(go); } catch (Exception) { }
                        RemoveStaticFill(go);
                        // Hide any fill meshes OdinsFoodBarrels put on the barrel that are not part of the body (already hidden by UniformBarrel).
                        if (go.GetComponent<BarrelContentsDisplay>() == null) go.AddComponent<BarrelContentsDisplay>();
                        string item = known ? OdinBarrelItems[kv.Key] : null;
                        OverriddenOdin[kv.Key] = item ?? "";
                        done++;
                    }
                    catch (Exception e) { Plugin.Log?.LogWarning($"OdinsFoodBarrels override failed for {kv.Key}: {e.Message}"); }
                }
                if (done > 0) Plugin.Log?.LogInfo($"SupplyBarrels: overrode {done} OdinsFoodBarrels barrels with the uniform 1x1 barrel (main={inMainScene}).");
                HideFromHammer();
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"OdinsFoodBarrels override skipped: {e.Message}"); }
        }

        // ------------------------------------------------------------ hammer hiding

        internal static bool ShouldHide(GameObject pieceGo)
        {
            if (pieceGo == null) return false;
            string n = pieceGo.name;
            if (n.StartsWith("OH_", StringComparison.Ordinal))
                return OverriddenOdin.ContainsKey(n) && (OverrideOdinBarrels == null || OverrideOdinBarrels.Value);
            if (HideLegacyBarrels != null && !HideLegacyBarrels.Value) return false;
            if (!Plugin.BarrelsByPrefab.TryGetValue(n, out var rt)) return false;
            return IsLegacySpecialized(rt.Def);
        }

        public static void HideFromHammer()
        {
            try
            {
                foreach (var rt in Plugin.BarrelsByPrefab.Values)
                {
                    if (!IsLegacySpecialized(rt.Def)) continue;
                    bool hide = HideLegacyBarrels == null || HideLegacyBarrels.Value;
                    var go = rt.PrefabObject;
                    var piece = go != null ? go.GetComponent<Piece>() : null;
                    if (piece != null && hide) piece.m_enabled = false;
                    else if (piece != null && rt.Enabled != null) piece.m_enabled = rt.Enabled.Value;
                }
                foreach (var kv in OverriddenOdin)
                {
                    var go = Plugin.FindPrefabAnywhere(kv.Key);
                    var piece = go != null ? go.GetComponent<Piece>() : null;
                    if (piece != null && (OverrideOdinBarrels == null || OverrideOdinBarrels.Value)) piece.m_enabled = false;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Hiding legacy barrels failed: {e.Message}"); }
        }

        // ------------------------------------------------------------ item rules

        private static readonly HashSet<ItemDrop.ItemData.ItemType> Gear = new HashSet<ItemDrop.ItemData.ItemType>
        {
            ItemDrop.ItemData.ItemType.OneHandedWeapon, ItemDrop.ItemData.ItemType.TwoHandedWeapon,
            ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft, ItemDrop.ItemData.ItemType.Bow, ItemDrop.ItemData.ItemType.Shield,
            ItemDrop.ItemData.ItemType.Helmet, ItemDrop.ItemData.ItemType.Chest, ItemDrop.ItemData.ItemType.Legs,
            ItemDrop.ItemData.ItemType.Shoulder, ItemDrop.ItemData.ItemType.Tool, ItemDrop.ItemData.ItemType.Torch,
            ItemDrop.ItemData.ItemType.Utility, ItemDrop.ItemData.ItemType.Hands, ItemDrop.ItemData.ItemType.Attach_Atgeir,
        };

        public static string KeyOf(ItemDrop.ItemData item)
        {
            var n = BarrelLookup.ItemPrefabName(item);
            if (string.IsNullOrEmpty(n)) n = item?.m_shared?.m_name;
            return n ?? "";
        }

        /// <summary>First stored item in a barrel inventory (null if empty).</summary>
        public static ItemDrop.ItemData FirstItem(Inventory inv)
        {
            if (inv == null) return null;
            foreach (var it in inv.GetAllItems()) if (it != null && it.m_shared != null) return it;
            return null;
        }

        public static int TotalCount(Inventory inv)
        {
            int n = 0;
            if (inv == null) return 0;
            foreach (var it in inv.GetAllItems()) if (it != null) n += Mathf.Max(1, it.m_stack);
            return n;
        }

        /// <summary>Supply Barrel rule. Sets message when rejected.</summary>
        public static bool SupplyAllowed(Inventory inv, ItemDrop.ItemData item, out string message)
        {
            message = null;
            if (item == null || item.m_shared == null) return true;
            // Optional config list: "auto" = any barrelable item; otherwise only the listed item prefab names.
            if (Plugin.BarrelsByPrefab.TryGetValue(Prefab, out var rt) && rt.AllowedSet != null && rt.AllowedSet.Count > 0
                && !rt.AllowedSet.Contains("auto") && !rt.AllowedSet.Contains("*"))
            {
                var pn = KeyOf(item);
                if (!rt.AllowedSet.Contains(pn) && !rt.AllowedSet.Contains(item.m_shared.m_name ?? ""))
                {
                    message = $"{StencilLabels.LocalizedName(item, null, pn)} cannot be stored in the Supply Barrel";
                    return false;
                }
            }
            // Tar Coating and similar mods can retag Tar as a Tool/Utility/weapon. Classic barrel
            // supplies stay allowed even when their item type was changed to gear.
            bool classicSupply = Plugin.IsDefinedSupplyItem(KeyOf(item), item.m_shared.m_name);
            if (!classicSupply && (AllowEquipment == null || !AllowEquipment.Value) && Gear.Contains(item.m_shared.m_itemType))
            {
                message = $"{StencilLabels.LocalizedName(item, null, KeyOf(item))} cannot be stored in a Supply Barrel (weapons, tools and armor go on racks and stands)";
                return false;
            }
            var first = FirstItem(inv);
            if (first == null) return true;
            string a = KeyOf(first), b = KeyOf(item);
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
            if (first.m_shared.m_name == item.m_shared.m_name) return true;
            message = $"This barrel is holding {StencilLabels.LocalizedName(first, null, a)}. Empty it first to store another item.";
            return false;
        }
    }

    /// <summary>Runtime display for sb_barrel_supply, legacy sb_barrel_* and overridden OH_* barrels.</summary>
    public class BarrelContentsDisplay : MonoBehaviour
    {
        private static readonly List<BarrelContentsDisplay> Live = new List<BarrelContentsDisplay>();
        private Container _container;
        private Inventory _inventory;
        private Action _handler;
        private string _signature;
        private float _poll;
        private bool _ghost;
        private ZNetView _nview;
        private string _prefabName;
        private string _shownKey;
        private GameObject _fill;

        private bool IsPreview()
        {
            try { return _nview == null || !_nview.IsValid() || _nview.GetZDO() == null; }
            catch (Exception) { return false; }
        }

        private void Awake()
        {
            try
            {
                _container = GetComponent<Container>();
                _nview = GetComponent<ZNetView>();
                _prefabName = BarrelLookup.PrefabNameOf(this);
                _ghost = IsPreview();
                if (_ghost) { ClearFill(); StencilLabels.Hide(gameObject); return; }
                Live.Add(this);
                Hook();
                Refresh();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Barrel display Awake failed (ignored): {e}"); }
        }

        private void Start()
        {
            if (_ghost && !Recheck()) return;
            try { Hook(); Refresh(); } catch (Exception) { }
        }

        private void OnDestroy()
        {
            try
            {
                Live.Remove(this);
                if (_inventory != null && _handler != null) _inventory.m_onChanged -= _handler;
            }
            catch (Exception) { }
        }

        private bool Recheck()
        {
            if (!_ghost || IsPreview()) return false;
            _ghost = false;
            if (!Live.Contains(this)) Live.Add(this);
            _signature = null;
            return true;
        }

        private void Update()
        {
            if (_ghost && !Recheck()) return;
            _poll += Time.deltaTime;
            if (_poll < 0.5f) return;
            _poll = 0f;
            OnChanged();
        }

        private void Hook()
        {
            if (_container == null) _container = GetComponent<Container>();
            if (_container == null) return;
            var inv = _container.GetInventory();
            if (inv == null || ReferenceEquals(inv, _inventory)) return;
            if (_inventory != null && _handler != null) _inventory.m_onChanged -= _handler;
            _inventory = inv;
            _handler = OnChanged;
            inv.m_onChanged += _handler;
        }

        private void OnChanged()
        {
            try { Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Barrel display refresh failed: {e.Message}"); }
        }

        internal void RefreshFromLoad()
        {
            if (_ghost && !Recheck()) return;
            try { Hook(); _signature = null; Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Barrel load refresh failed: {e.Message}"); }
        }

        internal static void RefreshAll()
        {
            foreach (var d in Live.ToArray())
            {
                if (d == null) continue;
                d._signature = null;
                d.OnChanged();
            }
        }

        private bool IsSupply => _prefabName == DynamicBarrel.Prefab;

        /// <summary>Dedicated item of a legacy/Odin barrel (null for the dynamic Supply Barrel).</summary>
        private string DedicatedItem()
        {
            if (IsSupply) return null;
            if (_prefabName != null && DynamicBarrel.OverriddenOdin.TryGetValue(_prefabName, out var odin))
                return string.IsNullOrEmpty(odin) ? null : odin;
            if (_prefabName != null && Plugin.BarrelsByPrefab.TryGetValue(_prefabName, out var rt)) return rt.Def.Item;
            return null;
        }

        private void Refresh()
        {
            if (_ghost) return;
            if (_inventory == null) Hook();
            if (_inventory == null) return;
            var first = DynamicBarrel.FirstItem(_inventory);
            int total = DynamicBarrel.TotalCount(_inventory);
            bool filled = first != null && total >= 1;
            string key = filled ? DynamicBarrel.KeyOf(first) : "";
            bool show = Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value;
            float scale = Plugin.VisualScale != null ? Plugin.VisualScale.Value : 1f;
            string sig = $"{filled}|{key}|{show}|{scale:0.###}";
            if (sig == _signature) return;
            _signature = sig;
            try
            {
                // Hover name for the dynamic barrel.
                if (IsSupply && _container != null)
                    _container.m_name = filled ? $"{DynamicBarrel.DisplayName} ({StencilLabels.LocalizedName(first, null, key)})" : $"{DynamicBarrel.DisplayName} (Empty)";

                // Stencil: dynamic barrel only when filled; legacy/Odin barrels always show their dedicated item
                // (or whatever they hold if the dedicated item is unknown).
                string labelKey = key;
                ItemDrop.ItemData labelItem = first;
                GameObject labelPrefab = filled ? ResolvePrefab(first, key) : null;
                if (!filled && !IsSupply)
                {
                    string ded = DedicatedItem();
                    if (!string.IsNullOrEmpty(ded))
                    {
                        labelPrefab = Plugin.FindItemPrefab(ded);
                        if (labelPrefab != null) { labelKey = labelPrefab.name; labelItem = labelPrefab.GetComponent<ItemDrop>()?.m_itemData; }
                    }
                }
                if (!string.IsNullOrEmpty(labelKey) && (filled || !IsSupply)) StencilLabels.Show(gameObject, labelKey, labelItem, labelPrefab);
                else StencilLabels.Hide(gameObject);

                // Top-fill mound: full mound as soon as there is at least 1 item.
                if (filled && show)
                {
                    var prefab = ResolvePrefab(first, key);
                    if (prefab == null) { ClearFill(); return; }
                    if (_shownKey != key || _fill == null)
                    {
                        ClearFill();
                        BuildFill(prefab, key, scale);
                        _shownKey = key;
                    }
                    if (_fill != null && !_fill.activeSelf) _fill.SetActive(true);
                }
                else ClearFill();
            }
            finally { WearGuard.Sync(gameObject); }
        }

        private static GameObject ResolvePrefab(ItemDrop.ItemData item, string key)
        {
            if (item != null && item.m_dropPrefab != null) return item.m_dropPrefab;
            return string.IsNullOrEmpty(key) ? null : Plugin.FindItemPrefab(key);
        }

        private void ClearFill()
        {
            if (_fill != null) { _fill.name = "sb_visuals_old"; _fill.SetActive(false); Destroy(_fill); _fill = null; }
            var old = transform.Find("sb_visuals");
            if (old != null) { old.gameObject.name = "sb_visuals_old"; old.gameObject.SetActive(false); Destroy(old.gameObject); }
            _shownKey = null;
        }

        private void BuildFill(GameObject itemPrefab, string key, float scale)
        {
            try
            {
                bool sheaf = Visuals.IsSheafItem(key);
                bool liquid = Visuals.IsLiquidFillItem(key);
                if (string.Equals(key, "rice", StringComparison.OrdinalIgnoreCase))
                    Visuals.AddRiceFill(gameObject, itemPrefab, scale, true);
                else if (Visuals.IsOatItem(key))
                    Visuals.AddOatFill(gameObject, itemPrefab, scale, true);
                else if (sheaf)
                    Visuals.AddSheafFill(gameObject, itemPrefab, scale, key);
                else
                    Visuals.AddItemPile(gameObject, itemPrefab, scale, true, key);
                var t = transform.Find("sb_visuals");
                if (t == null) return;
                _fill = t.gameObject;
                if (liquid || _fill.transform.Find("sb_liquid_surface") != null) return;
                // Upright barley/flax sheaves set their own height (tops ~0.10-0.14 m above the rim).
                // Rice and oats already sit flush on their grain beds.
                if (!sheaf && !string.Equals(key, "rice", StringComparison.OrdinalIgnoreCase) && !Visuals.IsOatItem(key))
                    Visuals.RaiseMoundAboveRim(gameObject, _fill);
                if (Visuals.IsCornItem(key))
                    Visuals.RaiseCornMound(gameObject, _fill);
                Visuals.ClampFillToBarrel(gameObject, _fill);
                if (!sheaf) Visuals.SeatFillBed(gameObject, _fill, key);
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Barrel fill for {key} failed: {e.Message}"); }
        }
    }

    /// <summary>Keeps hidden legacy/Odin barrels out of the build menu even if another mod re-enables them.</summary>
    [HarmonyPatch(typeof(PieceTable), nameof(PieceTable.UpdateAvailable))]
    internal static class BarrelContents_PieceTable_UpdateAvailable
    {
        private static void Prefix(PieceTable __instance)
        {
            try
            {
                if (__instance?.m_pieces == null) return;
                foreach (var go in __instance.m_pieces)
                {
                    if (!DynamicBarrel.ShouldHide(go)) continue;
                    var p = go.GetComponent<Piece>();
                    if (p != null && p.m_enabled) p.m_enabled = false;
                }
            }
            catch (Exception) { }
        }
    }

    [HarmonyPatch(typeof(ZNetScene), "Awake")]
    internal static class BarrelContents_ZNetScene_Awake
    {
        private static void Postfix()
        {
            try { DynamicBarrel.OverrideOdin(true); } catch (Exception e) { Plugin.Log?.LogWarning("Odin override after ZNetScene.Awake failed: " + e.Message); }
        }
    }


    /// <summary>Hover text for the dynamic Supply Barrel: "Supply Barrel (Empty)" or "Supply Barrel (<item>)",
    /// without the vanilla extra " (empty)" suffix.</summary>
    [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
    internal static class SupplyBarrel_GetHoverText
    {
        private static bool Prefix(Container __instance, ref string __result)
        {
            try
            {
                if (__instance == null || BarrelLookup.PrefabNameOf(__instance) != DynamicBarrel.Prefab) return true;
                var inv = __instance.GetInventory();
                var first = DynamicBarrel.FirstItem(inv);
                string name = first == null
                    ? $"{DynamicBarrel.DisplayName} (Empty)"
                    : $"{DynamicBarrel.DisplayName} ({StencilLabels.LocalizedName(first, null, DynamicBarrel.KeyOf(first))})";
                __instance.m_name = name;
                try
                {
                    if (__instance.m_checkGuardStone && !PrivateArea.CheckAccess(__instance.transform.position, 0f, false, false))
                    {
                        __result = Localization.instance.Localize(name + "\n$piece_noaccess");
                        return false;
                    }
                }
                catch (Exception) { }
                string text = name + "\n[<color=yellow><b>$KEY_Use</b></color>] $piece_container_open $msg_stackall_hover";
                __result = Localization.instance != null ? Localization.instance.Localize(text) : text;
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning("Supply Barrel hover text failed: " + e.Message);
                return true;
            }
        }
    }
}
