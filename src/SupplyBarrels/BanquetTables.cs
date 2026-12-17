using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>One banquet table: a vanilla table prefab turned into a container whose slots scale with its tabletop.</summary>
    internal sealed class BanquetTableDef
    {
        public string Prefab;
        public string DisplayName;
        public string BasePrefab;
        public int Columns;
        public int Rows;
        public bool Round;
        public string DefaultCosts;
        public string Station;      // Jotunn CraftingStations name
        public string Description;
    }

    /// <summary>
    /// Banquet Tables (sb_banquet_*): clones of vanilla tables (piece_table, piece_table_round, piece_table_oak,
    /// piece_blackmarble_table) with a Container added. Slot grids scale with the tabletop surface area, any item may be
    /// stored (unless Allowed Items lists specific items), and every stored stack is shown on the tabletop in its slot:
    /// a loose, jittered hex-grid layout with clusters of small items so the table looks abundant.
    /// </summary>
    internal static class BanquetTables
    {
        public const string AutoAllowed = "auto";

        public static readonly List<BanquetTableDef> Definitions = new List<BanquetTableDef>
        {
            // Wiki sizes (m): Table 2.5 x 1.2 top, Round table 2.5 diameter, Long heavy table ~4 x 2, Black marble table ~3 x 2.
            new BanquetTableDef { Prefab = "sb_banquet_table", DisplayName = "Banquet Table", BasePrefab = "piece_table",
                Columns = 4, Rows = 4, Round = false, DefaultCosts = "FineWood:6:True", Station = CraftingStations.Workbench,
                Description = "A banquet table for serving. Holds 16 items (4x4) and shows them on the tabletop in a loose spread." },
            new BanquetTableDef { Prefab = "sb_banquet_table_round", DisplayName = "Round Banquet Table", BasePrefab = "piece_table_round",
                Columns = 6, Rows = 4, Round = true, DefaultCosts = "FineWood:10:True,Tar:2:True,IronNails:20:True", Station = CraftingStations.Workbench,
                Description = "A round banquet table for serving. Holds 24 items (6x4) and shows them in rings spreading out from the centre of the tabletop." },
            new BanquetTableDef { Prefab = "sb_banquet_table_oak", DisplayName = "Long Banquet Table", BasePrefab = "piece_table_oak",
                Columns = 8, Rows = 4, Round = false, DefaultCosts = "FineWood:20:True,Tar:2:True,IronNails:20:True", Station = CraftingStations.Workbench,
                Description = "A long heavy banquet table for serving. Holds 32 items (8x4) and shows them on the tabletop in a loose spread." },
            new BanquetTableDef { Prefab = "sb_banquet_table_blackmarble", DisplayName = "Black Marble Banquet Table", BasePrefab = "piece_blackmarble_table",
                Columns = 6, Rows = 4, Round = false, DefaultCosts = "BlackMarble:6:True,Copper:3:True", Station = CraftingStations.Stonecutter,
                Description = "A black marble banquet table for serving. Holds 24 items (6x4) and shows them on the tabletop in a loose spread." },
        };

        // Slot grids of the first banquet-table build. A saved config that still has exactly these is moved to the new defaults once.
        internal static readonly Dictionary<string, Vector2Int> PreviousDefaultSizes = new Dictionary<string, Vector2Int>(StringComparer.Ordinal)
        {
            { "sb_banquet_table", new Vector2Int(4, 2) },
            { "sb_banquet_table_round", new Vector2Int(3, 3) },
            { "sb_banquet_table_oak", new Vector2Int(8, 2) },
            { "sb_banquet_table_blackmarble", new Vector2Int(6, 2) },
        };

        public static BanquetTableDef DefOf(BarrelRuntime rt) =>
            rt?.Def != null && rt.Def.IsBanquetTable ? Definitions.FirstOrDefault(d => d.Prefab == rt.Def.Prefab) : null;

        // ---- allowed items ----

        /// <summary>"auto", "all", "*", blank: no list, anything may be placed.</summary>
        public static bool IsAuto(string raw)
        {
            var t = (raw ?? "").Trim();
            return t.Length == 0 || t == "*" || t.Equals(AutoAllowed, StringComparison.OrdinalIgnoreCase)
                || t.Equals("all", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Banquet tables accept any item; if Allowed Items is a list, only items on that list.</summary>
        public static bool Allowed(BarrelRuntime rt, ItemDrop.ItemData item)
        {
            if (item == null) return true;
            Plugin.RefreshAllowed(rt);
            if (rt.AllowedSet == null || rt.AllowedSet.Count == 0) return true;
            var name = BarrelLookup.ItemPrefabName(item);
            return name != null && rt.AllowedSet.Contains(name);
        }

        public static void RefreshAllowed(BarrelRuntime rt)
        {
            var raw = rt.AllowedItems?.Value ?? "";
            if (IsAuto(raw))
            {
                rt.AllowedRaw = raw;
                rt.AllowedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // empty = anything
                return;
            }
            if (raw == rt.AllowedRaw) return;
            rt.AllowedRaw = raw;
            rt.AllowedSet = new HashSet<string>(
                raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()),
                StringComparer.OrdinalIgnoreCase);
        }


        // ---- prefab ----

        private static GameObject FindPrefabAsset(string name, bool needPiece)
        {
            var go = PrefabManager.Instance.GetPrefab(name);
            if (go != null) return go;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (c == null || c.name != name || c.scene.IsValid()) continue;
                    if (needPiece && c.GetComponent<Piece>() == null) continue;
                    return c;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: search for {name} failed: {e.Message}"); }
            return null;
        }

        public static bool Register(BarrelRuntime rt, bool inMainScene)
        {
            var def = DefOf(rt);
            if (def == null) return false;
            GameObject basePrefab = FindPrefabAsset(def.BasePrefab, true);
            if (basePrefab == null)
            {
                if (inMainScene) Plugin.Log?.LogWarning($"Skipping {def.DisplayName}: vanilla table '{def.BasePrefab}' not found.");
                return false;
            }
            if (basePrefab.GetComponent<Piece>() == null || basePrefab.GetComponent<ZNetView>() == null)
            {
                Plugin.Log?.LogError($"{def.BasePrefab} has no Piece/ZNetView; cannot build {def.DisplayName}.");
                return false;
            }

            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(def.Prefab, basePrefab);
            if (clone == null) return false;

            var container = clone.GetComponent<Container>();
            if (container == null)
            {
                container = clone.AddComponent<Container>();
                // Borrow the wooden chest's inventory background and sounds so the table opens like a normal container.
                var chest = FindPrefabAsset("piece_chest_wood", false)?.GetComponent<Container>();
                if (chest != null)
                {
                    container.m_bkg = chest.m_bkg;
                    container.m_openEffects = chest.m_openEffects;
                    container.m_closeEffects = chest.m_closeEffects;
                }
                container.m_privacy = Container.PrivacySetting.Public;
            }
            container.m_width = Plugin.ColumnsOf(rt);
            container.m_height = Plugin.RowsOf(rt);
            container.m_name = def.DisplayName;
            container.m_open = null;
            container.m_closed = null;
            container.m_defaultItems = new DropTable();
            container.m_autoDestroyEmpty = false;

            var piece = clone.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_name = def.DisplayName;
                piece.m_description = def.Description;
                piece.m_enabled = rt.Enabled.Value;
            }

            try { BanquetTableVisuals.PreparePrefab(clone); }
            catch (Exception e) { Plugin.Log?.LogWarning($"{def.DisplayName}: display setup failed: {e.Message}"); }

            Sprite icon = BarrelIcons.Render(clone, def.DisplayName);
            if (icon == null && piece != null) icon = piece.m_icon;
            if (icon != null && piece != null) piece.m_icon = icon;

            var cfg = new PieceConfig
            {
                Name = def.DisplayName,
                Description = def.Description,
                PieceTable = PieceTables.Hammer,
                Category = Plugin.Category,
                Icon = icon,
                Enabled = rt.Enabled.Value,
                CraftingStation = def.Station,
            };
            foreach (var part in def.DefaultCosts.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var bits = part.Split(':');
                int amount = 1;
                if (bits.Length > 1) int.TryParse(bits[1].Trim(), out amount);
                cfg.AddRequirement(bits[0].Trim(), amount, true);
            }

            if (!PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg)))
            {
                Plugin.Log?.LogError($"Jotunn refused to add piece {def.Prefab}.");
                return false;
            }
            rt.PrefabObject = clone;
            Plugin.ApplyPieceSettingsSafe(rt);
            // Testing toggle: make the table free and station-free even if the cost settings could not be applied yet.
            var builtPiece = clone.GetComponent<Piece>();
            if (builtPiece != null) ApplyBuildRequirements(rt, builtPiece);

            if (inMainScene)
            {
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.Category); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Late PieceTable registration note for {def.Prefab}: {e.Message}"); }
            }
            Plugin.Log?.LogInfo($"{def.DisplayName} registered (base: {def.BasePrefab}, {container.m_width}x{container.m_height}).");
            return true;
        }

        /// <summary>
        /// Testing toggle [General] "Free Banquet Table Builds (Testing)": when true, clears the table's build requirements
        /// (m_resources = empty) and crafting station (null). Valheim's Player.HaveRequirements then treats the piece as known
        /// (no materials or station to have discovered) and buildable anywhere for free, and ConsumeResources takes nothing.
        /// When false, the normal costs (from the table's Crafting Costs setting, applied by Plugin.ApplyCraftingCosts just before)
        /// are kept and the crafting station is restored from the vanilla table it was cloned from (Workbench, or Stonecutter
        /// for the Black Marble Banquet Table).
        /// </summary>
        public static void ApplyBuildRequirements(BarrelRuntime rt, Piece piece)
        {
            var def = DefOf(rt);
            if (def == null || piece == null) return;
            bool free = Plugin.FreeBanquetBuilds != null && Plugin.FreeBanquetBuilds.Value;
            // Remember the normal costs/station whenever the table is not free, so turning the toggle off restores them
            // even if the cost settings could not be re-applied (for example ObjectDB not loaded yet).
            if (piece.m_resources != null && piece.m_resources.Length > 0) rt.NormalResources = piece.m_resources;
            if (piece.m_craftingStation != null) rt.NormalStation = piece.m_craftingStation;
            Piece.Requirement[] reqs = free ? Array.Empty<Piece.Requirement>() : (rt.NormalResources ?? piece.m_resources);
            CraftingStation station = free ? null : (rt.NormalStation ?? NormalStation(def, piece));

            piece.m_resources = reqs;
            piece.m_craftingStation = station;
            // Keep any copies of the piece in step (same as Plugin.ApplyCraftingCosts does for costs).
            foreach (var other in Resources.FindObjectsOfTypeAll<Piece>())
            {
                if (other == null || other == piece || other.m_name != piece.m_name) continue;
                other.m_resources = reqs;
                other.m_craftingStation = station;
            }
        }

        private static CraftingStation NormalStation(BanquetTableDef def, Piece piece)
        {
            var basePiece = FindPrefabAsset(def.BasePrefab, true)?.GetComponent<Piece>();
            if (basePiece != null && basePiece.m_craftingStation != null) return basePiece.m_craftingStation;
            var stationPrefab = PrefabManager.Instance.GetPrefab(def.Station) ?? FindPrefabAsset(def.Station, false);
            var station = stationPrefab != null ? stationPrefab.GetComponent<CraftingStation>() : null;
            return station != null ? station : piece.m_craftingStation;
        }

        public static void RegisterAll(HashSet<string> registered, bool inMainScene)
        {
            foreach (var def in Definitions)
            {
                if (registered.Contains(def.Prefab)) continue;
                if (!Plugin.BarrelsByPrefab.TryGetValue(def.Prefab, out var rt)) continue;
                try
                {
                    if (Register(rt, inMainScene)) registered.Add(def.Prefab);
                }
                catch (Exception e) { Plugin.Log?.LogError($"Failed to create {def.DisplayName}: {e}"); }
            }
        }
    }


    /// <summary>Per placed banquet table: rebuilds the items shown on the tabletop when the inventory changes or loads.</summary>
    public class BanquetTableVisuals : MonoBehaviour
    {
        public const string HolderName = "sb_banquet_display";
        private const float EdgeMargin = 0.06f;     // keep items this far inside the tabletop edge (metres)
        private const float CellFill = 0.82f;       // previous per-item footprint as a fraction of its slot cell (bowls are 2x this)
        private const float MinFill = 0.45f;        // tiny items are scaled up to at least this fraction of the cell
        private const float MaxItemHeight = 0.45f;
        private const float Jitter = 0.10f;         // +/- this fraction of the slot spacing, deterministic per table + slot

        private enum Kind { Small, Medium, Dish, Other }

        private static readonly List<BanquetTableVisuals> Live = new List<BanquetTableVisuals>();

        private Container _container;
        private Inventory _inventory;
        private Action _handler;
        private Transform _holder;
        private string _signature;
        private float _pollTimer;
        private bool _measured;
        private Bounds _top;          // table bounds in the table root's local space
        private bool _round;

        public static void PreparePrefab(GameObject clone)
        {
            var old = clone.transform.Find(HolderName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var holder = new GameObject(HolderName);
            holder.layer = clone.layer;
            holder.transform.SetParent(clone.transform, false);
            if (clone.GetComponent<BanquetTableVisuals>() == null) clone.AddComponent<BanquetTableVisuals>();
        }

        private void Awake()
        {
            try
            {
                _container = GetComponent<Container>();
                Live.Add(this);
                Hook();
                Refresh();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Banquet table display Awake failed (ignored): {e}"); }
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

        private void Update()
        {
            // Safety net for changes that arrive without m_onChanged (e.g. remote sync while the table is open).
            _pollTimer += Time.deltaTime;
            if (_pollTimer < 1f) return;
            _pollTimer = 0f;
            OnChanged();
        }

        private void Hook()
        {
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
            catch (Exception e) { Plugin.Log?.LogWarning($"Banquet table display refresh failed: {e.Message}"); }
        }

        internal void RefreshFromLoad()
        {
            try { Hook(); Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Banquet table display load refresh failed: {e.Message}"); }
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

        private Transform Holder()
        {
            if (_holder != null) return _holder;
            _holder = transform.Find(HolderName);
            if (_holder == null)
            {
                var h = new GameObject(HolderName);
                h.layer = gameObject.layer;
                h.transform.SetParent(transform, false);
                _holder = h.transform;
            }
            return _holder;
        }

        private void Clear(Transform holder)
        {
            for (int i = holder.childCount - 1; i >= 0; i--)
            {
                var c = holder.GetChild(i);
                c.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(c.gameObject);
            }
        }

        private bool Measure()
        {
            if (_measured) return true;
            var rt = BarrelLookup.ForContainer(_container);
            var def = BanquetTables.DefOf(rt);
            _round = def != null && def.Round;

            // Measure only the table itself: temporarily ignore our display holder.
            var holder = Holder();
            bool holderActive = holder != null && holder.gameObject.activeSelf;
            if (holder != null) holder.gameObject.SetActive(false);
            bool ok;
            Bounds world;
            try { ok = Visuals.TryGetBounds(gameObject, out world); }
            finally { if (holder != null) holder.gameObject.SetActive(holderActive); }
            if (!ok) return false;
            _top = MeasureLocalBounds(gameObject, out var lb) ? lb : new Bounds(transform.InverseTransformPoint(world.center), world.size);
            _measured = true;
            return true;
        }

        /// <summary>Renderer bounds in the root's own local space (mesh corners transformed directly, so a rotated placed table measures correctly).</summary>
        private static bool MeasureLocalBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            var toLocal = go.transform.worldToLocalMatrix;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;
                if (!ActiveChain(mf.transform, go.transform)) continue;
                EncapsulateLocal(ref bounds, ref any, mf.sharedMesh.bounds, toLocal * mf.transform.localToWorldMatrix);
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || !smr.enabled) continue;
                if (!ActiveChain(smr.transform, go.transform)) continue;
                EncapsulateLocal(ref bounds, ref any, smr.sharedMesh.bounds, toLocal * smr.transform.localToWorldMatrix);
            }
            return any;
        }

        private static bool ActiveChain(Transform t, Transform root)
        {
            while (t != null)
            {
                if (!t.gameObject.activeSelf) return false;
                if (t == root) break;
                t = t.parent;
            }
            return true;
        }

        private static void EncapsulateLocal(ref Bounds total, ref bool any, Bounds local, Matrix4x4 m)
        {
            Vector3 c = local.center, e = local.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    c.x + ((i & 1) == 0 ? -e.x : e.x),
                    c.y + ((i & 2) == 0 ? -e.y : e.y),
                    c.z + ((i & 4) == 0 ? -e.z : e.z));
                var w = m.MultiplyPoint3x4(corner);
                if (!any) { total = new Bounds(w, Vector3.zero); any = true; }
                else total.Encapsulate(w);
            }
        }

        // ---- deterministic randomness ----

        /// <summary>
        /// Seed from the table's world position (rounded to cm), so the scatter is fixed for a placed table and
        /// identical after reloads and on every client. (ZDO ids are reassigned on load, so they are not used.)
        /// </summary>
        private uint TableSeed()
        {
            Vector3 p = transform.position;
            unchecked
            {
                uint h = 2166136261u;
                h = (h ^ (uint)Mathf.RoundToInt(p.x * 100f)) * 16777619u;
                h = (h ^ (uint)Mathf.RoundToInt(p.y * 100f)) * 16777619u;
                h = (h ^ (uint)Mathf.RoundToInt(p.z * 100f)) * 16777619u;
                return h;
            }
        }

        /// <summary>Deterministic value in [0, 1) from seed, slot and salt.</summary>
        private static float Hash01(uint seed, int slot, int salt)
        {
            unchecked
            {
                uint h = seed ^ 0x9E3779B9u;
                h ^= (uint)(slot + 1) * 0x85EBCA6Bu; h *= 0xC2B2AE35u; h ^= h >> 15;
                h ^= (uint)(salt + 1) * 0x27D4EB2Fu; h *= 0x165667B1u;
                h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        private static float Signed(uint seed, int slot, int salt) => Hash01(seed, slot, salt) * 2f - 1f;

        // ---- item categories ----

        private static readonly string[] DishWords =
        {
            "bowl", "plate", "platter", "stew", "soup", "pie", "salad", "porridge", "pudding", "feast", "meal", "dish",
            "ragout", "ragu", "curry", "pasta", "ramen", "roast", "skewer", "cake", "tart", "casserole", "chowder", "jambalaya",
            "risotto", "lasagna", "omelet", "omelette", "quiche", "tray", "platter", "gruel", "broth", "stuing", "sauce",
        };

        private static readonly string[] SmallWords =
        {
            "raspberry", "blueberry", "blueberr", "cloudberry", "cloudberr", "berry", "berries", "grape", "nut", "seed", "spice",
            "pepper", "raisin", "currant", "cranberr", "lingonberr", "juniper", "olive", "pea", "bean", "grain", "rice", "barley",
        };

        private static readonly string[] MediumWords =
        {
            "apple", "pear", "peach", "orange", "lemon", "lime", "plum", "apricot", "fig", "fruit", "carrot", "turnip", "onion",
            "mushroom", "egg", "sausage", "jerky", "bread", "meat", "fish", "cheese", "honey", "potato", "corn", "tomato",
            "garlic", "beet", "cabbage", "pepper", "neck", "tail", "lox", "serpent", "chicken", "cook", "drumstick", "wing",
            "haunch", "steak", "boar", "deer", "wolf", "hare", "piquant", "misthare", "seeker", "bug", "maggot", "larva",
        };

        private static bool ContainsAny(string s, string[] words)
        {
            foreach (var w in words) if (s.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Visual category of an item, from its prefab name, shared name and item type, with mesh size as a fallback.</summary>
        private static Kind Classify(ItemDrop.ItemData it, string prefabName, Bounds natural)
        {
            string shared = it?.m_shared?.m_name ?? "";
            string n = (prefabName ?? "") + " " + shared;
            var type = it?.m_shared != null ? it.m_shared.m_itemType : ItemDrop.ItemData.ItemType.None;

            // Gear keeps its natural tabletop look rather than being clustered or doubled.
            bool gear = type == ItemDrop.ItemData.ItemType.OneHandedWeapon || type == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                || type == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft || type == ItemDrop.ItemData.ItemType.Bow
                || type == ItemDrop.ItemData.ItemType.Shield || type == ItemDrop.ItemData.ItemType.Helmet
                || type == ItemDrop.ItemData.ItemType.Chest || type == ItemDrop.ItemData.ItemType.Legs
                || type == ItemDrop.ItemData.ItemType.Hands || type == ItemDrop.ItemData.ItemType.Shoulder
                || type == ItemDrop.ItemData.ItemType.Tool || type == ItemDrop.ItemData.ItemType.Torch
                || type == ItemDrop.ItemData.ItemType.Utility || type == ItemDrop.ItemData.ItemType.Attach_Atgeir;

            if (!gear && ContainsAny(n, DishWords)) return Kind.Dish;

            float foot = Mathf.Max(natural.size.x, natural.size.z);
            float height = natural.size.y;
            bool trophy = type == ItemDrop.ItemData.ItemType.Trophy || n.IndexOf("trophy", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!gear && !trophy)
            {
                if (ContainsAny(n, SmallWords)) return Kind.Small;
                if (ContainsAny(n, MediumWords)) return Kind.Medium;
            }
            if (gear || trophy) return Kind.Other;

            // Unknown items: go by the drop model's natural size (metres).
            if (foot > 1e-4f && foot <= 0.13f && height <= 0.16f) return Kind.Small;
            if (foot > 0.13f && foot <= 0.42f && height <= 0.40f) return Kind.Medium;
            return Kind.Other;
        }

        // ---- layout ----

        private struct Slot { public float X, Z; }

        private void Refresh()
        {
            if (_container == null) _container = GetComponent<Container>();
            if (_container == null) return;
            Hook();
            var holder = Holder();
            if (holder == null) return;

            bool show = Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value;
            float mul = Plugin.VisualScale != null ? Mathf.Clamp(Plugin.VisualScale.Value, 0.2f, 3f) : 1f;
            int cols = _inventory != null ? Mathf.Max(1, _inventory.GetWidth()) : 1;
            int rows = _inventory != null ? Mathf.Max(1, _inventory.GetHeight()) : 1;
            var stacks = new List<ItemDrop.ItemData>();
            if (show && _inventory != null)
                foreach (var it in _inventory.GetAllItems()) if (it != null) stacks.Add(it);

            string sig = mul.ToString("0.###") + "|" + cols + "x" + rows + "|" +
                         string.Join(",", stacks.Select(s => s.m_gridPos.x + ":" + s.m_gridPos.y + ":" + (BarrelLookup.ItemPrefabName(s) ?? "?")));
            if (sig == _signature) return;
            if (!Measure()) return;
            _signature = sig;
            Clear(holder);
            if (stacks.Count == 0) return;

            float topY = _top.max.y;
            float minX = _top.min.x + EdgeMargin, maxX = _top.max.x - EdgeMargin;
            float minZ = _top.min.z + EdgeMargin, maxZ = _top.max.z - EdgeMargin;
            if (maxX <= minX || maxZ <= minZ) { minX = _top.min.x; maxX = _top.max.x; minZ = _top.min.z; maxZ = _top.max.z; }

            uint seed = TableSeed();
            var slots = BuildLayout(cols, rows, minX, maxX, minZ, maxZ, seed, out float spacing);

            foreach (var it in stacks)
            {
                try
                {
                    int gx = Mathf.Clamp(it.m_gridPos.x, 0, cols - 1);
                    int gy = Mathf.Clamp(it.m_gridPos.y, 0, rows - 1);
                    int index = gx + gy * cols;
                    var slot = slots[index];

                    var prefab = it.m_dropPrefab;
                    if (prefab == null && ObjectDB.instance != null)
                        prefab = ObjectDB.instance.GetItemPrefab(BarrelLookup.ItemPrefabName(it) ?? "");
                    if (prefab == null) continue;
                    PlaceSlot(it, prefab, holder, slot.X, topY, slot.Z, spacing, mul, index, seed,
                              minX, maxX, minZ, maxZ);
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"Banquet table: could not show item: {e.Message}"); }
            }
        }

        /// <summary>
        /// Loose hex grid: slot centres on a grid whose odd rows (inventory row 0 = far side) are shifted by half a column,
        /// then every slot is nudged by up to +/-10% of the spacing. Everything stays inside the usable tabletop.
        /// On the round table the layout is fitted into the circular top.
        /// </summary>
        private Slot[] BuildLayout(int cols, int rows, float minX, float maxX, float minZ, float maxZ, uint seed, out float spacing)
        {
            var result = new Slot[cols * rows];
            float width = maxX - minX, depth = maxZ - minZ;
            float cx = (minX + maxX) * 0.5f, cz = (minZ + maxZ) * 0.5f;
            bool stagger = rows >= 2 && cols >= 2;

            // Which rows are offset by half a column.
            // 4 rows (all default banquet tables): the middle two rows (1 and 2), as Derek asked.
            // Other row counts: every other row, the usual staggered hex pattern.
            bool[] offset = new bool[rows];
            for (int gy = 0; gy < rows; gy++)
                offset[gy] = stagger && (rows == 4 ? (gy == 1 || gy == 2) : (gy % 2 == 1));

            if (!_round)
            {
                // Column pitch leaves half a column spare for the offset rows; both row types are then centred together.
                float pitchX = width / (cols + (stagger ? 0.5f : 0f));
                float pitchZ = depth / rows;
                spacing = Mathf.Min(pitchX, pitchZ);

                for (int gy = 0; gy < rows; gy++)
                {
                    float x0 = cx - pitchX * (cols - 1) * 0.5f - (stagger ? pitchX * 0.25f : 0f) + (offset[gy] ? pitchX * 0.5f : 0f);
                    float z = cz + pitchZ * (rows - 1) * 0.5f - gy * pitchZ;
                    for (int gx = 0; gx < cols; gx++)
                    {
                        int index = gx + gy * cols;
                        float x = x0 + gx * pitchX;
                        float zz = z;
                        x += Signed(seed, index, 1) * Jitter * pitchX;
                        zz += Signed(seed, index, 2) * Jitter * pitchZ;
                        float m = spacing * 0.3f;
                        x = Mathf.Clamp(x, minX + m, maxX - m);
                        zz = Mathf.Clamp(zz, minZ + m, maxZ - m);
                        result[index] = new Slot { X = x, Z = zz };
                    }
                }
                return result;
            }

            // Round table: concentric rings filled from the centre outward by slot index
            // (slot 0 in the centre, then a tight ring of 4, then rings of ~8, ~12, ... out to the safe rim).
            float radius = Mathf.Min(width, depth) * 0.5f;
            int n = cols * rows;
            var rings = RingCounts(n);
            int ringCount = rings.Count;           // ring 0 is the centre (1 slot)
            float outer = radius * 0.80f;          // outermost ring centres, leaving room for item size + jitter
            float ringStep = ringCount > 1 ? outer / (ringCount - 1) : outer;
            spacing = Mathf.Max(0.05f, ringStep);
            int idx = 0;
            for (int ring = 0; ring < ringCount && idx < n; ring++)
            {
                int inRing = rings[ring];
                float rr = ring * ringStep;
                float phase = Hash01(seed, 1000 + ring, 5) * Mathf.PI * 2f;
                for (int j = 0; j < inRing && idx < n; j++, idx++)
                {
                    float a = phase + j * Mathf.PI * 2f / inRing;
                    float x = cx + Mathf.Cos(a) * rr;
                    float zz = cz + Mathf.Sin(a) * rr;
                    x += Signed(seed, idx, 1) * Jitter * spacing;
                    zz += Signed(seed, idx, 2) * Jitter * spacing;
                    float dx = x - cx, dz = zz - cz;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float lim = radius * 0.84f;
                    if (d > lim && d > 1e-5f) { x = cx + dx * lim / d; zz = cz + dz * lim / d; }
                    result[idx] = new Slot { X = x, Z = zz };
                }
            }
            return result;
        }

        /// <summary>
        /// Slots per ring for any slot count: 1 centre, an inner ring of up to 4, then rings of 8, 12, 16 ...
        /// A short last ring is merged into the previous one when tiny, so the rim never looks sparse.
        /// </summary>
        internal static List<int> RingCounts(int n)
        {
            var rings = new List<int>();
            if (n <= 0) return rings;
            rings.Add(1);
            int left = n - 1;
            int cap = 4;
            while (left > 0)
            {
                int take = Mathf.Min(cap, left);
                rings.Add(take);
                left -= take;
                cap += cap == 4 ? 4 : 4;   // 4, 8, 12, 16 ...
            }
            if (rings.Count > 3 && rings[rings.Count - 1] < 3)
            {
                rings[rings.Count - 2] += rings[rings.Count - 1];
                rings.RemoveAt(rings.Count - 1);
            }
            return rings;
        }

        // ---- placement ----

        private void PlaceSlot(ItemDrop.ItemData it, GameObject prefab, Transform holder, float x, float topY, float z, float cell, float mul,
                               int index, uint seed, float minX, float maxX, float minZ, float maxZ)
        {
            // Measure the natural model once.
            var probe = Visuals.MakeVisual(prefab, holder);
            if (probe == null) return;
            probe.transform.localPosition = Vector3.zero;
            probe.transform.localRotation = Quaternion.identity;
            var toHolder = holder.worldToLocalMatrix;
            if (!Visuals.TryGetLocalBounds(probe, toHolder, out var natural))
            {
                UnityEngine.Object.Destroy(probe);
                return;
            }
            UnityEngine.Object.DestroyImmediate(probe);

            Kind kind = Classify(it, prefab.name, natural);
            int count;
            switch (kind)
            {
                case Kind.Small: count = Hash01(seed, index, 11) < 0.5f ? 5 : 6; break;
                case Kind.Medium: count = Hash01(seed, index, 12) < 0.5f ? 2 : 3; break;
                default: count = 1; break;
            }

            float foot = Mathf.Max(natural.size.x, natural.size.z);
            float prevTarget = Mathf.Max(0.05f, cell * CellFill);

            // Previous per-item scale (the old single-item fit), used as the reference for the 2x dishes.
            float prevScale = 1f;
            if (foot > prevTarget) prevScale = prevTarget / foot;
            else if (foot > 1e-4f && foot < cell * MinFill) prevScale = (cell * MinFill) / foot;
            if (natural.size.y * prevScale > MaxItemHeight && natural.size.y > 1e-4f) prevScale = MaxItemHeight / natural.size.y;

            float scale;
            if (kind == Kind.Dish)
            {
                scale = prevScale * 2f;
                // Don't swallow neighbouring slots: limit the footprint to ~1.7 slot spacings.
                float maxFoot = cell * 1.7f;
                if (foot * scale > maxFoot && foot > 1e-4f) scale = maxFoot / foot;
                if (natural.size.y * scale > MaxItemHeight * 1.6f && natural.size.y > 1e-4f) scale = MaxItemHeight * 1.6f / natural.size.y;
            }
            else if (count > 1)
            {
                // Each copy in a cluster is a bit smaller than a lone item so the pile fits its slot.
                float each = kind == Kind.Small ? cell * 0.42f : cell * 0.62f;
                scale = foot > 1e-4f ? each / foot : 1f;
                // keep tiny meshes from becoming invisible and huge meshes from dominating
                scale = Mathf.Clamp(scale, 0.35f, 3f);
                if (natural.size.y * scale > MaxItemHeight && natural.size.y > 1e-4f) scale = MaxItemHeight / natural.size.y;
            }
            else
            {
                scale = prevScale;
            }
            scale *= mul;

            float itemFoot = Mathf.Max(foot * scale, 0.02f);
            float spread = count >= 5 ? itemFoot * 0.62f : (count >= 2 ? itemFoot * 0.48f : 0f);
            float baseYaw = Signed(seed, index, 3) * 25f;
            float ringPhase = Hash01(seed, index, 4) * Mathf.PI * 2f;

            for (int k = 0; k < count; k++)
            {
                float ox = 0f, oz = 0f;
                if (count == 2)
                {
                    float a = ringPhase;
                    ox = Mathf.Cos(a) * spread; oz = Mathf.Sin(a) * spread;
                    if (k == 1) { ox = -ox; oz = -oz; }
                }
                else if (count == 3)
                {
                    float a = ringPhase + k * Mathf.PI * 2f / 3f;
                    ox = Mathf.Cos(a) * spread; oz = Mathf.Sin(a) * spread;
                }
                else if (count > 3)
                {
                    if (k == 0) { ox = 0f; oz = 0f; }
                    else
                    {
                        int around = count - 1;
                        float a = ringPhase + (k - 1) * Mathf.PI * 2f / around;
                        float rr = spread * (1f + Signed(seed, index, 20 + k) * 0.12f);
                        ox = Mathf.Cos(a) * rr; oz = Mathf.Sin(a) * rr;
                    }
                }

                float px = x + ox, pz = z + oz;
                // keep each copy on the tabletop
                float half = itemFoot * 0.5f;
                if (!_round)
                {
                    px = Mathf.Clamp(px, minX + half * 0.6f, maxX - half * 0.6f);
                    pz = Mathf.Clamp(pz, minZ + half * 0.6f, maxZ - half * 0.6f);
                }
                else
                {
                    float rcx = (minX + maxX) * 0.5f, rcz = (minZ + maxZ) * 0.5f;
                    float radius = Mathf.Min(maxX - minX, maxZ - minZ) * 0.5f;
                    float dx = px - rcx, dz = pz - rcz;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float lim = Mathf.Max(0f, radius - half * 0.6f);
                    if (d > lim && d > 1e-5f) { px = rcx + dx * lim / d; pz = rcz + dz * lim / d; }
                }

                var vis = Visuals.MakeVisual(prefab, holder);
                if (vis == null) continue;
                vis.name = "sb_banquet_visual";
                vis.transform.localPosition = Vector3.zero;
                float yaw = baseYaw + Signed(seed, index, 40 + k) * 40f;
                vis.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                vis.transform.localScale = vis.transform.localScale * scale;
                if (!Visuals.TryGetLocalBounds(vis, toHolder, out var b)) { UnityEngine.Object.Destroy(vis); continue; }
                // small lift per copy in a pile avoids coplanar z-fighting without visible floating
                float lift = k == 0 ? 0f : 0.002f * k;
                vis.transform.localPosition += new Vector3(px - b.center.x, topY + lift - b.min.y, pz - b.center.z);
            }
        }
    }

    [HarmonyPatch(typeof(Container), "Awake")]
    internal static class BanquetTable_Container_Awake
    {
        private static void Postfix(Container __instance)
        {
            try
            {
                var d = __instance != null ? __instance.GetComponent<BanquetTableVisuals>() : null;
                if (d != null) d.RefreshFromLoad();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Banquet table Container.Awake postfix failed (ignored): {e}"); }
        }
    }

    [HarmonyPatch(typeof(Container), "Load")]
    internal static class BanquetTable_Container_Load
    {
        private static void Postfix(Container __instance)
        {
            try
            {
                var d = __instance != null ? __instance.GetComponent<BanquetTableVisuals>() : null;
                if (d != null) d.RefreshFromLoad();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Banquet table Container.Load postfix failed (ignored): {e}"); }
        }
    }
}
