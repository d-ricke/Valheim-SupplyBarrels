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
    /// <summary>One banquet table: a vanilla table prefab turned into a food-only container whose slots scale with its tabletop.</summary>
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
    /// piece_blackmarble_table) with a Container added. Slot grids scale with the tabletop surface area, only food
    /// that players can eat may be stored, and every stored stack is shown standing on the tabletop in its slot.
    /// </summary>
    internal static class BanquetTables
    {
        public const string AutoAllowed = "auto";

        public static readonly List<BanquetTableDef> Definitions = new List<BanquetTableDef>
        {
            // Wiki sizes (m): Table 2.5 x 1.2 top, Round table 2.5 diameter, Long heavy table ~4 x 2, Black marble table ~3 x 2.
            new BanquetTableDef { Prefab = "sb_banquet_table", DisplayName = "Banquet Table", BasePrefab = "piece_table",
                Columns = 4, Rows = 2, Round = false, DefaultCosts = "FineWood:6:True", Station = CraftingStations.Workbench,
                Description = "A banquet table for serving food. Holds 8 dishes (4x2) and shows them on the tabletop. Only food you can eat." },
            new BanquetTableDef { Prefab = "sb_banquet_table_round", DisplayName = "Round Banquet Table", BasePrefab = "piece_table_round",
                Columns = 3, Rows = 3, Round = true, DefaultCosts = "FineWood:10:True,Tar:2:True,IronNails:20:True", Station = CraftingStations.Workbench,
                Description = "A round banquet table for serving food. Holds 9 dishes (3x3, one in the centre) and shows them on the tabletop. Only food you can eat." },
            new BanquetTableDef { Prefab = "sb_banquet_table_oak", DisplayName = "Long Banquet Table", BasePrefab = "piece_table_oak",
                Columns = 8, Rows = 2, Round = false, DefaultCosts = "FineWood:20:True,Tar:2:True,IronNails:20:True", Station = CraftingStations.Workbench,
                Description = "A long heavy banquet table for serving food. Holds 16 dishes (8x2) and shows them on the tabletop. Only food you can eat." },
            new BanquetTableDef { Prefab = "sb_banquet_table_blackmarble", DisplayName = "Black Marble Banquet Table", BasePrefab = "piece_blackmarble_table",
                Columns = 6, Rows = 2, Round = false, DefaultCosts = "BlackMarble:6:True,Copper:3:True", Station = CraftingStations.Stonecutter,
                Description = "A black marble banquet table for serving food. Holds 12 dishes (6x2) and shows them on the tabletop. Only food you can eat." },
        };

        public static BanquetTableDef DefOf(BarrelRuntime rt) =>
            rt?.Def != null && rt.Def.IsBanquetTable ? Definitions.FirstOrDefault(d => d.Prefab == rt.Def.Prefab) : null;

        // ---- edible-food filter ----

        /// <summary>
        /// True only for food a player can eat: the game itself only lets players consume ItemType.Consumable
        /// (Humanoid.CanConsumeItem), and food is a consumable that gives health, stamina or eitr.
        /// Meads/potions and Bukeperries are Consumable but have no food values; raw ingredients, seeds and gear
        /// are not Consumable. Works for vanilla, BoneAppetit, Valharvest and other cooking mods alike.
        /// </summary>
        public static bool IsEdiblePlayerFood(ItemDrop.ItemData item)
        {
            if (item == null || item.m_shared == null) return false;
            var s = item.m_shared;
            if (s.m_itemType != ItemDrop.ItemData.ItemType.Consumable) return false;
            return s.m_food > 0f || s.m_foodStamina > 0f || s.m_foodEitr > 0f;
        }

        public static bool IsAuto(string raw)
        {
            var t = (raw ?? "").Trim();
            return t.Length == 0 || t == "*" || t.Equals(AutoAllowed, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Banquet tables accept edible food; if Allowed Items is a list, only edible food on that list.</summary>
        public static bool Allowed(BarrelRuntime rt, ItemDrop.ItemData item)
        {
            if (!IsEdiblePlayerFood(item)) return false;
            Plugin.RefreshAllowed(rt);
            if (rt.AllowedSet.Count == 0) return true;
            var name = BarrelLookup.ItemPrefabName(item);
            return name != null && rt.AllowedSet.Contains(name);
        }

        public static void RefreshAllowed(BarrelRuntime rt)
        {
            var raw = rt.AllowedItems?.Value ?? "";
            if (IsAuto(raw))
            {
                rt.AllowedRaw = raw;
                rt.AllowedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // empty = any edible food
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

            if (inMainScene)
            {
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.Category); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Late PieceTable registration note for {def.Prefab}: {e.Message}"); }
            }
            Plugin.Log?.LogInfo($"{def.DisplayName} registered (base: {def.BasePrefab}, {container.m_width}x{container.m_height}).");
            return true;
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

    /// <summary>Per placed banquet table: rebuilds the food shown on the tabletop when the inventory changes or loads.</summary>
    public class BanquetTableVisuals : MonoBehaviour
    {
        public const string HolderName = "sb_banquet_display";
        private const float EdgeMargin = 0.08f;     // keep food this far inside the tabletop edge (metres)
        private const float CellFill = 0.82f;       // max food footprint as a fraction of its slot cell
        private const float MinFill = 0.45f;        // tiny foods are scaled up to at least this fraction of the cell
        private const float MaxFoodHeight = 0.45f;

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
            float cellW = (maxX - minX) / cols;
            float cellD = (maxZ - minZ) / rows;
            float cx = (minX + maxX) * 0.5f, cz = (minZ + maxZ) * 0.5f;

            foreach (var it in stacks)
            {
                try
                {
                    int gx = Mathf.Clamp(it.m_gridPos.x, 0, cols - 1);
                    int gy = Mathf.Clamp(it.m_gridPos.y, 0, rows - 1);
                    float x = minX + (gx + 0.5f) * cellW;
                    float z = maxZ - (gy + 0.5f) * cellD; // inventory row 0 = far side of the table
                    float cell = Mathf.Min(cellW, cellD);

                    if (_round)
                    {
                        // Fit the grid into the circle: shrink the square layout so its corner cells stay on the tabletop.
                        float radius = Mathf.Min(maxX - minX, maxZ - minZ) * 0.5f;
                        float hx = (cols - 1) * 0.5f * cellW, hz = (rows - 1) * 0.5f * cellD;
                        float corner = Mathf.Sqrt(hx * hx + hz * hz);
                        float k = corner > 1e-4f ? Mathf.Min(1f, radius * 0.72f / corner) : 1f;
                        x = cx + (x - cx) * k;
                        z = cz + (z - cz) * k;
                        cell *= Mathf.Max(k, 0.6f);
                    }

                    var prefab = it.m_dropPrefab;
                    if (prefab == null && ObjectDB.instance != null)
                        prefab = ObjectDB.instance.GetItemPrefab(BarrelLookup.ItemPrefabName(it) ?? "");
                    if (prefab == null) continue;
                    PlaceFood(prefab, holder, x, topY, z, cell, mul, gx + gy * cols);
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"Banquet table: could not show food: {e.Message}"); }
            }
        }

        private void PlaceFood(GameObject prefab, Transform holder, float x, float topY, float z, float cell, float mul, int index)
        {
            var vis = Visuals.MakeVisual(prefab, holder);
            if (vis == null) return;
            vis.name = "sb_banquet_visual";
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;
            var toHolder = holder.worldToLocalMatrix;
            if (!Visuals.TryGetLocalBounds(vis, toHolder, out var b))
            {
                UnityEngine.Object.Destroy(vis);
                return;
            }

            float yaw = ((index * 47) % 23) - 11; // -11..+11 degrees, fixed per slot so it doesn't jump on refresh
            vis.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            float target = Mathf.Max(0.05f, cell * CellFill);
            float foot = Mathf.Max(b.size.x, b.size.z);
            float scale = 1f;
            if (foot > target) scale = target / foot;
            else if (foot > 1e-4f && foot < cell * MinFill) scale = (cell * MinFill) / foot;
            if (b.size.y * scale > MaxFoodHeight && b.size.y > 1e-4f) scale = MaxFoodHeight / b.size.y;
            scale *= mul;
            vis.transform.localScale = vis.transform.localScale * scale;

            if (!Visuals.TryGetLocalBounds(vis, toHolder, out b)) { UnityEngine.Object.Destroy(vis); return; }
            vis.transform.localPosition += new Vector3(x - b.center.x, topY - b.min.y, z - b.center.z);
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
