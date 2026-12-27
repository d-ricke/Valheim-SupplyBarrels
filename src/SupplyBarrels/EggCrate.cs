using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// Egg Crate (sb_egg_crate): Valharvest's Food Crate (vh_piece_food_crate, open slatted wooden crate
    /// ~0.805 x 1.207 x 0.409 m) cloned and stripped of its pile meshes, pile volume and FoodCrate component,
    /// keeping the clean crate mesh, Container, Piece, WearNTear, ZNetView and colliders.
    /// Fallbacks: OdinsFoodBarrels' OH_Poteitr crate (potatoes removed), then a procedural slatted crate on a
    /// stripped piece_chest_wood clone.
    /// 4x2 container, 10 Wood at a Workbench, Comfort 0. Accepts eggs ("auto": ChickenEgg, AsksvinEgg and any
    /// item whose prefab or name contains "egg", except DragonEgg / egg sacs / eggplant).
    /// Shows a 4-layer rectangular egg pyramid: 4x6=24, 3x5=15, 2x4=8, 1x3=3 = 50 eggs, 1-to-1 by default.
    /// </summary>
    internal static class EggCrate
    {
        public const string Prefab = "sb_egg_crate";
        public const string DisplayName = "Egg Crate";
        public const string AutoAllowed = "auto";
        public const string Costs = "Wood:10:True";
        public const string Description = "A slatted wooden crate for eggs (4x2). Shows a pyramid of eggs that grows with the number stored, one egg shown per egg stored.";

        public const string FoodCratePrefab = "vh_piece_food_crate";
        public const string PotatoCratePrefab = "OH_Poteitr";

        public const string EggsName = "sb_egg_crate_eggs";
        public const string ProceduralCrateName = "sb_egg_crate_box";
        public const string ColliderName = "sb_egg_crate_colliders";

        // Measured on vh_piece_food_crate (root space): outer 0.805 x 1.207 x 0.409; inner wall faces
        // x = +-0.362, z = +-0.563; floor top y = 0.04; wall top 0.398, corner posts 0.409.
        // Triangular corner posts occupy the corners inside the diagonal from (0.362, 0.468) to (0.266, 0.563).
        public const float FoodInnerHalfX = 0.362f;
        public const float FoodInnerHalfZ = 0.563f;
        public const float FoodFloorY = 0.04f;
        public const float FoodRimY = 0.409f;

        public const int Layers = 4;
        public const int MaxEggs = 50;

        // Egg mesh: chunky Valheim-scaled ovoid, base at y = 0.
        public const float EggDiameter = 0.172f;
        public const float EggHeight = 0.215f;

        private const float Pitch = 0.176f;       // centre spacing in the bottom layer
        private const float LayerPitch = 0.150f;  // vertical rise per layer (eggs nestle into the gaps below)

        public static BarrelDef MakeDef() => new BarrelDef
        {
            Prefab = Prefab, DisplayName = DisplayName, Item = AutoAllowed, ItemAmount = 0,
            IsEggCrate = true, DefaultCosts = Costs, DefaultColumns = 4, DefaultRows = 2,
        };

        public static bool IsCrate(BarrelRuntime rt) => rt?.Def != null && rt.Def.IsEggCrate;

        // ------------------------------------------------------------------ allowed items

        public static bool IsAuto(string raw)
        {
            var t = (raw ?? "").Trim();
            return t.Length == 0 || t == "*" || t.Equals(AutoAllowed, StringComparison.OrdinalIgnoreCase);
        }

        private static readonly HashSet<string> VanillaEggs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ChickenEgg", "AsksvinEgg",
        };

        private static readonly string[] NotEggWords = { "dragonegg", "dragon_egg", "dragon egg", "eggsack", "egg_sack", "egg sack", "eggplant", "egg_plant" };

        /// <summary>Eggs: ChickenEgg, AsksvinEgg, or any item whose prefab or shared name contains "egg" (not DragonEgg, egg sacs, eggplant).</summary>
        public static bool IsEgg(ItemDrop.ItemData item)
        {
            if (item?.m_shared == null) return false;
            string prefab = BarrelLookup.ItemPrefabName(item) ?? "";
            string shared = item.m_shared.m_name ?? "";
            if (VanillaEggs.Contains(prefab)) return true;
            string p = prefab.ToLowerInvariant(), s = shared.ToLowerInvariant();
            foreach (var w in NotEggWords) if (p.Contains(w) || s.Contains(w)) return false;
            return p.Contains("egg") || s.Contains("egg");
        }

        /// <summary>"auto" (or empty / "*"): any egg; otherwise a comma-separated list of item prefab names.</summary>
        public static bool Allowed(BarrelRuntime rt, ItemDrop.ItemData item)
        {
            string raw = rt?.AllowedItems?.Value ?? AutoAllowed;
            if (IsAuto(raw)) return IsEgg(item);
            string name = BarrelLookup.ItemPrefabName(item) ?? "";
            string shared = item?.m_shared?.m_name ?? "";
            foreach (var part in raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string q = part.Trim();
                if (q.Equals(name, StringComparison.OrdinalIgnoreCase) || q.Equals(shared, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>Egg look key for tinting.</summary>
        internal static string KindOf(ItemDrop.ItemData item)
        {
            string p = (BarrelLookup.ItemPrefabName(item) ?? "").ToLowerInvariant();
            string s = (item?.m_shared?.m_name ?? "").ToLowerInvariant();
            string n = p + "|" + s;
            if (n.Contains("asksvin")) return "asksvin";
            if (n.Contains("volture") || n.Contains("vulture")) return "volture";
            if (n.Contains("seagull")) return "seagull";
            return "chicken";
        }

        // ------------------------------------------------------------------ registration

        private static GameObject FindPrefabAsset(string name, bool needContainer)
        {
            var go = PrefabManager.Instance.GetPrefab(name);
            if (go != null && (!needContainer || go.GetComponent<Container>() != null)) return go;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (c == null || c.name != name || c.scene.IsValid()) continue;
                    if (needContainer && (c.GetComponent<Container>() == null || c.GetComponent<Piece>() == null)) continue;
                    return c;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: search for {name} failed: {e.Message}"); }
            return null;
        }

        private static CraftingStation FindStation(string prefabName)
        {
            try
            {
                var go = PrefabManager.Instance.GetPrefab(prefabName);
                if (go == null)
                    foreach (var c in Resources.FindObjectsOfTypeAll<CraftingStation>())
                        if (c != null && c.gameObject.name == prefabName) { go = c.gameObject; break; }
                return go != null ? go.GetComponent<CraftingStation>() : null;
            }
            catch (Exception) { return null; }
        }

        private static void ApplyPlacement(Piece piece)
        {
            piece.m_notOnFloor = false;
            piece.m_inCeilingOnly = false;
        }

        private enum BaseKind { FoodCrate, PotatoCrate, Procedural }

        public static bool Register(BarrelRuntime rt, bool inMainScene)
        {
            BaseKind kind = BaseKind.FoodCrate;
            string baseName = FoodCratePrefab;
            GameObject basePrefab = FindPrefabAsset(FoodCratePrefab, true);
            if (basePrefab == null) { kind = BaseKind.PotatoCrate; baseName = PotatoCratePrefab; basePrefab = FindPrefabAsset(PotatoCratePrefab, true); }
            if (basePrefab == null)
            {
                kind = BaseKind.Procedural; baseName = "piece_chest_wood"; basePrefab = FindPrefabAsset(baseName, true);
                if (basePrefab == null) { baseName = "piece_chest"; basePrefab = FindPrefabAsset(baseName, true); }
            }
            if (basePrefab == null)
            {
                if (inMainScene) Plugin.Log?.LogError($"{DisplayName}: none of {FoodCratePrefab}, {PotatoCratePrefab}, piece_chest_wood or piece_chest found.");
                return false;
            }

            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(Prefab, basePrefab);
            if (clone == null) return false;
            var container = clone.GetComponent<Container>();
            if (container == null)
            {
                Plugin.Log?.LogError($"{baseName} has no Container component; cannot build {DisplayName}.");
                return false;
            }
            container.m_width = Plugin.ColumnsOf(rt);
            container.m_height = Plugin.RowsOf(rt);
            container.m_name = DisplayName;
            container.m_defaultItems = new DropTable();
            container.m_autoDestroyEmpty = false;

            var piece = clone.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_craftingStation = null;
                piece.m_name = DisplayName;
                piece.m_description = Description;
                piece.m_enabled = rt.Enabled.Value;
                piece.m_comfort = 0;
                ApplyPlacement(piece);
            }

            CrateInterior interior = FoodInterior();
            try { interior = BuildCrate(clone, container, kind); }
            catch (Exception e) { Plugin.Log?.LogError($"{DisplayName}: modelling failed: {e}"); }

            // Hammer icon: the crate with a full, neat pyramid of eggs.
            Sprite icon = null;
            var eggs = clone.transform.Find(EggsName);
            try
            {
                var demo = new List<string>();
                for (int i = 0; i < _layout.Count; i++) demo.Add(i % 7 == 3 ? "asksvin" : "chicken");
                SetEggs(eggs, demo, 1f);
                icon = BarrelIcons.Render(clone, DisplayName);
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: icon render failed: {e.Message}"); }
            finally { SetEggs(eggs, null, 1f); }
            if (icon == null && piece != null) icon = piece.m_icon;
            if (icon != null && piece != null) piece.m_icon = icon;

            if (clone.GetComponent<EggCrateDisplay>() == null) clone.AddComponent<EggCrateDisplay>();

            var cfg = new PieceConfig
            {
                Name = DisplayName,
                Description = Description,
                PieceTable = PieceTables.Hammer,
                Category = Plugin.Category,
                Icon = icon,
                Enabled = rt.Enabled.Value,
                CraftingStation = CraftingStations.Workbench,
            };
            foreach (var part in Costs.Split(','))
            {
                var bits = part.Split(':');
                cfg.AddRequirement(bits[0].Trim(), int.Parse(bits[1].Trim()), true);
            }

            if (!PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg)))
            {
                Plugin.Log?.LogError($"Jotunn refused to add piece {Prefab}.");
                return false;
            }
            rt.PrefabObject = clone;
            Plugin.ApplyPieceSettingsSafe(rt);
            var built = clone.GetComponent<Piece>();
            if (built != null)
            {
                var station = FindStation("piece_workbench");
                if (station != null) built.m_craftingStation = station;
                built.m_comfort = 0;
                ApplyPlacement(built);
            }

            if (inMainScene)
            {
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.Category); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Late PieceTable registration note for {Prefab}: {e.Message}"); }
            }
            Plugin.Log?.LogInfo($"{DisplayName} registered (base: {baseName}, {container.m_width}x{container.m_height}, station piece_workbench, cost {Costs}, " +
                                $"interior {interior.HalfX * 2f:0.###} x {interior.HalfZ * 2f:0.###} m, floor y {interior.FloorY:0.###}, rim y {interior.RimY:0.###}, " +
                                $"pyramid {LayoutSummary()}, 1:1 mode {(Plugin.EggCrateOneToOne == null || Plugin.EggCrateOneToOne.Value ? "on" : "off")}, icon {(icon != null ? "rendered" : "missing")}).");
            return true;
        }

        // ------------------------------------------------------------------ prefab build

        internal struct CrateInterior
        {
            public float HalfX, HalfZ, FloorY, RimY, CenterX, CenterZ;
            public bool CornerPosts;
        }

        private static CrateInterior FoodInterior() => new CrateInterior
        {
            HalfX = FoodInnerHalfX, HalfZ = FoodInnerHalfZ, FloorY = FoodFloorY, RimY = FoodRimY, CornerPosts = true,
        };

        private static bool IsFoodCrateComponent(Component c)
        {
            if (!(c is MonoBehaviour)) return false;
            string tn = c.GetType().Name;
            return tn == "FoodCrate" || tn == "LegacyBoxMigrator";
        }

        private static CrateInterior BuildCrate(GameObject clone, Container container, BaseKind kind)
        {
            var root = clone.transform;
            int removedComps = 0, removedObjs = 0;

            // Valharvest's FoodCrate behaviour (runtime item piles) must not run on the egg crate.
            foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                if (IsFoodCrateComponent(mb)) { UnityEngine.Object.DestroyImmediate(mb); removedComps++; }
            }

            if (kind == BaseKind.FoodCrate)
            {
                var kill = new List<GameObject>();
                foreach (var t in clone.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || t == root) continue;
                    string n = t.name ?? "";
                    if (n.StartsWith("pile_", StringComparison.OrdinalIgnoreCase) || n == "runtime_item_pile") kill.Add(t.gameObject);
                }
                foreach (var g in kill) { if (g != null) { UnityEngine.Object.DestroyImmediate(g); removedObjs++; } }
            }
            else if (kind == BaseKind.PotatoCrate)
            {
                // OH_Poteitr: New/Closed (crate + BoxCollider) with potato children; New/Open is the unused open state.
                var kill = new List<GameObject>();
                foreach (var t in clone.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || t == root) continue;
                    string n = t.name ?? "";
                    if (n == "Open" || n.StartsWith("default", StringComparison.OrdinalIgnoreCase)) kill.Add(t.gameObject);
                }
                foreach (var g in kill) { if (g != null) { UnityEngine.Object.DestroyImmediate(g); removedObjs++; } }
                foreach (var lg in clone.GetComponentsInChildren<LODGroup>(true)) if (lg != null) lg.enabled = false;
            }

            Material src = null, fallback = null;
            int layer = clone.layer;
            bool haveLayer = false;
            foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var mm in r.sharedMaterials ?? new Material[0])
                {
                    if (mm == null || mm.shader == null) continue;
                    if (fallback == null && !mm.shader.name.Contains("Snow")) fallback = mm;
                    if (src == null && mm.shader.name == "Custom/Piece") src = mm;
                }
            }
            if (src == null) src = fallback;
            _srcMaterial = src;
            foreach (var c in clone.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || c.isTrigger) continue;
                layer = c.gameObject.layer;
                haveLayer = true;
                break;
            }
            if (!haveLayer)
            {
                int pieceLayer = LayerMask.NameToLayer("piece");
                if (pieceLayer >= 0) layer = pieceLayer;
            }

            CrateInterior interior;
            if (kind == BaseKind.Procedural)
            {
                // Strip the wooden chest and build a slatted crate of the Food Crate's size.
                foreach (var lg in clone.GetComponentsInChildren<LODGroup>(true)) if (lg != null) lg.enabled = false;
                foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    r.forceRenderingOff = true;
                    r.enabled = false;
                }
                foreach (var c in clone.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
                container.m_open = null;
                container.m_closed = null;
                foreach (var bh in clone.GetComponentsInChildren<Behaviour>(true))
                {
                    if (bh == null) continue;
                    string tn = bh.GetType().Name;
                    if (tn == "Animation" || tn == "Animator") bh.enabled = false;
                }
                var box = new GameObject(ProceduralCrateName);
                box.transform.SetParent(root, false);
                box.layer = layer;
                var mesh = BuildProceduralCrateMesh();
                _meshes.Add(mesh);
                box.AddComponent<MeshFilter>().sharedMesh = mesh;
                box.AddComponent<MeshRenderer>().sharedMaterial = MakeMaterial(src, "crate", "sb_egg_crate_wood");
                var cols = new GameObject(ColliderName);
                cols.transform.SetParent(root, false);
                cols.layer = layer;
                var bc = cols.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, FoodRimY * 0.5f, 0f);
                bc.size = new Vector3(0.805f, FoodRimY, 1.207f);
                interior = FoodInterior();
                interior.CornerPosts = false;
            }
            else
            {
                foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    r.enabled = true;
                    r.forceRenderingOff = false;
                }
                interior = MeasureInterior(clone, kind);
            }

            // Eggs (all hidden on the prefab: the placement ghost shows the empty crate).
            _layout = BuildLayout(interior);
            var eggsRoot = new GameObject(EggsName);
            eggsRoot.transform.SetParent(root, false);
            eggsRoot.layer = layer;
            var eggMesh = BuildEggMesh();
            _meshes.Add(eggMesh);
            for (int i = 0; i < _layout.Count; i++)
            {
                var go = new GameObject("sb_egg_" + i.ToString("00"));
                go.layer = layer;
                go.transform.SetParent(eggsRoot.transform, false);
                go.transform.localPosition = _layout[i].Pos;
                go.transform.localRotation = _layout[i].Rot;
                go.AddComponent<MeshFilter>().sharedMesh = eggMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = EggMaterial(src, "chicken");
                go.SetActive(false);
            }

            try
            {
                var wnt = clone.GetComponent<WearNTear>();
                if (wnt != null)
                {
                    wnt.m_materialType = WearNTear.MaterialType.Wood;
                    wnt.m_burnable = true;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: could not set wear type: {e.Message}"); }

            Plugin.Log?.LogInfo($"{DisplayName}: base {kind}, removed {removedComps} Valharvest crate components and {removedObjs} pile/potato objects; " +
                                $"egg mesh {eggMesh.vertexCount} verts x {_layout.Count}; layer {layer}({LayerMask.LayerToName(layer)}).");
            return interior;
        }

        /// <summary>
        /// Interior bounds in root space from the crate meshes' vertices (when readable): inner wall faces are the
        /// dominant |x| / |z| vertex bands inside the outer shell; the floor is the lowest sizeable upward band.
        /// Falls back to renderer bounds minus a wall thickness, or the measured Food Crate values.
        /// </summary>
        private static CrateInterior MeasureInterior(GameObject clone, BaseKind kind)
        {
            var def = FoodInterior();
            if (kind == BaseKind.PotatoCrate) def.CornerPosts = false;
            try
            {
                var root = clone.transform;
                var pts = new List<Vector3>();
                Bounds rb = new Bounds();
                bool haveRb = false;
                foreach (var mf in clone.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var r = mf.GetComponent<Renderer>();
                    if (r == null) continue;
                    if (!haveRb) { rb = r.bounds; haveRb = true; } else rb.Encapsulate(r.bounds);
                    if (!mf.sharedMesh.isReadable) continue;
                    var verts = mf.sharedMesh.vertices;
                    var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    foreach (var v in verts) pts.Add(m.MultiplyPoint3x4(v));
                }
                if (pts.Count < 8)
                {
                    if (!haveRb) return def;
                    // Renderer bounds fallback.
                    Vector3 mn = root.InverseTransformPoint(rb.min), mx = root.InverseTransformPoint(rb.max);
                    float hx = (mx.x - mn.x) * 0.5f - 0.04f, hz = (mx.z - mn.z) * 0.5f - 0.04f;
                    if (hx < 0.15f || hz < 0.15f) return def;
                    return new CrateInterior { HalfX = hx, HalfZ = hz, FloorY = mn.y + 0.04f, RimY = mx.y, CenterX = (mn.x + mx.x) * 0.5f, CenterZ = (mn.z + mx.z) * 0.5f, CornerPosts = kind == BaseKind.FoodCrate };
                }

                Vector3 bmin = pts[0], bmax = pts[0];
                foreach (var p in pts) { bmin = Vector3.Min(bmin, p); bmax = Vector3.Max(bmax, p); }
                float cx = (bmin.x + bmax.x) * 0.5f, cz = (bmin.z + bmax.z) * 0.5f;
                float outerX = (bmax.x - bmin.x) * 0.5f, outerZ = (bmax.z - bmin.z) * 0.5f;
                float h = bmax.y - bmin.y;

                float InnerHalf(int axis, float center, float outer)
                {
                    var vals = new List<float>();
                    foreach (var p in pts)
                    {
                        if (p.y < bmin.y + h * 0.2f || p.y > bmin.y + h * 0.9f) continue;
                        float a = Mathf.Abs((axis == 0 ? p.x : p.z) - center);
                        if (a > outer * 0.5f && a < outer - 0.004f) vals.Add(a);
                    }
                    if (vals.Count == 0) return outer - 0.04f;
                    vals.Sort();
                    // cluster and pick the cluster with the most vertices (the inner wall face)
                    float best = vals[vals.Count - 1];
                    int bestCount = 0;
                    int i = 0;
                    while (i < vals.Count)
                    {
                        int j = i;
                        while (j + 1 < vals.Count && vals[j + 1] - vals[i] < 0.012f) j++;
                        int count = j - i + 1;
                        if (count > bestCount) { bestCount = count; best = vals[j]; }
                        i = j + 1;
                    }
                    return best;
                }

                float floor = bmin.y;
                {
                    var ys = new List<float>();
                    foreach (var p in pts) if (p.y < bmin.y + h * 0.35f) ys.Add(p.y);
                    ys.Sort();
                    // highest y band in the lower part that holds a good share of vertices = floor top
                    int i = 0;
                    float bestY = bmin.y;
                    while (i < ys.Count)
                    {
                        int j = i;
                        while (j + 1 < ys.Count && ys[j + 1] - ys[i] < 0.006f) j++;
                        if (j - i + 1 >= 8) bestY = ys[j];
                        i = j + 1;
                    }
                    floor = bestY;
                }

                var res = new CrateInterior
                {
                    HalfX = InnerHalf(0, cx, outerX),
                    HalfZ = InnerHalf(2, cz, outerZ),
                    FloorY = floor,
                    RimY = bmax.y,
                    CenterX = cx,
                    CenterZ = cz,
                    CornerPosts = kind == BaseKind.FoodCrate,
                };
                if (res.HalfX < 0.15f || res.HalfZ < 0.15f) return def;
                return res;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"{DisplayName}: interior measurement failed, using defaults: {e.Message}");
                return def;
            }
        }

        // ------------------------------------------------------------------ pyramid layout

        internal struct EggPlacement { public Vector3 Pos; public Quaternion Rot; public int Layer; }

        private static List<EggPlacement> _layout = new List<EggPlacement>();
        internal static int PyramidCapacity => _layout.Count;

        private static float Jit(int i, int k)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + k * 668265263 + 4243);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f * 2f - 1f;
            }
        }

        // Corner-post diagonal of the Food Crate, relative to the interior centre (|x| + |z| form).
        private static float PostClearance(float x, float z, CrateInterior it)
        {
            float ax = Mathf.Abs(x - it.CenterX), az = Mathf.Abs(z - it.CenterZ);
            float c = Mathf.Min(it.HalfX - ax, it.HalfZ - az);
            if (it.CornerPosts)
            {
                // diagonal from (halfX, halfZ - 0.095) to (halfX - 0.096, halfZ)
                float px = it.HalfX, pz = it.HalfZ;
                Vector2 a = new Vector2(px, pz - 0.095f), b = new Vector2(px - 0.096f, pz), p = new Vector2(ax, az);
                Vector2 d = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
                float dist = Vector2.Distance(p, a + d * t);
                // outside (interior side) if cross product sign matches interior
                float cross = d.x * (p.y - a.y) - d.y * (p.x - a.x);
                float crossIn = d.x * (0f - a.y) - d.y * (0f - a.x);
                if (Mathf.Sign(cross) != Mathf.Sign(crossIn) && !(ax < b.x) && !(az < a.y)) dist = -dist;
                if (ax > b.x && az > a.y) c = Mathf.Min(c, dist);
            }
            return c;
        }

        /// <summary>
        /// Rectangular pyramid, bottom-up. On the Food Crate: 4x6=24, 3x5=15, 2x4=8, 1x3=3 (50). Each upper layer
        /// drops one egg per axis and sits nestled in the gaps of the layer below. For other crate sizes the bottom
        /// grid is chosen as the largest centred grid whose eggs (0.172 m) clear the walls and corner posts.
        /// Fill order inside a layer runs from the middle outward so partial layers look heaped.
        /// </summary>
        private static List<EggPlacement> BuildLayout(CrateInterior it)
        {
            var list = new List<EggPlacement>();
            float r = EggDiameter * 0.5f;
            float pitch = Pitch;
            int nx = 4, nz = 6;

            bool Fits(int ax, int az, float p)
            {
                for (int i = 0; i < ax; i++)
                    for (int j = 0; j < az; j++)
                    {
                        float x = it.CenterX + (i - (ax - 1) * 0.5f) * p;
                        float z = it.CenterZ + (j - (az - 1) * 0.5f) * p;
                        if (PostClearance(x, z, it) < r + 0.002f) return false;
                    }
                return true;
            }

            // Fit: shrink pitch slightly if needed, else drop to smaller grids.
            var candidates = new (int x, int z)[] { (4, 6), (6, 4), (4, 5), (5, 4), (3, 6), (6, 3), (3, 5), (5, 3), (3, 4), (4, 3), (2, 4), (4, 2), (2, 3), (3, 2), (2, 2) };
            bool found = false;
            foreach (var cd in candidates)
            {
                foreach (float p in new[] { Pitch, 0.170f, 0.164f })
                {
                    if (Fits(cd.x, cd.z, p)) { nx = cd.x; nz = cd.z; pitch = p; found = true; break; }
                }
                if (found) break;
            }
            if (!found) { nx = 2; nz = 2; pitch = 0.16f; }

            _layerCounts.Clear();
            int idx = 0;
            float prevPitchX = pitch, prevPitchZ = pitch;
            int prevNx = nx, prevNz = nz;
            for (int L = 0; L < Layers; L++)
            {
                int lx = nx - L, lz = nz - L;
                if (lx < 1 || lz < 1) break;
                // slight stagger so upper eggs settle into the hollows between the eggs below
                float y = it.FloorY + 0.004f + L * LayerPitch;
                var cells = new List<(float x, float z, float d)>();
                for (int i = 0; i < lx; i++)
                    for (int j = 0; j < lz; j++)
                    {
                        float x = it.CenterX + (i - (lx - 1) * 0.5f) * pitch;
                        float z = it.CenterZ + (j - (lz - 1) * 0.5f) * pitch;
                        cells.Add((x, z, x * x * 0.6f + z * z));
                    }
                cells.Sort((a, b) => a.d.CompareTo(b.d));
                int placed = 0;
                foreach (var c in cells)
                {
                    float x = c.x + 0.004f * Jit(idx, 1);
                    float z = c.z + 0.004f * Jit(idx, 2);
                    float yaw = 180f * Jit(idx, 3);
                    float tiltA = (L == 0 ? 3f : 6f) * Jit(idx, 4);
                    float tiltB = (L == 0 ? 3f : 6f) * Jit(idx, 5);
                    list.Add(new EggPlacement
                    {
                        Pos = new Vector3(x, y, z),
                        Rot = Quaternion.Euler(tiltA, yaw, tiltB),
                        Layer = L,
                    });
                    idx++;
                    placed++;
                }
                _layerCounts.Add(placed);
                prevNx = lx; prevNz = lz; prevPitchX = pitch; prevPitchZ = pitch;
            }
            _ = prevPitchX; _ = prevPitchZ; _ = prevNx; _ = prevNz;
            return list;
        }

        private static readonly List<int> _layerCounts = new List<int>();

        private static string LayoutSummary()
        {
            var parts = new List<string>();
            foreach (var c in _layerCounts) parts.Add(c.ToString());
            return string.Join("+", parts) + "=" + _layout.Count;
        }

        /// <summary>Stored eggs: total count, capacity (slots x max stack), and one kind per stored egg (inventory slot order).</summary>
        internal static List<string> Compute(Inventory inv, out int total, out int capacity)
        {
            total = 0;
            capacity = 0;
            var kinds = new List<string>();
            if (inv == null) return kinds;
            try { capacity = Mathf.Max(0, inv.GetWidth() * inv.GetHeight()); } catch (Exception) { capacity = 8; }
            int stack = 0;
            var items = new List<ItemDrop.ItemData>(inv.GetAllItems());
            items.Sort((a, b) =>
            {
                int ay = a?.m_gridPos.y ?? 0, by = b?.m_gridPos.y ?? 0;
                if (ay != by) return ay.CompareTo(by);
                return (a?.m_gridPos.x ?? 0).CompareTo(b?.m_gridPos.x ?? 0);
            });
            foreach (var it in items)
            {
                if (it == null) continue;
                int s = Mathf.Max(0, it.m_stack);
                total += s;
                if (it.m_shared != null) stack = Mathf.Max(stack, it.m_shared.m_maxStackSize);
                string k = KindOf(it);
                for (int q = 0; q < s && kinds.Count < MaxEggs; q++) kinds.Add(k);
            }
            capacity *= Mathf.Max(1, stack > 0 ? stack : 20);
            return kinds;
        }

        internal static int VisibleEggs(int total, int capacity)
        {
            int cap = Mathf.Max(1, PyramidCapacity);
            if (total <= 0) return 0;
            bool oneToOne = Plugin.EggCrateOneToOne == null || Plugin.EggCrateOneToOne.Value;
            if (oneToOne) return Mathf.Clamp(total, 0, cap);
            float frac = Mathf.Clamp01(total / (float)Mathf.Max(1, capacity));
            return Mathf.Clamp(Mathf.CeilToInt(frac * cap - 0.0001f), 1, cap);
        }

        internal static void SetEggs(Transform eggs, List<string> kinds, float scale)
        {
            if (eggs == null) return;
            int count = kinds == null ? 0 : Mathf.Min(kinds.Count, _layout.Count);
            for (int c = 0; c < eggs.childCount; c++)
            {
                var ch = eggs.GetChild(c);
                if (!ch.name.StartsWith("sb_egg_", StringComparison.Ordinal)) continue;
                int idx;
                if (!int.TryParse(ch.name.Substring(ch.name.Length - 2), out idx)) continue;
                bool on = idx < count;
                if (ch.gameObject.activeSelf != on) ch.gameObject.SetActive(on);
                if (!on) continue;
                ch.localScale = new Vector3(scale, scale, scale);
                var mr = ch.GetComponent<MeshRenderer>();
                var mat = EggMaterial(_srcMaterial, kinds[idx]);
                if (mr != null && mat != null && mr.sharedMaterial != mat) mr.sharedMaterial = mat;
            }
        }

        // ------------------------------------------------------------------ meshes

        private static readonly List<Mesh> _meshes = new List<Mesh>();

        private sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            public int Add(Vector3 p, Vector3 n, Vector2 uv) { V.Add(p); N.Add(n.normalized); UV.Add(uv); return V.Count - 1; }

            public void Tri(int a, int b, int c, Vector3 want)
            {
                Vector3 fn = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (Vector3.Dot(fn, want) < 0f) { int s = b; b = c; c = s; }
                T.Add(a); T.Add(b); T.Add(c);
            }

            public void Quad(int a, int b, int c, int d, Vector3 want)
            {
                Tri(a, b, c, want);
                Tri(a, c, d, want);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(V);
                m.SetNormals(N);
                m.SetUVs(0, UV);
                var cols = new Color[V.Count];
                for (int k = 0; k < cols.Length; k++) cols[k] = Color.white;
                m.colors = cols;
                m.subMeshCount = 1;
                m.SetTriangles(T, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        /// <summary>Smooth ovoid egg: widest a little below the middle, rounded base, narrower top. Base at y = 0.</summary>
        private static Mesh BuildEggMesh()
        {
            var mb = new MB();
            const int rings = 14, segs = 18;
            float R = EggDiameter * 0.5f, H = EggHeight;
            var grid = new int[rings + 1][];
            for (int i = 0; i <= rings; i++)
            {
                float t = (float)i / rings;                 // 0 bottom .. 1 top
                float phi = t * Mathf.PI;                   // 0 .. pi
                float y = (1f - Mathf.Cos(phi)) * 0.5f;     // 0 .. 1
                float rr = Mathf.Sin(phi);
                // egg asymmetry: narrower toward the top
                float taper = 1f - 0.28f * (y - 0.42f) * Mathf.Clamp01((y - 0.42f) / 0.58f) * 2.2f;
                taper = Mathf.Clamp(taper, 0.55f, 1.04f);
                if (y < 0.42f) taper = 1f + 0.04f * Mathf.Sin(y / 0.42f * Mathf.PI);
                rr *= taper;
                grid[i] = new int[segs + 1];
                for (int s = 0; s <= segs; s++)
                {
                    float a = (float)s / segs * Mathf.PI * 2f;
                    Vector3 p = new Vector3(Mathf.Cos(a) * rr * R, y * H, Mathf.Sin(a) * rr * R);
                    // normal from profile derivative (approx): radial + vertical slope
                    float drdy = Mathf.Cos(phi) / Mathf.Max(0.05f, Mathf.Sin(phi));
                    Vector3 n = new Vector3(Mathf.Cos(a), -drdy * (R / H) * 0.9f, Mathf.Sin(a));
                    if (i == 0) n = Vector3.down;
                    if (i == rings) n = Vector3.up;
                    grid[i][s] = mb.Add(p, n, new Vector2((float)s / segs, y));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < segs; s++)
                {
                    int a = grid[i][s], b = grid[i][s + 1], c = grid[i + 1][s + 1], d = grid[i + 1][s];
                    Vector3 mid = (mb.V[a] + mb.V[b] + mb.V[c] + mb.V[d]) * 0.25f;
                    Vector3 want = new Vector3(mid.x, 0f, mid.z);
                    if (want.sqrMagnitude < 1e-8f) want = Vector3.up;
                    mb.Quad(a, d, c, b, want);
                }
            return mb.Build("sb_egg");
        }

        /// <summary>Procedural slatted wooden crate, Food Crate size (0.805 x 1.207 x 0.409), floor at 0.04.</summary>
        private static Mesh BuildProceduralCrateMesh()
        {
            var mb = new MB();
            float hx = 0.4025f, hz = 0.6035f, wall = 0.04f, top = 0.398f, floor = 0.04f;
            void Box(Vector3 c, Vector3 s)
            {
                Vector3 h = s * 0.5f;
                Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                for (int f = 0; f < 6; f++)
                {
                    Vector3 nn = n[f];
                    Vector3 u = Mathf.Abs(nn.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 v = Vector3.Cross(nn, u);
                    Vector3 fc = c + Vector3.Scale(nn, h);
                    float hu = Mathf.Abs(Vector3.Dot(u, h)) > 0f ? Mathf.Abs(u.x) * h.x + Mathf.Abs(u.y) * h.y + Mathf.Abs(u.z) * h.z : 0f;
                    float hv = Mathf.Abs(v.x) * h.x + Mathf.Abs(v.y) * h.y + Mathf.Abs(v.z) * h.z;
                    int i0 = mb.Add(fc - u * hu - v * hv, nn, new Vector2(0, 0));
                    int i1 = mb.Add(fc + u * hu - v * hv, nn, new Vector2(1, 0));
                    int i2 = mb.Add(fc + u * hu + v * hv, nn, new Vector2(1, 1));
                    int i3 = mb.Add(fc - u * hu + v * hv, nn, new Vector2(0, 1));
                    mb.Quad(i0, i1, i2, i3, nn);
                }
            }
            // floor planks
            Box(new Vector3(0f, floor * 0.5f, 0f), new Vector3(hx * 2f, floor, hz * 2f));
            // corner posts
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Box(new Vector3(sx * (hx - wall * 0.5f), (top + 0.011f) * 0.5f, sz * (hz - wall * 0.5f)), new Vector3(wall, top + 0.011f, wall));
            // two slat bands per side with a gap
            float[] bandY = { floor + 0.081f, top - 0.081f };
            foreach (float y in bandY)
            {
                foreach (float sx in new[] { -1f, 1f })
                    Box(new Vector3(sx * (hx - wall * 0.5f), y, 0f), new Vector3(wall, 0.162f, hz * 2f - wall * 2f));
                foreach (float sz in new[] { -1f, 1f })
                    Box(new Vector3(0f, y, sz * (hz - wall * 0.5f)), new Vector3(hx * 2f - wall * 2f, 0.162f, wall));
            }
            return mb.Build("sb_egg_crate_box");
        }

        // ------------------------------------------------------------------ materials & textures

        private static Material _srcMaterial;

        private static void SetIf2D(Material m, string slot, Texture tex)
        {
            try { if (m.HasProperty(slot)) m.SetTexture(slot, tex); } catch (Exception) { }
        }

        private static Material NewPieceMaterial(Material src, string name)
        {
            Material m = null;
            if (src != null && src.shader != null && src.shader.name == "Custom/Piece") m = new Material(src);
            if (m == null)
            {
                var sh = Shader.Find("Custom/Piece");
                if (sh == null && src != null) m = new Material(src);
                else if (sh != null) m = new Material(sh);
            }
            if (m == null) m = new Material(Shader.Find("Standard"));
            m.name = name;
            return m;
        }

        private static void FinishOpaque(Material m)
        {
            foreach (var p in new[] { "_Cutoff", "_Moss", "_MossAmount", "_Wear", "_Snow", "_SnowAmount" })
                if (m.HasProperty(p)) m.SetFloat(p, 0f);
            foreach (var k in new[] { "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON", "_METALLICGLOSSMAP", "_SPECGLOSSMAP", "_EMISSION" }) m.DisableKeyword(k);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
        }

        private const int TexSize = 64;

        private static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static Texture2D MakeTex(string name, Color32[] px, bool linear)
        {
            var t = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 1,
            };
            t.SetPixels32(px);
            t.Apply(true, false);
            return t;
        }

        /// <summary>Height-derived tangent-space normal map encoded (nx, ny, nz, nx), safe for DXT5nm and RGB unpacking on DX11.</summary>
        private static Color32[] NormalFromHeight(float[] h, float strength)
        {
            int n = TexSize;
            var o = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float hl = h[y * n + Mod(x - 1, n)], hr = h[y * n + Mod(x + 1, n)];
                    float hd = h[Mod(y - 1, n) * n + x], hu = h[Mod(y + 1, n) * n + x];
                    var nv = new Vector3(-(hr - hl) * 0.5f * strength, -(hu - hd) * 0.5f * strength, 1f).normalized;
                    byte rr = (byte)Mathf.RoundToInt((nv.x * 0.5f + 0.5f) * 255f);
                    byte gg = (byte)Mathf.RoundToInt((nv.y * 0.5f + 0.5f) * 255f);
                    byte bb = (byte)Mathf.RoundToInt((nv.z * 0.5f + 0.5f) * 255f);
                    o[y * n + x] = new Color32(rr, gg, bb, rr);
                }
            return o;
        }

        private static Color32 CB(float r, float g, float b) =>
            new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255), 255);

        private static Texture2D _eggAlb, _eggNrm, _crateAlb, _crateNrm;

        private static void BuildEggPixels()
        {
            if (_eggAlb != null) return;
            int n = TexSize;
            var alb = new Color32[n * n];
            var hgt = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    float grain = Hash01(x, y, 5);
                    float blotch = Hash01(x / 4, y / 4, 8);
                    float t = 0.94f + 0.06f * grain - 0.03f * blotch;
                    float r = 246f * t, g = 232f * t, b = 204f * t;
                    float speck = Hash01(x, y, 19);
                    float h = 0.5f + 0.08f * grain;
                    if (speck > 0.955f) { r *= 0.80f; g *= 0.72f; b *= 0.62f; h -= 0.05f; }
                    else if (speck > 0.92f) { r *= 0.90f; g *= 0.85f; b *= 0.76f; }
                    alb[idx] = CB(r, g, b);
                    hgt[idx] = h;
                }
            _eggAlb = MakeTex("sb_egg_shell", alb, false);
            _eggNrm = MakeTex("sb_egg_shell_normal", NormalFromHeight(hgt, 0.6f), true);
        }

        private static void BuildCratePixels()
        {
            if (_crateAlb != null) return;
            int n = TexSize;
            var alb = new Color32[n * n];
            var hgt = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    float u = (x + 0.5f) / n;
                    float lines = 0.5f + 0.5f * Mathf.Sin((u * 9f + Hash01(0, y / 3, 3) * 0.8f) * Mathf.PI * 2f);
                    float grain = Hash01(x, y, 11);
                    float t = 0.62f + 0.18f * lines + 0.08f * grain;
                    alb[idx] = CB(176f * t + 14f, 128f * t + 10f, 78f * t + 6f);
                    hgt[idx] = t;
                }
            _crateAlb = MakeTex("sb_egg_crate_wood", alb, false);
            _crateNrm = MakeTex("sb_egg_crate_wood_normal", NormalFromHeight(hgt, 1.4f), true);
        }

        private static Material MakeMaterial(Material src, string style, string name)
        {
            BuildCratePixels();
            var m = NewPieceMaterial(src, name);
            SetIf2D(m, "_MainTex", _crateAlb);
            SetIf2D(m, "_BumpMap", _crateNrm);
            foreach (var s in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex" }) SetIf2D(m, s, null);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            FinishOpaque(m);
            return m;
        }

        private static readonly Dictionary<string, Material> _eggMats = new Dictionary<string, Material>(StringComparer.Ordinal);

        private static Color TintOf(string kind)
        {
            switch (kind)
            {
                case "asksvin": return new Color(0.80f, 0.86f, 0.74f);   // pale mossy green
                case "volture": return new Color(0.86f, 0.80f, 0.70f);   // dusky tan
                case "seagull": return new Color(0.90f, 0.90f, 0.82f);   // pale grey-cream
                default: return Color.white;                              // warm cream chicken egg
            }
        }

        internal static Material EggMaterial(Material src, string kind)
        {
            if (src != null) _srcMaterial = src;
            kind = kind ?? "chicken";
            if (_eggMats.TryGetValue(kind, out var cached) && cached != null) return cached;
            BuildEggPixels();
            var m = NewPieceMaterial(_srcMaterial, "sb_egg_" + kind);
            SetIf2D(m, "_MainTex", _eggAlb);
            SetIf2D(m, "_BumpMap", _eggNrm);
            foreach (var s in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex" }) SetIf2D(m, s, null);
            if (m.HasProperty("_Color")) m.SetColor("_Color", TintOf(kind));
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.28f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.28f);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.4f);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            FinishOpaque(m);
            _eggMats[kind] = m;
            return m;
        }
    }

    public class EggCrateDisplay : MonoBehaviour
    {
        private static readonly List<EggCrateDisplay> Live = new List<EggCrateDisplay>();
        private Container _container;
        private Inventory _inventory;
        private Action _handler;
        private Transform _eggs;
        private string _signature;
        private float _pollTimer;
        private bool _ghost;
        private ZNetView _nview;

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
                _eggs = transform.Find(EggCrate.EggsName);
                _nview = GetComponent<ZNetView>();
                _ghost = IsPreview();
                if (_ghost) { EggCrate.SetEggs(_eggs, null, 1f); return; }
                Live.Add(this);
                Hook();
                Refresh();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Egg Crate display Awake failed (ignored): {e}"); }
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
            _pollTimer += Time.deltaTime;
            if (_pollTimer < 0.5f) return;
            _pollTimer = 0f;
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
            catch (Exception e) { Plugin.Log?.LogWarning($"Egg Crate display refresh failed: {e.Message}"); }
        }

        internal void RefreshFromLoad()
        {
            if (_ghost && !Recheck()) return;
            try { Hook(); _signature = null; Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Egg Crate load refresh failed: {e.Message}"); }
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

        private void Refresh()
        {
            if (_ghost) return;
            if (_eggs == null) _eggs = transform.Find(EggCrate.EggsName);
            if (_eggs == null) return;
            if (_inventory == null) Hook();
            bool show = Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value;
            float scale = Plugin.VisualScale != null ? Mathf.Clamp(Plugin.VisualScale.Value, 0.6f, 1.4f) : 1f;
            var kinds = EggCrate.Compute(_inventory, out int total, out int capacity);
            int visible = show ? EggCrate.VisibleEggs(total, capacity) : 0;
            if (kinds.Count > visible) kinds.RemoveRange(visible, kinds.Count - visible);
            while (kinds.Count < visible) kinds.Add("chicken");
            string sig = visible + "|" + total + "|" + capacity + "|" + scale.ToString("0.###") + "|" + string.Join(",", kinds);
            if (sig == _signature) return;
            _signature = sig;
            EggCrate.SetEggs(_eggs, kinds, scale);
        }
    }

    [HarmonyPatch(typeof(Container), "Awake")]
    internal static class EggCrate_Container_Awake
    {
        private static void Postfix(Container __instance)
        {
            try { __instance?.GetComponent<EggCrateDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Egg Crate Container.Awake postfix failed (ignored): {e}"); }
        }
    }

    [HarmonyPatch(typeof(Container), "Load")]
    internal static class EggCrate_Container_Load
    {
        private static void Postfix(Container __instance)
        {
            try { __instance?.GetComponent<EggCrateDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Egg Crate Container.Load postfix failed (ignored): {e}"); }
        }
    }
}
