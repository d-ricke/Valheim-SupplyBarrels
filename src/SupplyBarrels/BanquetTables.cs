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
            // Stone Round Table: piece_table_round scaled to 1.30x radius, stone material, weapons only, count-based radial display.
            new BanquetTableDef { Prefab = StoneRoundTable.Prefab, DisplayName = "Stone Round Table", BasePrefab = "piece_table_round",
                Columns = 4, Rows = 3, Round = true, DefaultCosts = "Stone:25:True", Station = CraftingStations.Stonecutter,
                Description = "A grand carved stone round table that displays stored weapons radially. Weapons only." },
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
            // Stone Round Table: weapons only (in addition to any Allowed Items list).
            if (rt?.Def != null && rt.Def.Prefab == StoneRoundTable.Prefab && !StoneRoundTable.IsWeapon(item)) return false;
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
            bool stone = def.Prefab == StoneRoundTable.Prefab;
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

            if (stone)
            {
                try { StoneRoundTable.ScaleRadius(clone); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Stone Round Table: scaling failed: {e.Message}"); }
                StoneRoundTable.ApplyStoneMaterial(clone);
            }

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
            if (stone && icon != null) icon = StoneRoundTable.TintIcon(icon);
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
            // Stone Round Table: always its own station (Stonecutter, piece_stonecutter), not the cloned round table's Workbench.
            if (def.Prefab == StoneRoundTable.Prefab)
            {
                var sp = PrefabManager.Instance.GetPrefab(def.Station) ?? FindPrefabAsset(def.Station, false);
                var st = sp != null ? sp.GetComponent<CraftingStation>() : null;
                if (st != null) return st;
            }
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
        // Polish pass: extra inset so outer rows + jitter + cluster radii stay on the planks.
        private const float ExtraInsetZ = 0.07f;    // front/back: + this fraction of the tabletop depth
        private const float ExtraInsetX = 0.025f;   // left/right: + this fraction of the tabletop width
        private const float RoundOuterRing = 0.75f; // round table: outermost ring centres, as a fraction of the top radius (was 0.80)
        private const float RoundRingLimit = 0.79f; // round table: slot centres pulled in to this fraction of the radius (was 0.84)
        private const float RoundCopyLimit = 0.93f; // round table: no displayed copy reaches past this fraction of the radius
        private const float ClusterSpread = 0.29f;  // 2-3 item clusters: copy offset as a fraction of one copy's footprint (was 0.48)
        private const float PileSpread = 0.55f;     // 5-6 item piles: ring radius as a fraction of one copy's footprint (was 0.62)
        private const float ThinBoost = 1.0f;       // tiny/thin veggies and herbs: no boost (1.0x is plenty at natural scale)
        private const float CopyLift = 0.001f;      // lift per extra copy in a pile, to avoid coplanar z-fighting (was 0.002)
        private const float MaxSurfaceDrop = 0.15f; // a sampled tabletop may sit at most this far below the mesh top (metres)
        // Natural-scale pass: nothing is ever shrunk to fit its slot. Every item renders at least at its natural
        // Valheim world scale (x the Visual Item Scale config); big items like logs or shields may cover much of the table.
        private const float DishScale = 2.45f;       // bowls/plates/dishes: ~water-bucket footprint (1.5x/2.15x looked small; 2.6x made ~0.75 m cauldrons)
        private const float DishMaxDiameter = 0.72f; // bowls/plates/dishes: max horizontal diameter on the tabletop (metres)
        private const float FoodMaxFootprint = 0.31f; // food (berries, medium/leafy foods, consumables): max displayed footprint (metres)
        // Calibration pass: the only shrinking allowed is the gentle dish/food footprint caps above, which tame
        // Valheim's oversized ground-pickup food meshes and bowls. Logs, shields, weapons, tools, trophies and
        // other non-food items are never shrunk.
        private const float LeafSpread = 0.42f;     // leafy bunches (dandelion, kale...): spread radius as a fraction of one copy's footprint
        private const float TallSkinnyRatio = 1.6f; // height > this x the larger horizontal size => tall and skinny, laid on its side
        private const float Jitter = 0.10f;         // +/- this fraction of the slot spacing, deterministic per table + slot

        private enum Kind { Small, Medium, Dish, Other }

        private static readonly List<BanquetTableVisuals> Live = new List<BanquetTableVisuals>();
        private static readonly HashSet<string> DishScaleLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private Container _container;
        private Inventory _inventory;
        private Action _handler;
        private Transform _holder;
        private string _signature;
        private float _pollTimer;
        private bool _measured;
        private Bounds _top;          // table bounds in the table root's local space
        private bool _round;
        private float _surfaceY;     // height of the flat tabletop surface in the table root's local space
        private bool _stone;         // Stone Round Table: count-based radial weapon display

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
            _stone = def != null && def.Prefab == StoneRoundTable.Prefab;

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
            _surfaceY = FindTabletopSurface();
            _measured = true;
            return true;
        }

        /// <summary>
        /// Height of the flat tabletop (root local space). The mesh bounds top (_top.max.y) is the highest point of the
        /// whole model, which on the Long heavy table (piece_table_oak) is raised by the iron rivet studs along the rim,
        /// so items placed at _top.max.y float above the planks. Instead:
        ///  1. Mesh: area-weighted histogram of upward-facing triangles near the top; the flat planks cover far more
        ///     area than the stud tops, so the dominant height is the plank surface. Used only if every mesh is readable.
        ///  2. Colliders: rays cast straight down onto this table's own colliders on a grid over the inner tabletop;
        ///     the median hit ignores small raised studs (mesh colliders). Used for unreadable meshes.
        ///  A candidate is accepted only if it is at or below the mesh top and within MaxSurfaceDrop of it.
        ///  Otherwise the mesh top is kept (tables whose top really is the highest point are unchanged).
        /// </summary>
        private float FindTabletopSurface()
        {
            float top = _top.max.y;
            float best = top;
            string how = "mesh bounds top";
            try
            {
                if (TryMeshSurface(out float meshY) && AcceptSurface(meshY, top)) { best = meshY; how = "upward mesh faces"; }
                else if (TryColliderSurface(out float colY) && AcceptSurface(colY, top)) { best = colY; how = "collider ray median"; }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Banquet table surface sampling failed, using mesh top: {e.Message}"); }
            var rt = BarrelLookup.ForContainer(_container);
            Plugin.Log?.LogInfo($"Banquet table surface: {how}, y {best:0.###} (mesh top {top:0.###}, drop {top - best:0.###} m)" +
                                (rt?.Def != null ? $" [{rt.Def.Prefab}]" : ""));
            return best;
        }

        private static bool AcceptSurface(float y, float top) => y <= top + 0.002f && y >= top - MaxSurfaceDrop;

        private static bool IsDisplayHolder(Transform t, Transform root)
        {
            while (t != null && t != root)
            {
                if (t.name == HolderName) return true;
                t = t.parent;
            }
            return false;
        }

        private HashSet<Renderer> LowerLods()
        {
            var lower = new HashSet<Renderer>();
            try
            {
                foreach (var lg in GetComponentsInChildren<LODGroup>(true))
                {
                    if (lg == null) continue;
                    var lods = lg.GetLODs();
                    if (lods == null || lods.Length < 2) continue;
                    var first = new HashSet<Renderer>();
                    foreach (var rr in lods[0].renderers) if (rr != null) first.Add(rr);
                    for (int i = 1; i < lods.Length; i++)
                        foreach (var rr in lods[i].renderers)
                            if (rr != null && !first.Contains(rr)) lower.Add(rr);
                }
            }
            catch (Exception) { }
            return lower;
        }

        private bool TryMeshSurface(out float y)
        {
            y = 0f;
            var lower = LowerLods();
            var toLocal = transform.worldToLocalMatrix;
            var bins = new Dictionary<int, float>();   // 2 mm bins of triangle height -> upward projected area
            float top = _top.max.y;
            float band = top - Mathf.Max(0.10f, _top.size.y * 0.25f);
            int meshes = 0;
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && (!mr.enabled || lower.Contains(mr))) continue;
                if (!ActiveChain(mf.transform, transform) || IsDisplayHolder(mf.transform, transform)) continue;
                var mesh = mf.sharedMesh;
                if (!mesh.isReadable) return false;
                meshes++;
                var m = toLocal * mf.transform.localToWorldMatrix;
                var verts = mesh.vertices;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                    var tri = mesh.GetTriangles(sub);
                    for (int i = 0; i + 2 < tri.Length; i += 3)
                    {
                        Vector3 a = m.MultiplyPoint3x4(verts[tri[i]]);
                        Vector3 b = m.MultiplyPoint3x4(verts[tri[i + 1]]);
                        Vector3 c = m.MultiplyPoint3x4(verts[tri[i + 2]]);
                        Vector3 nrm = Vector3.Cross(b - a, c - a);   // length = 2 * area
                        float len = nrm.magnitude;
                        if (len < 1e-9f) continue;
                        if (nrm.y / len < 0.85f) continue;          // upward-facing, nearly flat
                        float cy = (a.y + b.y + c.y) / 3f;
                        if (cy < band) continue;
                        int bin = Mathf.RoundToInt(cy / 0.002f);
                        bins.TryGetValue(bin, out float area);
                        bins[bin] = area + 0.5f * Mathf.Abs(nrm.y);
                    }
                }
            }
            if (meshes == 0 || bins.Count == 0) return false;
            int bestBin = 0; float bestArea = -1f;
            foreach (var kv in bins) if (kv.Value > bestArea) { bestArea = kv.Value; bestBin = kv.Key; }
            // average the winning bin with its neighbours (planks can be a hair uneven)
            float sum = 0f, wsum = 0f;
            for (int d = -1; d <= 1; d++)
                if (bins.TryGetValue(bestBin + d, out float a2)) { sum += (bestBin + d) * 0.002f * a2; wsum += a2; }
            y = wsum > 0f ? sum / wsum : bestBin * 0.002f;
            return true;
        }

        private bool TryColliderSurface(out float y)
        {
            y = 0f;
            var cols = new HashSet<Collider>();
            foreach (var c in GetComponentsInChildren<Collider>(false))
                if (c != null && c.enabled && !c.isTrigger && !IsDisplayHolder(c.transform, transform)) cols.Add(c);
            if (cols.Count == 0) return false;
            var hits = new List<float>();
            const int grid = 9;
            float startY = _top.max.y + 0.5f;
            for (int i = 0; i < grid; i++)
            {
                for (int j = 0; j < grid; j++)
                {
                    float fx = 0.15f + 0.70f * i / (grid - 1);
                    float fz = 0.15f + 0.70f * j / (grid - 1);
                    float lx = Mathf.Lerp(_top.min.x, _top.max.x, fx);
                    float lz = Mathf.Lerp(_top.min.z, _top.max.z, fz);
                    Vector3 from = transform.TransformPoint(new Vector3(lx, startY, lz));
                    Vector3 dir = -transform.up;
                    var all = Physics.RaycastAll(from, dir, _top.size.y + 1f, ~0, QueryTriggerInteraction.Ignore);
                    float bestY = float.NegativeInfinity;
                    bool any = false;
                    foreach (var h in all)
                    {
                        if (h.collider == null || !cols.Contains(h.collider)) continue;
                        float ly = transform.InverseTransformPoint(h.point).y;
                        if (!any || ly > bestY) { bestY = ly; any = true; }
                    }
                    if (any) hits.Add(bestY);
                }
            }
            if (hits.Count < 5) return false;
            hits.Sort();
            y = hits[hits.Count / 2];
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

        // Extra dish words for modded/misspelled names (BoneAppetit "Omlette", pizzas, pancakes, yogurt, mashed potato...).
        private static readonly string[] ExtraDishWords =
        {
            "pizza", "pancake", "yogurt", "yoghurt", "mashed", "sandwich", "omlette", "buoyant", "noodles",
            // Valheim 1.0 Deep North: Kale Chips (prefab KaleChips) are served in a small wooden bowl; Raw Kale Chips too.
            "kalechips", "kale_chips", "kale chips",
        };

        /// <summary>
        /// Modded dishes served in a bowl or on a plate whose prefab names contain no dish word. Checked from the
        /// BoneAppetit 3.4.0 and ValHarvest asset bundles (drop-model meshes and materials).
        /// ValHarvest: buoyant_breeze is a bowl of greens (the small green bowl that stayed at 1x), yogurt and
        /// mashedPotatos are bowls, and most ValHarvest plates reuse the shared spaghetti plate mesh.
        /// </summary>
        private static readonly HashSet<string> ModdedDishPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // ValHarvest bowls
            "buoyant_breeze", "yogurt", "mashedPotatos", "riceBowl", "pumpkin_soup", "pumpkin_soup_meat", "tomato_soup",
            "ramen", "ramen_tonkotsu",
            // ValHarvest plates
            "adventurers_breakfast", "apple_honey", "apple_pie", "apple_slices", "bbq_meat", "boiled_corn", "butteredPotato",
            "caramelized_apple", "cheese_sandwich", "chicken_potato", "corn_food", "dragomellete", "eggBacon", "eggMeat",
            "egg_fried_bread", "grilled_meat", "pasta_tomato_sauce", "pilemup", "potatoes_boiled", "riceEgg", "riceEggMeat",
            "spaghetti", "spaghetti_meatballs", "tomato_sandwich",
            // BoneAppetit bowls / plates / served dishes
            "rk_broth", "rk_fishstew", "rk_porridge", "rk_butter", "rk_glazedcarrots", "rk_pizza", "rk_porkrind",
            "rk_omlette", "rk_pancake", "rk_carrotsticks", "rk_birthday",
        };

        // Tiny or thin vegetables and herbs that looked small and flat next to apples, cheese and bowls.
        // Leafy greens, herbs and flowers shown as a loose bunch of 3-6 copies. Raw Kale only: Kale Chips are a bowl (dish).
        private static readonly string[] LeafyWords =
        {
            "dandelion", "kale", "thistle", "herb", "greens", "lettuce", "spinach", "parsley", "basil", "mint", "sage",
            "rosemary", "thyme", "chive", "flower",
        };

        private static bool IsKaleChips(string n) =>
            n.IndexOf("kalechips", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("kale_chips", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("kale chips", StringComparison.OrdinalIgnoreCase) >= 0;

        // Long thin stem items shown as a gathered bouquet laid on the table (all stems fanned in one direction).
        private static readonly string[] StemWords =
        {
            "dandelion", "thistle", "barley", "flax", "kale", "leek", "herb", "greens", "lettuce", "spinach", "parsley",
            "basil", "mint", "sage", "rosemary", "thyme", "chive", "flower",
        };
        private const float BouquetFanHalfAngle = 24f;  // stems fan within +/- this many degrees of the bunch direction
        private const float BouquetSideSpread = 0.16f;  // lateral stem spacing as a fraction of one stem's footprint
        private const float BouquetAlongSpread = 0.10f; // lengthwise stagger of the outer stems, fraction of footprint
        private const float GoldenAngle = 137.50776f;   // slot-to-slot yaw step: consecutive slots differ strongly
        private const float RoundRadialJitter = 5f;     // round table: +/- degrees of organic jitter around the radial direction

        /// <summary>Deterministic yaw in [0, 360) for a slot: golden-angle steps plus a table-seeded offset.</summary>
        private static float SlotYaw(uint seed, int index)
        {
            float y = Hash01(seed, 0, 77) * 360f + index * GoldenAngle;
            y %= 360f;
            return y < 0f ? y + 360f : y;
        }

        private static bool IsStemBunch(string prefabName, ItemDrop.ItemData it)
        {
            string n = CleanPrefabName(prefabName) + " " + (it?.m_shared?.m_name ?? "");
            if (IsKaleChips(n)) return false;
            if (n.IndexOf("trophy", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // Drinks made from stems (Barley Wine, Barley Wine base...) are bottles, not bouquets.
            if (n.IndexOf("wine", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("mead", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return ContainsAny(n, StemWords);
        }

        private static bool IsLeafyBunch(string prefabName, ItemDrop.ItemData it)
        {
            string n = CleanPrefabName(prefabName) + " " + (it?.m_shared?.m_name ?? "");
            if (IsKaleChips(n)) return false;
            if (n.IndexOf("trophy", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return ContainsAny(n, LeafyWords);
        }

        // ---- orientation: lay tall/long items on their side ----

        // Never laid flat: bowls/plates/dishes and anything served in them, drinks and containers, trophies, round/compact foods.
        private static readonly string[] NeverFlatWords =
        {
            "bowl", "plate", "platter", "dish", "soup", "stew", "pie", "cake", "mug", "tankard", "mead", "potion", "bottle",
            "cup", "barrel", "chest", "trophy", "apple", "berry", "berries", "egg", "cheese", "bread",
            "chips", "porridge", "salad", "yogurt", "buoyant",
        };

        // Always laid flat (when they stand taller than they are wide): logs, sticks, roots, long foods, bones.
        private static readonly string[] AlwaysFlatWords =
        {
            "wood", "log", "finewood", "corewood", "roundlog", "elderbark", "yggdrasil", "stick", "branch", "bone", "antler",
            "turnip", "carrot", "onion", "leek", "fish", "serpent", "sausage", "skewer", "kabob",
        };

        // Explicitly named lay-flat items: ALWAYS tipped 90 degrees onto their side, even when their bounds are not
        // taller than they are wide (turnip leaves, thistle/dandelion/kale sprigs made the old guard keep them upright).
        // Raw kale only: Kale Chips are a bowl and are excluded.
        private static readonly string[] NamedLayFlatWords =
        {
            "turnip", "thistle", "dandelion", "kale", "carrot", "onion", "leek", "barley", "flax",
        };

        // Named lay-flat items whose prefabs may ALREADY lie flat (e.g. the Wood log model lies on its side): only
        // tipped 90 degrees when the model actually stands taller than its horizontal length, otherwise left as-is
        // so an already-flat log is never stood upright into a vertical monolith.
        private static readonly string[] GuardedLayFlatWords =
        {
            "wood", "log", "finewood", "corewood", "roundlog", "elderbark", "stick", "branch", "bone", "antler",
            "fish", "sausage", "skewer", "kabob",
        };

        // Mushrooms (vanilla mushrooms, Magecap, Jotun Puffs...): tipped onto their side with a per-copy tilt so a
        // cluster looks naturally tumbled instead of standing like planted toadstools. Only tipped when the model
        // actually stands taller than it is wide, so a mushroom model that already lies flat is not stood upright.
        private static readonly string[] MushroomWords =
        {
            "mushroom", "magecap", "jotunpuff", "jotun_puff", "jotun puff", "puff",
        };
        private const float MushroomTiltMin = 70f;  // degrees from upright
        private const float MushroomTiltMax = 90f;

        private static bool IsMushroom(string prefabName, ItemDrop.ItemData it)
        {
            string n = CleanPrefabName(prefabName) + " " + (it?.m_shared?.m_name ?? "");
            if (IsKaleChips(n)) return false;
            if (n.IndexOf("trophy", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return ContainsAny(n, MushroomWords);
        }

        /// <summary>Candied Turnips are single candied roots, shown as a 2-3 item medium cluster (not a served dish).</summary>
        private static bool IsCandiedTurnip(string prefabName, ItemDrop.ItemData it)
        {
            string n = CleanPrefabName(prefabName) + " " + (it?.m_shared?.m_name ?? "");
            return n.IndexOf("candiedturnip", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("candied_turnip", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("candied turnip", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsNamedLayFlat(string n)
        {
            if (IsKaleChips(n)) return false;
            return ContainsAny(n, NamedLayFlatWords);
        }

        private static bool IsGuardedLayFlat(string n)
        {
            if (IsKaleChips(n)) return false;
            return ContainsAny(n, GuardedLayFlatWords);
        }

        /// <summary>
        /// True if this item should lie on its side on the table instead of standing upright. Explicitly named lay-flat
        /// items (turnips, thistle, dandelions, raw kale, logs, carrots...) are always tipped over. Other items are only
        /// tipped when they actually stand tall (natural height greater than their larger horizontal size), so models
        /// that are already flat are left alone.
        /// </summary>
        private static bool ShouldLayFlat(string prefabName, Kind category, ItemDrop.ItemData it, Bounds rawBounds)
        {
            float horiz = Mathf.Max(rawBounds.size.x, rawBounds.size.z);
            string n = CleanPrefabName(prefabName) + " " + (it?.m_shared?.m_name ?? "");
            var type = it?.m_shared != null ? it.m_shared.m_itemType : ItemDrop.ItemData.ItemType.None;

            bool trophy = type == ItemDrop.ItemData.ItemType.Trophy || n.IndexOf("trophy", StringComparison.OrdinalIgnoreCase) >= 0;
            if (trophy) return false;
            // Skewers/kabobs are long even when classed as a served dish.
            bool skewer = n.IndexOf("skewer", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("kabob", StringComparison.OrdinalIgnoreCase) >= 0;
            bool served = !skewer && (category == Kind.Dish || ContainsAny(n, NeverFlatWords));
            // Named lay-flat items: always tip (bypass the taller-than-wide guard; leafy bunches included), unless served.
            if (!served && IsNamedLayFlat(n)) return true;
            // Logs, wood, sticks, bones, fish, sausages, skewers...: tip only if the prefab stands taller than it is long.
            if (!served && IsGuardedLayFlat(n) && rawBounds.size.y > horiz) return true;
            // Mushrooms: tip if they stand taller than they are wide (unless served, e.g. a mushroom dish).
            if (!served && IsMushroom(prefabName, it)) return rawBounds.size.y > horiz;

            if (!(rawBounds.size.y > horiz)) return false;          // already lying flat / wider than tall
            if (served) return false;

            if (ContainsAny(n, AlwaysFlatWords)) return true;
            bool weaponOrTool = type == ItemDrop.ItemData.ItemType.OneHandedWeapon || type == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                || type == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft || type == ItemDrop.ItemData.ItemType.Bow
                || type == ItemDrop.ItemData.ItemType.Tool || type == ItemDrop.ItemData.ItemType.Torch
                || type == ItemDrop.ItemData.ItemType.Attach_Atgeir;
            if (weaponOrTool) return true;
            // General geometry heuristic: tall and skinny.
            return rawBounds.size.y > TallSkinnyRatio * horiz;
        }

        /// <summary>Food whose displayed footprint is gently capped: berry/medium/leafy categories or consumables (never dishes, gear or trophies).</summary>
        private static bool IsFoodForCap(ItemDrop.ItemData it, Kind kind, bool leafy)
        {
            if (kind == Kind.Dish) return false;
            if (kind == Kind.Small || kind == Kind.Medium || leafy) return true;
            var type = it?.m_shared != null ? it.m_shared.m_itemType : ItemDrop.ItemData.ItemType.None;
            if (type != ItemDrop.ItemData.ItemType.Consumable) return false;
            string n = it?.m_shared?.m_name ?? "";
            return n.IndexOf("trophy", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static readonly string[] ThinWords =
        {
            "carrot", "dandelion", "thistle", "herb", "spice", "leek", "garlic", "chive", "parsley", "sage", "mint",
            "basil", "rosemary", "thyme", "scallion", "springonion", "ginger", "chili", "chilli",
        };

        private static string CleanPrefabName(string prefabName) => (prefabName ?? "").Replace("(Clone)", "").Trim();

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

            if (!gear && IsCandiedTurnip(prefabName, it)) return Kind.Medium;
            if (!gear && ModdedDishPrefabs.Contains(CleanPrefabName(prefabName))) return Kind.Dish;
            if (!gear && (ContainsAny(n, DishWords) || ContainsAny(n, ExtraDishWords))) return Kind.Dish;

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
                         string.Join(",", stacks.Select(s => s.m_gridPos.x + ":" + s.m_gridPos.y + ":" + (BarrelLookup.ItemPrefabName(s) ?? "?")
                                                             + (_stone ? "#" + s.m_stack : "")));
            if (_stone)
            {
                if (sig == _signature) return;
                if (!Measure()) return;
                _signature = sig;
                Clear(holder);
                RefreshStone(stacks, holder, mul);
                return;
            }
            if (sig == _signature) return;
            if (!Measure()) return;
            _signature = sig;
            Clear(holder);
            if (stacks.Count == 0) return;

            float topY = _surfaceY;
            float insetX = EdgeMargin + _top.size.x * ExtraInsetX;
            float insetZ = EdgeMargin + _top.size.z * ExtraInsetZ;
            float minX = _top.min.x + insetX, maxX = _top.max.x - insetX;
            float minZ = _top.min.z + insetZ, maxZ = _top.max.z - insetZ;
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
            float outer = radius * RoundOuterRing; // outermost ring centres, leaving room for item size + jitter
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
                    float lim = radius * RoundRingLimit;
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

        private static bool IsThinVeggieOrHerb(string prefabName, ItemDrop.ItemData it, Bounds natural)
        {
            string n = CleanPrefabName(prefabName) + " " + (it?.m_shared?.m_name ?? "");
            var type = it?.m_shared != null ? it.m_shared.m_itemType : ItemDrop.ItemData.ItemType.None;
            if (type == ItemDrop.ItemData.ItemType.Trophy || n.IndexOf("trophy", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // Glazed carrots / carrot sticks are served dishes, handled as dishes before this is called.
            return ContainsAny(n, ThinWords);
        }

        /// <summary>
        /// Lowest point of a visual's meshes in the holder's local space, from the mesh vertices transformed directly
        /// (after the final scale and rotation). Falls back to the renderer bounds if any mesh is not readable or skinned.
        /// </summary>
        private static float VisualBottomY(GameObject vis, Transform holder, Bounds fallback)
        {
            try
            {
                var toHolder = holder.worldToLocalMatrix;
                float minY = float.PositiveInfinity;
                bool any = false;
                foreach (var mf in vis.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null && !mr.enabled) continue;
                    if (!ActiveChain(mf.transform, vis.transform)) continue;
                    if (!mf.sharedMesh.isReadable) return fallback.min.y;
                    var m = toHolder * mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        float vy = m.MultiplyPoint3x4(v).y;
                        if (vy < minY) minY = vy;
                        any = true;
                    }
                }
                if (vis.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0) return fallback.min.y;
                return any ? minY : fallback.min.y;
            }
            catch (Exception) { return fallback.min.y; }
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
            bool leafy = kind != Kind.Dish && IsLeafyBunch(prefab.name, it);
            bool stem = kind != Kind.Dish && IsStemBunch(prefab.name, it);
            int count;
            if (leafy)
            {
                // Dandelions, raw kale, thistle and leafy herbs: a bunch of 4-6 copies.
                float h = Hash01(seed, index, 13);
                count = h < 0.34f ? 4 : (h < 0.67f ? 5 : 6);
            }
            else if (stem)
            {
                // Stem items not in the leafy list (barley, flax, leek): a bouquet of 4-6 stems.
                float h = Hash01(seed, index, 13);
                count = h < 0.34f ? 4 : (h < 0.67f ? 5 : 6);
            }
            else switch (kind)
            {
                case Kind.Small: count = Hash01(seed, index, 11) < 0.5f ? 5 : 6; break;
                case Kind.Medium: count = Hash01(seed, index, 12) < 0.5f ? 2 : 3; break;
                default: count = 1; break;
            }

            bool layFlat = ShouldLayFlat(prefab.name, kind, it, natural);
            bool mushroom = layFlat && kind != Kind.Dish && IsMushroom(prefab.name, it);
            // Footprint of one copy as displayed: a tipped-over item's longest horizontal extent is its height.
            float foot = Mathf.Max(natural.size.x, natural.size.z);
            if (layFlat) foot = Mathf.Max(foot, natural.size.y);

            // Never shrink an item to fit its slot (Derek: "don't scale anything down"). The only exceptions are the
            // gentle absolute footprint caps for dishes and food below; non-food items stay at natural 1.0x scale.
            float scale;
            if (kind == Kind.Dish) scale = DishScale;          // bowls/plates/dishes incl. soups, stews, Kale Chips
            else scale = 1f;                                   // everything else at its natural Valheim world scale
            // Tiny/thin veggies and herbs: ThinBoost is 1.0 (no boost needed at natural scale).
            if (kind != Kind.Dish && (leafy || IsThinVeggieOrHerb(prefab.name, it, natural))) scale *= ThinBoost;
            scale = Mathf.Max(scale, 1f);
            scale *= mul;

            if (kind == Kind.Dish)
            {
                // Bowls/plates/dishes: cap the final horizontal diameter so they never become cauldrons.
                float rawDiam = Mathf.Max(natural.size.x, natural.size.z);
                float diam = rawDiam * scale;
                if (diam > DishMaxDiameter) scale *= DishMaxDiameter / diam;
                string dishKey = CleanPrefabName(prefab.name);
                if (DishScaleLogged.Add(dishKey))
                    Plugin.Log?.LogInfo($"Banquet dish scale: prefab={dishKey} rawDiameter={rawDiam:0.###} m " +
                                        $"appliedScale={scale:0.###} (DishScale {DishScale}, cap {DishMaxDiameter} m, visual scale {mul:0.###}) " +
                                        $"finalDiameter={rawDiam * scale:0.###} m");
            }
            else if (IsFoodForCap(it, kind, leafy))
            {
                // Food (berries, medium foods, leafy bunches, consumables): tame oversized ground-pickup meshes.
                float fp = foot * scale;
                if (fp > FoodMaxFootprint) scale *= FoodMaxFootprint / fp;
            }

            float itemFoot = Mathf.Max(foot * scale, 0.02f);
            float spread = leafy ? itemFoot * LeafSpread
                         : count >= 5 ? itemFoot * PileSpread : (count >= 2 ? itemFoot * ClusterSpread : 0f);
            float ringPhase = Hash01(seed, index, 4) * Mathf.PI * 2f;
            // Slot-varied yaw across the full 0..360 degrees (golden-angle steps), so moving a single item such as wood,
            // a sword or a shield to the next slot visibly changes its orientation.
            float slotYaw = SlotYaw(seed, index);
            float baseYaw = count == 1 ? slotYaw : slotYaw + Signed(seed, index, 3) * 25f;
            // Round Banquet Table ("King Arthur" look): outside the centre slot, elongated single items and bouquets
            // lie radially, with a few degrees of organic jitter. The direction is flipped 180 degrees so a weapon's
            // handle faces the outer edge and its tip points inward toward the table centre.
            bool radial = false;
            if (_round && (count == 1 || stem))
            {
                float rcx = (minX + maxX) * 0.5f, rcz = (minZ + maxZ) * 0.5f;
                float tx = rcx - x, tz = rcz - z;
                if (index > 0 && Mathf.Sqrt(tx * tx + tz * tz) > 0.05f)
                {
                    radial = true;
                    baseYaw = Mathf.Atan2(tx, tz) * Mathf.Rad2Deg + 180f + Signed(seed, index, 8) * RoundRadialJitter;
                    if (count == 1) baseYaw += ExtraRadialYaw(prefab.name, layFlat, natural.size.x > natural.size.z);
                }
            }
            bool bouquet = stem && count >= 2;
            // Long axis of the model in its own horizontal plane: used to align already-flat elongated models radially.
            bool longAxisX = natural.size.x > natural.size.z;

            for (int k = 0; k < count; k++)
            {
                float ox = 0f, oz = 0f;
                float fanDeg = 0f;
                if (bouquet)
                {
                    // Bouquet: stems side by side, slightly overlapping, all pointing the same way (fanned +/-24 degrees).
                    float t = k / (float)(count - 1) * 2f - 1f;          // -1..1 across the bunch
                    t += Signed(seed, index, 20 + k) * 0.08f;
                    fanDeg = t * BouquetFanHalfAngle + Signed(seed, index, 30 + k) * 3f;
                    float br = baseYaw * Mathf.Deg2Rad;
                    float side = t * itemFoot * BouquetSideSpread;
                    float along = -Mathf.Abs(t) * itemFoot * BouquetAlongSpread;
                    // bunch direction (sin, cos); perpendicular (cos, -sin)
                    ox = Mathf.Cos(br) * side + Mathf.Sin(br) * along;
                    oz = -Mathf.Sin(br) * side + Mathf.Cos(br) * along;
                }
                else if (count == 2)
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
                    // Natural-size items (logs, shields...) can be wider than the tabletop; then just centre them
                    // instead of clamping (Clamp throws when its min exceeds its max).
                    float loX = minX + half * 0.6f, hiX = maxX - half * 0.6f;
                    float loZ = minZ + half * 0.6f, hiZ = maxZ - half * 0.6f;
                    px = loX <= hiX ? Mathf.Clamp(px, loX, hiX) : (minX + maxX) * 0.5f;
                    pz = loZ <= hiZ ? Mathf.Clamp(pz, loZ, hiZ) : (minZ + maxZ) * 0.5f;
                }
                else
                {
                    float rcx = (minX + maxX) * 0.5f, rcz = (minZ + maxZ) * 0.5f;
                    float radius = Mathf.Min(maxX - minX, maxZ - minZ) * 0.5f;
                    float dx = px - rcx, dz = pz - rcz;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float lim = Mathf.Max(0f, Mathf.Min(radius * RoundCopyLimit, radius - half * 0.6f));
                    if (d > lim && d > 1e-5f) { px = rcx + dx * lim / d; pz = rcz + dz * lim / d; }
                }

                var vis = Visuals.MakeVisual(prefab, holder);
                if (vis == null) continue;
                vis.name = "sb_banquet_visual";
                vis.transform.localPosition = Vector3.zero;
                float yaw = count == 1 ? baseYaw : baseYaw + Signed(seed, index, 40 + k) * 40f;
                if (bouquet) yaw = baseYaw + fanDeg;
                if (layFlat)
                {
                    // Tip onto its side (90 degrees about X, or about Z for variety), then random yaw.
                    // Mushrooms: per-copy tilt of 70-90 degrees so a cluster looks naturally tumbled.
                    float tilt = mushroom
                        ? Mathf.Lerp(MushroomTiltMin, MushroomTiltMax, Hash01(seed, index, 90 + k))
                        : 90f;
                    bool tipAroundZ = Hash01(seed, index, 60 + k) >= 0.5f;
                    // Bouquets and radially aligned round-table items always tip about X, which lays the model's
                    // height (its long axis when standing) along local +Z, so the yaw aims that long axis.
                    if (bouquet || (radial && count == 1)) tipAroundZ = false;
                    Quaternion tip = tipAroundZ ? Quaternion.Euler(0f, 0f, tilt) : Quaternion.Euler(tilt, 0f, 0f);
                    float flatYaw = count == 1 ? baseYaw : baseYaw + Signed(seed, index, 40 + k) * 60f;
                    if (bouquet) flatYaw = baseYaw + fanDeg;
                    vis.transform.localRotation = Quaternion.Euler(0f, flatYaw, 0f) * tip;
                }
                else
                {
                    // Already-flat elongated model aligned radially: if its long axis is local X, turn it 90 degrees.
                    if (radial && count == 1 && longAxisX) yaw += 90f;
                    vis.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                }
                vis.transform.localScale = vis.transform.localScale * scale;
                if (!Visuals.TryGetLocalBounds(vis, toHolder, out var b)) { UnityEngine.Object.Destroy(vis); continue; }
                float bottomY = VisualBottomY(vis, holder, b);
                // small lift per copy in a pile avoids coplanar z-fighting without visible floating
                float lift = k == 0 ? 0f : CopyLift * k;
                vis.transform.localPosition += new Vector3(px - b.center.x, topY + lift - bottomY, pz - b.center.z);
            }
        }

        // ---- Radial tables: axes laid sideways ----
        // Axes (stone axe, flint axe, bronze/iron/black metal axes, Battleaxe, ...) have a head that sticks out sideways,
        // so their bounding box does not reliably show which way the handle runs; on the radial tables they can end up
        // lying along the rim. Deterministic fix: turn axes +90 degrees (clockwise as viewed from above) so the handle
        // faces the outer edge. Pickaxes are included as well (same 180 degree total).

        private static readonly HashSet<string> StoneRingLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static bool IsAxePrefab(string prefabName)
        {
            string n = prefabName ?? "";
            // Pickaxes included too: PickaxeIron (layFlat=False, longAxisX=True, totalYawOffset=90) needed +90 clockwise,
            // so pickaxes get the same 180 total as axes and spears.
            return n.IndexOf("axe", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Extra yaw for axes on the radial tables so that the TOTAL extra yaw (this value plus the +90 degrees the
        /// already-flat branch adds when longAxisX) is 180 degrees.
        /// Log evidence: AxeEarly (layFlat=False, longAxisX=True) got 90 + 90 = 180 and was correct (handle at rim, head
        /// inward). AxeWood (layFlat=False, longAxisX=False) got only 90 and lay 90 degrees counter-clockwise of inward.
        /// So: already-flat and longAxisX -> 90 (total 180); already-flat and not longAxisX -> 180; laid-flat -> 180.
        /// </summary>
        private static bool IsSpearPrefab(string prefabName)
        {
            return (prefabName ?? "").IndexOf("spear", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static float ExtraRadialYaw(string prefabName, bool layFlat, bool longAxisX)
        {
            // Axes and spears: total extra yaw 180 (this value plus the +90 the already-flat branch adds for longAxisX).
            // Evidence: SpearWood (layFlat=False, longAxisX=False, total 0) lay point-outward / butt-inward, backwards.
            if (!IsAxePrefab(prefabName) && !IsSpearPrefab(prefabName)) return 0f;
            float yaw = (!layFlat && longAxisX) ? 90f : 180f;
            // Axes other than AxeEarly and pickaxes: turn 7.5 degrees counter-clockwise (negative Y yaw),
            // so their total yaw offset is 172.5 (longAxisX already-flat: 82.5 + 90; otherwise 172.5).
            if (IsLaterAxePrefab(prefabName)) yaw -= AxeCcwTrim;
            return yaw;
        }

        private const float AxeCcwTrim = 7.5f;

        /// <summary>Axes whose name contains "axe" but not "early" and not "pickaxe" (AxeWood, AxeFlint, AxeBronze, ...).</summary>
        private static bool IsLaterAxePrefab(string prefabName)
        {
            string n = prefabName ?? "";
            return n.IndexOf("axe", StringComparison.OrdinalIgnoreCase) >= 0
                && n.IndexOf("early", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("pickaxe", StringComparison.OrdinalIgnoreCase) < 0;
        }

        // ---- Stone Round Table: count-based radial weapon display ----

        private const float StoneRadialJitter = 3.5f;    // +/- degrees of organic jitter around the radial direction
        private const float StoneRimMargin = 0.06f;      // outer weapon ends stay this far inside the tabletop edge (metres)
        private const float StoneTipClearance = 0.12f;   // long weapons: inward tip ideally stops this far from the table centre (metres)
        private const float StoneMaxButtOverhang = 0.25f; // long weapons: butt end extends at most this far past the table rim (metres)
        private static readonly HashSet<string> StonePlacementLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private sealed class StoneWeapon
        {
            public ItemDrop.ItemData Item;
            public GameObject Prefab;
            public Bounds Natural;
            public bool LayFlat;
            public bool LongAxisX;
            public float Length;     // horizontal length along its long axis once laid flat (metres)
            public float Width;      // horizontal width across it (metres)
        }

        /// <summary>
        /// Stone Round Table display: 1-to-1 grid-to-dial mapping. Dial position p corresponds to container slot
        /// p (row-major: slot = gridPos.y * width + gridPos.x). Dial position 0 is at 12 o'clock (+Z), then 1 o'clock,
        /// 2 o'clock, ... clockwise, every 30 degrees; the 12 positions are fixed.
        /// Pass 1: each stored item puts ONE copy on the dial position of its own slot.
        /// Pass 2: stacked duplicates (m_stack > 1, e.g. merged by a stacking mod) put their extra copies in the highest
        /// empty dial positions, scanning backwards from position 11 (11 o'clock) toward 0.
        /// An empty grid slot therefore stays empty on the table unless a stacked duplicate spills into it.
        /// Each weapon lies flat, radially, handle toward the rim and tip toward the centre (the verified
        /// Round Banquet Table orientation: Atan2(toCentre) + 180), with +/-3.5 degrees jitter, at 1.0x scale.
        /// </summary>
        private void RefreshStone(List<ItemDrop.ItemData> stacks, Transform holder, float mul)
        {
            if (stacks.Count == 0) return;
            int maxDial = StoneRoundTable.MaxWeapons;
            var dial = new StoneWeapon[maxDial];
            var toHolder = holder.worldToLocalMatrix;
            int stoneCols = _inventory != null ? Mathf.Max(1, _inventory.GetWidth()) : 4;
            var ordered = new List<ItemDrop.ItemData>(stacks);
            ordered.Sort((x, y) => (x.m_gridPos.y * stoneCols + x.m_gridPos.x).CompareTo(y.m_gridPos.y * stoneCols + y.m_gridPos.x));

            // Measure each weapon model once.
            var measured = new Dictionary<GameObject, StoneWeapon>();
            var entries = new List<KeyValuePair<int, StoneWeapon>>(); // slot -> measured template
            int total = 0;
            foreach (var it in ordered)
            {
                int slot = it.m_gridPos.y * stoneCols + it.m_gridPos.x;
                total += Mathf.Max(1, it.m_stack);
                var prefab = it.m_dropPrefab;
                if (prefab == null && ObjectDB.instance != null)
                    prefab = ObjectDB.instance.GetItemPrefab(BarrelLookup.ItemPrefabName(it) ?? "");
                if (prefab == null) continue;
                StoneWeapon t;
                if (!measured.TryGetValue(prefab, out t))
                {
                    t = MeasureStoneWeapon(it, prefab, holder, toHolder, mul);
                    measured[prefab] = t; // may be null (unmeasurable)
                }
                if (t == null) continue;
                entries.Add(new KeyValuePair<int, StoneWeapon>(slot, new StoneWeapon
                {
                    Item = it, Prefab = prefab, Natural = t.Natural, LayFlat = t.LayFlat, LongAxisX = t.LongAxisX,
                    Length = t.Length, Width = t.Width,
                }));
            }

            int filled = 0;
            // Every stored copy, expanded by m_stack, in slot order.
            var copies = new List<KeyValuePair<int, StoneWeapon>>();
            foreach (var e in entries)
                for (int c = 0; c < Mathf.Max(1, e.Value.Item.m_stack); c++)
                    copies.Add(e);

            var overflow = new List<KeyValuePair<int, StoneWeapon>>(); // copies whose own dial position is unusable
            var overflowWhy = new List<string>();
            // Pass 1: the first copy of each grid slot goes on the dial position of that slot.
            var claimed = new HashSet<int>();
            foreach (var e in copies)
            {
                int slot = e.Key;
                if (slot < 0 || slot >= maxDial) { overflow.Add(e); overflowWhy.Add($"slot {slot} outside 0-{maxDial - 1}"); continue; }
                if (claimed.Contains(slot) || dial[slot] != null) { overflow.Add(e); overflowWhy.Add("stacked duplicate"); continue; }
                claimed.Add(slot);
                dial[slot] = e.Value; filled++;
            }
            // Pass 2: stacked duplicates (extra m_stack copies, or extra items sharing a slot) and copies whose slot is
            // outside the dial fill the highest empty dial position, scanning backwards from the end of the dial
            // (position 11 = 11 o'clock, then 10, 9, ... 0). Primary weapons keep their own slot positions, and adding a
            // weapon to an earlier grid slot no longer pushes existing duplicates to different positions.
            for (int o = 0; o < overflow.Count && filled < maxDial; o++)
            {
                int placed = -1;
                for (int p = maxDial - 1; p >= 0; p--)
                {
                    if (dial[p] != null) continue;
                    var src = overflow[o].Value;
                    dial[p] = new StoneWeapon
                    {
                        Item = src.Item, Prefab = src.Prefab, Natural = src.Natural, LayFlat = src.LayFlat,
                        LongAxisX = src.LongAxisX, Length = src.Length, Width = src.Width,
                    };
                    filled++; placed = p;
                    break;
                }
                var it = overflow[o].Value.Item;
                Plugin.Log?.LogInfo($"Stone Round Table: extra {CleanPrefabName(overflow[o].Value.Prefab.name)} from grid ({it.m_gridPos.x},{it.m_gridPos.y}) " +
                                    $"stack {it.m_stack} ({overflowWhy[o]}; grid {stoneCols} wide) " +
                                    (placed >= 0 ? $"shown at dial position {placed}." : "not shown: dial full."));
            }
            foreach (var it in ordered)
            {
                var prefab = it.m_dropPrefab;
                if (prefab == null && ObjectDB.instance != null)
                    prefab = ObjectDB.instance.GetItemPrefab(BarrelLookup.ItemPrefabName(it) ?? "");
                StoneWeapon t;
                if (prefab == null || (measured.TryGetValue(prefab, out t) && t == null))
                    Plugin.Log?.LogInfo($"Stone Round Table: {BarrelLookup.ItemPrefabName(it) ?? "?"} at grid ({it.m_gridPos.x},{it.m_gridPos.y}) " +
                                        (prefab == null ? "has no item prefab" : "could not be measured") + "; not shown.");
            }
            if (total > filled)
                Plugin.Log?.LogInfo($"Stone Round Table holds {total} weapons; showing {filled} (max {maxDial}).");
            if (filled == 0) return;

            float topY = _surfaceY;
            float cx = (_top.min.x + _top.max.x) * 0.5f, cz = (_top.min.z + _top.max.z) * 0.5f;
            float radius = Mathf.Min(_top.size.x, _top.size.z) * 0.5f;
            uint seed = TableSeed();

            // Fixed clock-face dial: outer ends near the rim (6 cm inside the edge). Long weapons may reach past the centre.
            // Always 12 positions (every 30 degrees); empty dial positions are simply left empty.
            float outerEnd = radius - StoneRimMargin;
            PlaceStoneRing(dial, holder, cx, cz, topY, outerEnd, radius, seed, 0, mul);
        }

        /// <summary>Measures one weapon model (natural bounds, lay-flat decision, long axis, displayed length/width).</summary>
        private StoneWeapon MeasureStoneWeapon(ItemDrop.ItemData it, GameObject prefab, Transform holder, Matrix4x4 toHolder, float mul)
        {
            try
            {
                var probe = Visuals.MakeVisual(prefab, holder);
                if (probe == null) return null;
                probe.transform.localPosition = Vector3.zero;
                probe.transform.localRotation = Quaternion.identity;
                bool ok = Visuals.TryGetLocalBounds(probe, toHolder, out var natural);
                UnityEngine.Object.DestroyImmediate(probe);
                if (!ok) return null;
                var w = new StoneWeapon { Item = it, Prefab = prefab, Natural = natural };
                Kind kind = Classify(it, prefab.name, natural);
                w.LayFlat = ShouldLayFlat(prefab.name, kind, it, natural);
                w.LongAxisX = natural.size.x > natural.size.z;
                float sx = natural.size.x, sz = natural.size.z;
                if (w.LayFlat)
                {
                    // tipped 90 degrees about X: the standing height becomes the horizontal length along Z
                    w.Length = Mathf.Max(natural.size.y, sx, sz);
                    w.Width = Mathf.Max(sx, Mathf.Min(sz, natural.size.y));
                }
                else
                {
                    w.Length = Mathf.Max(sx, sz);
                    w.Width = Mathf.Min(sx, sz);
                }
                w.Length *= mul; w.Width *= mul;
                return w;
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Stone Round Table: could not measure weapon: {e.Message}"); return null; }
        }

        private void PlaceStoneRing(StoneWeapon[] ring, Transform holder, float cx, float cz, float topY, float outerEnd,
                                    float radius, uint seed, int indexOffset, float mul)
        {
            var toHolder = holder.worldToLocalMatrix;
            for (int i = 0; i < ring.Length; i++)
            {
                var w = ring[i];
                if (w == null) continue; // empty grid slot (not filled by a stacked duplicate): leave this clock position empty
                int index = indexOffset + i;
                try
                {
                    // Fixed clock face: position i is at i * 30 degrees clockwise from 12 o'clock (+Z).
                    // ox = sin, oz = cos -> i=0 (0,+1) 12 o'clock, i=3 (+1,0) 3 o'clock, i=6 (0,-1) 6, i=9 (-1,0) 9.
                    float a = index * (Mathf.PI * 2f / StoneRoundTable.MaxWeapons);
                    // outward unit direction
                    float ox = Mathf.Sin(a), oz = Mathf.Cos(a);
                    // Centre the weapon so its outer end (handle) sits at outerEnd, unless it is so long that its
                    // inner end would run far past the centre; keep at least the handle near the rim.
                    float dist = outerEnd - w.Length * 0.5f;
                    float scaledLen = w.Length;

                    var vis = Visuals.MakeVisual(w.Prefab, holder);
                    if (vis == null) continue;
                    vis.name = "sb_stone_weapon_visual";
                    vis.transform.localPosition = Vector3.zero;

                    // Same radial orientation as the Round Banquet Table (180-degree corrected): the direction from the
                    // weapon toward the centre is (-ox, -oz).
                    float baseYaw = Mathf.Atan2(-ox, -oz) * Mathf.Rad2Deg + 180f + Signed(seed, index, 8) * StoneRadialJitter;
                    float extraYaw = ExtraRadialYaw(w.Prefab.name, w.LayFlat, w.LongAxisX);
                    baseYaw += extraYaw;
                    string stoneKey = CleanPrefabName(w.Prefab.name);
                    if (StoneRingLogged.Add(stoneKey))
                    {
                        float axisYaw = w.LayFlat ? 0f : (w.LongAxisX ? 90f : 0f);
                        Plugin.Log?.LogInfo($"Stone Round Table weapon: prefab={stoneKey} natural.size={w.Natural.size} " +
                                            $"layFlat={w.LayFlat} longAxisX={w.LongAxisX} extraYaw={extraYaw:0.#} " +
                                            $"totalYawOffset={extraYaw + axisYaw:0.#}");
                    }
                    if (w.LayFlat)
                    {
                        vis.transform.localRotation = Quaternion.Euler(0f, baseYaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
                    }
                    else
                    {
                        float yaw = baseYaw + (w.LongAxisX ? 90f : 0f);
                        vis.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                    vis.transform.localScale = vis.transform.localScale * mul;
                    if (!Visuals.TryGetLocalBounds(vis, toHolder, out var b)) { UnityEngine.Object.Destroy(vis); continue; }
                    // Radial half-length of the displayed weapon, from its post-rotation bounds projected onto the
                    // outward direction. Placement puts b.center (the bounds midpoint) at dist, so the two ends are at
                    // dist -/+ halfLen: the bounds centre is the midpoint of the mesh extents, no pivot offset remains.
                    float halfLen = Mathf.Abs(ox) * b.extents.x + Mathf.Abs(oz) * b.extents.z;
                    scaledLen = halfLen * 2f;
                    // Long weapons (e.g. spears) whose inward tip would come within StoneTipClearance of the centre:
                    // push the centre outward so the tip stops StoneTipClearance from the centre, but cap the shift so
                    // the butt end extends at most StoneMaxButtOverhang past the rim (Derek's choice: full-size spear,
                    // butt ~0.25 m off the rim, point may cross the centre). Never pulled inward below its ring
                    // position unless that position already puts the butt beyond the cap. Scale is never changed.
                    float ringR = dist;
                    if (dist - halfLen < StoneTipClearance)
                    {
                        float maxButt = radius + StoneMaxButtOverhang;
                        float capped = maxButt - halfLen;
                        if (ringR + halfLen > maxButt)
                            dist = capped;
                        else
                            dist = Mathf.Max(ringR, Mathf.Min(StoneTipClearance + halfLen, capped));
                    }
                    float tipRadius = dist - halfLen;
                    float buttRadius = dist + halfLen;
                    if (StonePlacementLogged.Add(stoneKey))
                        Plugin.Log?.LogInfo($"Stone Round Table placement: prefab={stoneKey} tableRadius={radius:0.###} r={dist:0.###} " +
                                            $"scaledLen={scaledLen:0.###} tipRadius={tipRadius:0.###} buttRadius={buttRadius:0.###} " +
                                            $"buttOverhang={buttRadius - radius:0.###} scaleMul={mul:0.###}");
                    float bottomY = VisualBottomY(vis, holder, b);
                    float px = cx + ox * dist, pz = cz + oz * dist;
                    vis.transform.localPosition += new Vector3(px - b.center.x, topY - bottomY, pz - b.center.z);
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"Stone Round Table: could not show weapon: {e.Message}"); }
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
