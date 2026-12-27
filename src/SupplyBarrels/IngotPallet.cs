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
    /// <summary>
    /// Ingot Pallet (sb_ingot_pallet): a low Norse timber pallet (3 bottom stringer runners along Z, 6 chamfered
    /// rough-hewn deck planks across X with dark gaps and iron/wood pegs), ~1.00 m wide (X) x 0.80 m deep (Z) x
    /// 0.11 m tall, grounded at y = 0. It is a real floor Container (stripped piece_chest_wood clone keeping
    /// Container, Piece, WearNTear, ZNetView), so Craft From Containers pulls from it like a chest.
    /// 2x1 grid. Accepts metal ingots/bars ("auto": Tin, Copper, Bronze, Iron, Silver, BlackMetal, Flametal,
    /// FlametalNew, plus modded items with "ingot" in the name, or Material-typed "metalbar"/"_bar" items).
    /// Shows one beveled trapezoid ingot per stored bar, up to 50 (5 layers x 2 rows x 5 bars), bottom-up, each
    /// visible bar coloured as the metal it represents. Four inactive edge "snappoint" children. Comfort 0.
    /// </summary>
    internal static class IngotPallet
    {
        public const string Prefab = "sb_ingot_pallet";
        public const string DisplayName = "Ingot Pallet";
        public const string AutoAllowed = "auto";
        public const string Costs = "Wood:6:True";
        public const string Description = "A low timber pallet for metal ingots (2x1). Shows one stacked bar for each ingot stored, up to 50, coloured by metal.";

        public const string PalletName = "sb_ingot_pallet_base";
        public const string ColliderName = "sb_ingot_pallet_colliders";
        public const string BarsName = "sb_ingot_bars";

        // Footprint (root space, metres).
        public const float HalfW = 1.00f;     // X: 2.0 m footprint, about one 2x2 wood floor panel
        public const float HalfD = 1.00f;     // Z
        public const float DeckTop = 0.25f;   // top of the deck planks: traditional pallet height (~12-14% of width)
        private const float RunnerTop = 0.17f; // top of the stringers; deck boards are 0.08 m thick

        public const int BarCount = 50;
        public const int IconBars = 25;
        public const int Layers = 5;
        public const int PerLayer = 10;

        // Ingot mesh dimensions (built with its length along X).
        private const float BarLen = 0.28f;
        private const float BarWid = 0.11f;
        private const float BarHgt = 0.065f;

        private const float Pitch5 = 0.124f;  // spacing of the 5 bars across (bar width + gap)
        private const float Pitch2 = 0.296f;  // spacing of the 2 rows (bar length + gap)

        public const float SnapHalfW = 1.02f;
        public const float SnapHalfD = 1.02f;

        public static BarrelDef MakeDef() => new BarrelDef
        {
            Prefab = Prefab, DisplayName = DisplayName, Item = AutoAllowed, ItemAmount = 0,
            IsIngotPallet = true, DefaultCosts = Costs, DefaultColumns = 2, DefaultRows = 1,
        };

        public static bool IsPallet(BarrelRuntime rt) => rt?.Def != null && rt.Def.IsIngotPallet;

        // ------------------------------------------------------------------ allowed items

        public static bool IsAuto(string raw)
        {
            var t = (raw ?? "").Trim();
            return t.Length == 0 || t == "*" || t.Equals(AutoAllowed, StringComparison.OrdinalIgnoreCase);
        }

        private static readonly HashSet<string> VanillaIngots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Tin", "Copper", "Bronze", "Iron", "Silver", "BlackMetal", "Flametal", "FlametalNew",
        };

        private static readonly string[] NotIngotWords = { "ore", "scrap", "nail", "pickaxe" };

        /// <summary>Metal ingots: the vanilla ingot prefabs, anything named *ingot*, or a Material-typed metalbar/_bar.</summary>
        public static bool IsIngot(ItemDrop.ItemData item)
        {
            if (item?.m_shared == null) return false;
            string prefab = BarrelLookup.ItemPrefabName(item) ?? "";
            string shared = item.m_shared.m_name ?? "";
            if (VanillaIngots.Contains(prefab)) return true;
            string p = prefab.ToLowerInvariant(), s = shared.ToLowerInvariant();
            foreach (var w in NotIngotWords) if (p.Contains(w)) return false;
            if (p.Contains("ingot") || s.Contains("ingot")) return true;
            if (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Material &&
                (p.Contains("metalbar") || p.Contains("_bar")))
                return true;
            return false;
        }

        /// <summary>"auto" (or empty / "*"): any metal ingot; otherwise a comma-separated list of item prefab names.</summary>
        public static bool Allowed(BarrelRuntime rt, ItemDrop.ItemData item)
        {
            string raw = rt?.AllowedItems?.Value ?? AutoAllowed;
            if (IsAuto(raw)) return IsIngot(item);
            string name = BarrelLookup.ItemPrefabName(item) ?? "";
            string shared = item?.m_shared?.m_name ?? "";
            foreach (var part in raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string q = part.Trim();
                if (q.Equals(name, StringComparison.OrdinalIgnoreCase) || q.Equals(shared, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ registration

        private static GameObject FindPrefabAsset(string name)
        {
            var go = PrefabManager.Instance.GetPrefab(name);
            if (go != null) return go;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (c == null || c.name != name || c.scene.IsValid()) continue;
                    if (c.GetComponent<Container>() == null || c.GetComponent<Piece>() == null) continue;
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

        /// <summary>Floor placement.</summary>
        private static void ApplyPlacement(Piece piece)
        {
            piece.m_notOnFloor = false;
            piece.m_inCeilingOnly = false;
        }

        public static bool Register(BarrelRuntime rt, bool inMainScene)
        {
            string baseName = "piece_chest_wood";
            GameObject basePrefab = FindPrefabAsset(baseName);
            if (basePrefab == null) { baseName = "piece_chest"; basePrefab = FindPrefabAsset(baseName); }
            if (basePrefab == null)
            {
                if (inMainScene) Plugin.Log?.LogError($"{DisplayName}: neither piece_chest_wood nor piece_chest found.");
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

            try { BuildPallet(clone, container); }
            catch (Exception e) { Plugin.Log?.LogError($"{DisplayName}: modelling failed: {e}"); }

            // Hammer icon: the pallet with ~25 bronze/iron ingots stacked on top.
            Sprite icon = null;
            var bars = clone.transform.Find(BarsName);
            try
            {
                var demo = new List<string>();
                for (int i = 0; i < IconBars; i++) demo.Add((i / 5) % 2 == 0 ? "bronze" : "iron");
                SetBars(bars, demo, 1f);
                icon = BarrelIcons.Render(clone, DisplayName);
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: icon render failed: {e.Message}"); }
            finally { SetBars(bars, null, 1f); }
            if (icon == null && piece != null) icon = piece.m_icon;
            if (icon != null && piece != null) piece.m_icon = icon;

            if (clone.GetComponent<IngotPalletDisplay>() == null) clone.AddComponent<IngotPalletDisplay>();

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
            int snaps = 0;
            foreach (Transform ch in clone.transform) if (ch.CompareTag("snappoint")) snaps++;
            Plugin.Log?.LogInfo($"{DisplayName} registered (base: {baseName}, {container.m_width}x{container.m_height}, station piece_workbench, cost {Costs}, snap points {snaps}, icon {(icon != null ? "rendered" : "missing")}).");
            return true;
        }

        // ------------------------------------------------------------------ prefab build

        private static void BuildPallet(GameObject clone, Container container)
        {
            var root = clone.transform;
            Material src = null, fallback = null;
            int layer = clone.layer;
            string tag = clone.tag;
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
            foreach (var c in clone.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || c.isTrigger) continue;
                layer = c.gameObject.layer;
                tag = c.gameObject.tag;
                haveLayer = true;
                break;
            }
            if (!haveLayer)
            {
                int pieceLayer = LayerMask.NameToLayer("piece");
                if (pieceLayer >= 0) layer = pieceLayer;
            }

            // Strip the wooden chest (same approach as the Wood Holders, Weapon Racks and Wall Arrow Rack).
            int hidden = 0;
            foreach (var lg in clone.GetComponentsInChildren<LODGroup>(true)) if (lg != null) lg.enabled = false;
            foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                r.forceRenderingOff = true;
                r.enabled = false;
                hidden++;
            }
            int disabledCols = 0;
            foreach (var c in clone.GetComponentsInChildren<Collider>(true))
            {
                if (c == null) continue;
                c.enabled = false;
                disabledCols++;
            }
            // Remove snap points inherited from the chest so only our four edge points remain.
            int removedSnaps = 0;
            var toRemove = new List<GameObject>();
            foreach (var t in clone.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == root) continue;
                bool snap = false;
                try { snap = t.CompareTag("snappoint"); } catch (Exception) { }
                if (snap) toRemove.Add(t.gameObject);
            }
            foreach (var g in toRemove) { UnityEngine.Object.DestroyImmediate(g); removedSnaps++; }
            container.m_open = null;
            container.m_closed = null;
            foreach (var bh in clone.GetComponentsInChildren<Behaviour>(true))
            {
                if (bh == null) continue;
                string tn = bh.GetType().Name;
                if (tn == "Animation" || tn == "Animator") bh.enabled = false;
            }

            var timber = MakeMaterial(src, "timber", "sb_ingot_pallet_timber");
            var iron = MakeMaterial(src, "iron", "sb_ingot_pallet_iron");

            var palletMesh = BuildPalletMesh();
            _meshes.Add(palletMesh);
            var pallet = new GameObject(PalletName);
            pallet.transform.SetParent(root, false);
            pallet.layer = layer;
            try { pallet.tag = tag; } catch (Exception) { }
            pallet.AddComponent<MeshFilter>().sharedMesh = palletMesh;
            pallet.AddComponent<MeshRenderer>().sharedMaterials = new[] { timber, iron };

            var cols = new GameObject(ColliderName);
            cols.transform.SetParent(root, false);
            cols.layer = layer;
            try { cols.tag = tag; } catch (Exception) { }
            AddBox(cols, new Vector3(0f, DeckTop * 0.5f, 0f), new Vector3(HalfW * 2f, DeckTop, HalfD * 2f));

            // Bars (all hidden on the prefab: the placement ghost shows an empty wood pallet).
            var barsRoot = new GameObject(BarsName);
            barsRoot.transform.SetParent(root, false);
            barsRoot.layer = layer;
            var barMesh = BuildIngotMesh();
            _meshes.Add(barMesh);
            var layout = BarLayout(1f);
            for (int i = 0; i < layout.Count; i++)
            {
                var go = new GameObject("sb_ingot_" + i.ToString("00"));
                go.layer = layer;
                go.transform.SetParent(barsRoot.transform, false);
                go.transform.localPosition = layout[i].Pos;
                go.transform.localRotation = layout[i].Rot;
                go.AddComponent<MeshFilter>().sharedMesh = barMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = MetalMaterial(src, "steel");
                go.SetActive(false);
            }

            AddSnapPoints(root);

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

            Plugin.Log?.LogInfo($"{DisplayName}: hid {hidden} chest renderers, disabled {disabledCols} chest colliders, removed {removedSnaps} inherited snap points; " +
                                $"pallet {palletMesh.vertexCount} verts, ingot {barMesh.vertexCount} verts x {layout.Count}; layer {layer}({LayerMask.LayerToName(layer)}); " +
                                $"timber {(timber != null && timber.shader != null ? timber.shader.name : "none")}.");
        }

        private static void AddBox(GameObject parent, Vector3 center, Vector3 size)
        {
            var bc = parent.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
            bc.isTrigger = false;
        }

        private static void AddSnapPoints(Transform root)
        {
            var pts = new (string name, Vector3 pos)[]
            {
                ("snap_left", new Vector3(-SnapHalfW, 0f, 0f)),
                ("snap_right", new Vector3(SnapHalfW, 0f, 0f)),
                ("snap_front", new Vector3(0f, 0f, -SnapHalfD)),
                ("snap_back", new Vector3(0f, 0f, SnapHalfD)),
            };
            foreach (var p in pts)
            {
                var old = root.Find(p.name);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var go = new GameObject(p.name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = p.pos;
                go.transform.localRotation = Quaternion.identity;
                try { go.tag = "snappoint"; }
                catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: could not tag {p.name} as snappoint: {e.Message}"); }
                go.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ bar layout & display

        internal struct BarPlacement { public Vector3 Pos; public Quaternion Rot; }

        private static float Jit(int i, int k)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + k * 668265263 + 7717);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f * 2f - 1f;
            }
        }

        /// <summary>
        /// 0.0.22: up to 50 positions for 1:1 vanilla ingots, bottom-up, criss-cross layers. Each layer is a grid of
        /// rows x columns sized from the measured ingot so the bars fit inside the 2 x 2 m deck with a small margin.
        /// Even layers: bars run along Z; odd layers: bars run along X.
        /// </summary>
        internal static List<BarPlacement> BarLayout(float scale)
        {
            EnsureIngotVisuals();
            var list = new List<BarPlacement>();
            float len = _ingotLen * scale, wid = _ingotWid * scale, hgt = _ingotHgt * scale;
            float gap = 0.015f * scale;
            float usable = HalfW * 2f - 0.10f;
            int cols = Mathf.Max(1, Mathf.FloorToInt((usable + gap) / (wid + gap)));
            int rows = Mathf.Max(1, Mathf.FloorToInt((usable + gap) / (len + gap)));
            float pitchC = wid + gap, pitchR = len + gap;
            int perLayer = Mathf.Max(1, cols * rows);
            int i = 0;
            for (int L = 0; list.Count < BarCount && L < 12; L++)
            {
                bool cross = (L & 1) == 1;
                float y = DeckTop + L * hgt * 0.98f;
                for (int n = 0; n < perLayer && list.Count < BarCount; n++, i++)
                {
                    int row = n / cols;
                    int j = n % cols;
                    float across = (j - (cols - 1) * 0.5f) * pitchC;
                    float along = (row - (rows - 1) * 0.5f) * pitchR;
                    Vector3 pos;
                    float yaw;
                    if (!cross) { pos = new Vector3(across, y, along); yaw = 90f; }
                    else { pos = new Vector3(along, y, across); yaw = 0f; }
                    pos += new Vector3(0.004f * Jit(i, 1), 0f, 0.004f * Jit(i, 2));
                    yaw += 1.5f * Jit(i, 3);
                    list.Add(new BarPlacement { Pos = pos, Rot = Quaternion.Euler(0f, yaw, 0f) });
                }
            }
            _perLayer = perLayer;
            return list;
        }

        /// <summary>Metal style key for a stored item.</summary>
        internal static string MetalOf(ItemDrop.ItemData item)
        {
            string p = (BarrelLookup.ItemPrefabName(item) ?? "").ToLowerInvariant();
            string s = (item?.m_shared?.m_name ?? "").ToLowerInvariant();
            string n = p + "|" + s;
            if (n.Contains("flametal")) return "flametal";
            if (n.Contains("blackmetal") || n.Contains("black_metal") || n.Contains("black metal")) return "blackmetal";
            if (n.Contains("bronze")) return "bronze";
            if (n.Contains("copper")) return "copper";
            if (n.Contains("silver")) return "silver";
            if (n.Contains("tin")) return "tin";
            if (n.Contains("iron")) return "iron";
            return "steel";
        }

        /// <summary>
        /// One entry per stored bar (inventory order, slot order), capped at 50. visibleCount = clamp(total, 0, 50).
        /// </summary>
        internal static List<string> Compute(Inventory inv, out int total)
        {
            total = 0;
            var metals = new List<string>();
            if (inv == null) return metals;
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
                string m = BarrelLookup.ItemPrefabName(it);
                if (string.IsNullOrEmpty(m)) m = MetalOf(it);
                for (int k = 0; k < s && metals.Count < BarCount; k++) metals.Add(m);
            }
            return metals;
        }

        /// <summary>Shows one bar per entry in 'metals' (null/empty = empty pallet), using the 1:1 vanilla dropped ingot mesh when available.</summary>
        internal static void SetBars(Transform bars, List<string> metals, float scale)
        {
            if (bars == null) return;
            EnsureIngotVisuals();
            int count = metals == null ? 0 : Mathf.Min(metals.Count, BarCount);
            var layout = BarLayout(scale);
            for (int c = 0; c < bars.childCount; c++)
            {
                var ch = bars.GetChild(c);
                if (!ch.name.StartsWith("sb_ingot_", StringComparison.Ordinal)) continue;
                int idx;
                if (!int.TryParse(ch.name.Substring(ch.name.Length - 2), out idx)) continue;
                bool on = idx < count && idx < layout.Count;
                if (ch.gameObject.activeSelf != on) ch.gameObject.SetActive(on);
                if (!on) continue;
                ch.localPosition = layout[idx].Pos;
                ch.localRotation = layout[idx].Rot;
                string key = metals[idx] ?? "Iron";
                var vis = FindIngotVisual(key);
                bool vanilla = vis != null && vis.Template != null;
                if (vanilla) EnsureIngotChild(ch, vis, scale);
                for (int k = 0; k < ch.childCount; k++)
                {
                    var sub = ch.GetChild(k);
                    if (!sub.name.StartsWith(IngotVisPrefix, StringComparison.Ordinal)) continue;
                    bool want = vanilla && sub.name == IngotVisPrefix + vis.Name;
                    if (sub.gameObject.activeSelf != want) sub.gameObject.SetActive(want);
                }
                var mr = ch.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = !vanilla;
                ch.localScale = vanilla ? Vector3.one : new Vector3(scale, scale, scale);
                if (vanilla || mr == null) continue;
                var mat = MetalMaterial(_srcMaterial, MetalOfName(key));
                if (mat != null && mr.sharedMaterial != mat) mr.sharedMaterial = mat;
            }
        }

        private static string MetalOfName(string key)
        {
            string n = (key ?? "").ToLowerInvariant();
            if (n.Contains("flametal")) return "flametal";
            if (n.Contains("blackmetal") || n.Contains("black_metal")) return "blackmetal";
            if (n.Contains("bronze")) return "bronze";
            if (n.Contains("copper")) return "copper";
            if (n.Contains("silver")) return "silver";
            if (n.Contains("tin")) return "tin";
            if (n.Contains("iron")) return "iron";
            return "steel";
        }

        // ------------------------------------------------------------------ mesh building

        private static readonly List<Mesh> _meshes = new List<Mesh>();

        private sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int>[] T = { new List<int>(), new List<int>() };

            public int Add(Vector3 p, Vector3 n, Vector2 uv) { V.Add(p); N.Add(n.normalized); UV.Add(uv); return V.Count - 1; }

            public void Tri(int sub, int a, int b, int c, Vector3 want)
            {
                Vector3 fn = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (Vector3.Dot(fn, want) < 0f) { int s = b; b = c; c = s; }
                T[sub].Add(a); T[sub].Add(b); T[sub].Add(c);
            }

            public void Quad(int sub, int a, int b, int c, int d, Vector3 want)
            {
                Tri(sub, a, b, c, want);
                Tri(sub, a, c, d, want);
            }

            public Mesh Build(string name, int subs)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(V);
                m.SetNormals(N);
                m.SetUVs(0, UV);
                var cols = new Color[V.Count];
                for (int k = 0; k < cols.Length; k++) cols[k] = Color.white;
                m.colors = cols;
                m.subMeshCount = subs;
                for (int s = 0; s < subs; s++) m.SetTriangles(T[s], s);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        private const float UvScale = 2.2f;

        private static Vector2 UVProj(Vector3 p, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az) return new Vector2(p.z, p.y) * UvScale;
            if (ay >= az) return new Vector2(p.x, p.z) * UvScale;
            return new Vector2(p.x, p.y) * UvScale;
        }

        /// <summary>Chamfered box (octagonal cross-section) from a to b; submesh 0.</summary>
        private static void AddBeam(MB mb, int sub, Vector3 a, Vector3 b, float w, float h, Vector3 uAxisHint, float chamfer = 0.18f)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-10f) return;
            d.Normalize();
            Vector3 u = uAxisHint - d * Vector3.Dot(uAxisHint, d);
            if (u.sqrMagnitude < 1e-8f) u = Vector3.Cross(d, Vector3.up);
            if (u.sqrMagnitude < 1e-8f) u = Vector3.Cross(d, Vector3.right);
            u.Normalize();
            Vector3 v = Vector3.Cross(d, u).normalized;
            float hw = w * 0.5f, hh = h * 0.5f;
            float c = Mathf.Clamp01(chamfer) * Mathf.Min(hw, hh);
            Vector2[] oct =
            {
                new Vector2(-hw + c, -hh), new Vector2(hw - c, -hh), new Vector2(hw, -hh + c), new Vector2(hw, hh - c),
                new Vector2(hw - c, hh), new Vector2(-hw + c, hh), new Vector2(-hw, hh - c), new Vector2(-hw, -hh + c),
            };
            Vector3 P(Vector3 o, Vector2 q) => o + u * q.x + v * q.y;
            for (int k = 0; k < 8; k++)
            {
                int k2 = (k + 1) % 8;
                Vector2 mid = (oct[k] + oct[k2]) * 0.5f;
                Vector3 n = (u * mid.x / Mathf.Max(hw, 1e-4f) + v * mid.y / Mathf.Max(hh, 1e-4f)).normalized;
                Vector3 p0 = P(a, oct[k]), p1 = P(a, oct[k2]), p2 = P(b, oct[k2]), p3 = P(b, oct[k]);
                int i0 = mb.Add(p0, n, UVProj(p0, n));
                int i1 = mb.Add(p1, n, UVProj(p1, n));
                int i2 = mb.Add(p2, n, UVProj(p2, n));
                int i3 = mb.Add(p3, n, UVProj(p3, n));
                mb.Quad(sub, i0, i1, i2, i3, n);
            }
            for (int e = 0; e < 2; e++)
            {
                Vector3 n = e == 0 ? -d : d;
                Vector3 o = e == 0 ? a : b;
                int cIdx = mb.Add(o, n, UVProj(o, n));
                var ring = new int[8];
                for (int k = 0; k < 8; k++) { var p = P(o, oct[k]); ring[k] = mb.Add(p, n, UVProj(p, n)); }
                for (int k = 0; k < 8; k++) mb.Tri(sub, cIdx, ring[k], ring[(k + 1) % 8], n);
            }
        }

        /// <summary>Short vertical peg/nail head (octagonal prism) from y0 to y1.</summary>
        private static void AddPeg(MB mb, int sub, float x, float z, float y0, float y1, float radius)
        {
            AddBeam(mb, sub, new Vector3(x, y0, z), new Vector3(x, y1, z), radius * 2f, radius * 2f, Vector3.right, 0.4f);
        }

        /// <summary>
        /// Pallet: 3 runners along Z (submesh 0), 6 chamfered deck planks across X (submesh 0) with narrow gaps,
        /// and peg details (submesh 1 iron nail heads on the outer plank ends, wooden pegs elsewhere).
        /// </summary>
        private static Mesh BuildPalletMesh()
        {
            var mb = new MB();
            float runnerH = RunnerTop + 0.002f;
            float[] rx = { -0.84f, 0f, 0.84f };
            foreach (float x in rx)
                AddBeam(mb, 0, new Vector3(x, runnerH * 0.5f - 0.001f, -HalfD + 0.02f), new Vector3(x, runnerH * 0.5f - 0.001f, HalfD - 0.02f), 0.14f, runnerH, Vector3.right, 0.16f);

            const int planks = 8;
            float gap = 0.014f;
            float plankD = (HalfD * 2f - gap * (planks - 1)) / planks;
            float plankH = DeckTop - RunnerTop;
            float cy = RunnerTop + plankH * 0.5f;
            for (int k = 0; k < planks; k++)
            {
                float z = -HalfD + plankD * 0.5f + k * (plankD + gap);
                float wob = 0.003f * Jit(k, 9);
                AddBeam(mb, 0, new Vector3(-HalfW, cy, z + wob), new Vector3(HalfW, cy, z - wob), plankD, plankH, Vector3.forward, 0.22f);
                foreach (float x in rx)
                {
                    bool ironNail = (k == 0 || k == planks - 1) && Mathf.Abs(x) > 0.1f || k == 2 && Mathf.Abs(x) < 0.1f;
                    AddPeg(mb, ironNail ? 1 : 0, x, z, DeckTop - 0.004f, DeckTop + (ironNail ? 0.003f : 0.002f), ironNail ? 0.012f : 0.010f);
                }
            }
            return mb.Build("sb_ingot_pallet_base", 2);
        }

        /// <summary>
        /// Chunky beveled trapezoid ingot along X, centred, base at y = 0: bottom face 0.28 x 0.11, narrower top face,
        /// chamfered top rim.
        /// </summary>
        private static Mesh BuildIngotMesh()
        {
            var mb = new MB();
            float hl = BarLen * 0.5f, hw = BarWid * 0.5f, h = BarHgt;
            // rings bottom-up: bottom, lower slope top? Use 3 rings: base, shoulder, top.
            float[,] rings =
            {
                { hl, hw, 0f },
                { hl - 0.012f, hw - 0.008f, h * 0.55f },
                { hl - 0.034f, hw - 0.022f, h },
            };
            int R = 3;
            var idx = new int[R][];
            for (int r = 0; r < R; r++)
            {
                float a = rings[r, 0], b = rings[r, 1], y = rings[r, 2];
                Vector3[] c = { new Vector3(-a, y, -b), new Vector3(a, y, -b), new Vector3(a, y, b), new Vector3(-a, y, b) };
                idx[r] = new int[4];
                for (int k = 0; k < 4; k++)
                {
                    // outward normal approximated from corner direction
                    Vector3 n = new Vector3(c[k].x / a, 0.35f, c[k].z / b).normalized;
                    idx[r][k] = mb.Add(c[k], n, new Vector2(c[k].x, c[k].z + y) * 3f);
                }
            }
            for (int r = 0; r + 1 < R; r++)
            {
                for (int k = 0; k < 4; k++)
                {
                    int k2 = (k + 1) % 4;
                    Vector3 nOut;
                    switch (k)
                    {
                        case 0: nOut = Vector3.back; break;
                        case 1: nOut = Vector3.right; break;
                        case 2: nOut = Vector3.forward; break;
                        default: nOut = Vector3.left; break;
                    }
                    mb.Quad(0, idx[r][k], idx[r][k2], idx[r + 1][k2], idx[r + 1][k], nOut + Vector3.up * 0.3f);
                }
            }
            // top
            {
                float a = rings[R - 1, 0], b = rings[R - 1, 1], y = rings[R - 1, 2];
                Vector3[] c = { new Vector3(-a, y, -b), new Vector3(a, y, -b), new Vector3(a, y, b), new Vector3(-a, y, b) };
                var t = new int[4];
                for (int k = 0; k < 4; k++) t[k] = mb.Add(c[k], Vector3.up, new Vector2(c[k].x, c[k].z) * 3f);
                mb.Quad(0, t[0], t[1], t[2], t[3], Vector3.up);
            }
            // bottom
            {
                Vector3[] c = { new Vector3(-hl, 0f, -hw), new Vector3(hl, 0f, -hw), new Vector3(hl, 0f, hw), new Vector3(-hl, 0f, hw) };
                var t = new int[4];
                for (int k = 0; k < 4; k++) t[k] = mb.Add(c[k], Vector3.down, new Vector2(c[k].x, c[k].z) * 3f);
                mb.Quad(0, t[0], t[1], t[2], t[3], Vector3.down);
            }
            return mb.Build("sb_ingot_bar", 1);
        }

        // ------------------------------------------------------------------ materials & textures

        private static Material _srcMaterial;

        private static bool Is2DShaderProperty(Material m, string slot)
        {
            try { return m.HasProperty(slot); } catch (Exception) { return false; }
        }

        private static void SetIf2D(Material m, string slot, Texture tex)
        {
            if (Is2DShaderProperty(m, slot)) m.SetTexture(slot, tex);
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

        private static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>(StringComparer.Ordinal);

        /// <summary>Custom/Piece material (DX11-safe) with procedural textures: timber (pallet) or iron (peg heads).</summary>
        private static Material MakeMaterial(Material src, string style, string name)
        {
            if (src != null) _srcMaterial = src;
            if (_mats.TryGetValue(style, out var cached) && cached != null) return cached;
            var m = NewPieceMaterial(src, name);
            BuildPixels(style, out var alb, out var hgt, out float nstr);
            SetIf2D(m, "_MainTex", MakeTex(name, alb, false));
            SetIf2D(m, "_BumpMap", MakeTex(name + "_normal", NormalFromHeight(hgt, nstr), true));
            foreach (var s in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex" }) SetIf2D(m, s, null);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            bool metal = style == "iron";
            float gloss = metal ? 0.35f : 0.12f;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal ? 0.55f : 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.7f);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            FinishOpaque(m);
            _mats[style] = m;
            return m;
        }

        private struct MetalLook { public Color Tint; public float Metallic, Gloss; }

        private static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        private static MetalLook LookOfMetal(string key)
        {
            switch (key)
            {
                case "tin": return new MetalLook { Tint = C(206, 208, 204), Metallic = 0.55f, Gloss = 0.45f };
                case "copper": return new MetalLook { Tint = C(206, 116, 70), Metallic = 0.7f, Gloss = 0.5f };
                case "bronze": return new MetalLook { Tint = C(190, 142, 66), Metallic = 0.65f, Gloss = 0.48f };
                case "iron": return new MetalLook { Tint = C(96, 98, 104), Metallic = 0.6f, Gloss = 0.32f };
                case "silver": return new MetalLook { Tint = C(226, 230, 236), Metallic = 0.85f, Gloss = 0.7f };
                case "blackmetal": return new MetalLook { Tint = C(52, 60, 54), Metallic = 0.65f, Gloss = 0.4f };
                case "flametal": return new MetalLook { Tint = C(112, 58, 42), Metallic = 0.55f, Gloss = 0.36f };
                default: return new MetalLook { Tint = C(150, 152, 156), Metallic = 0.6f, Gloss = 0.4f };
            }
        }

        private static Texture2D _metalAlb, _metalNrm;
        private static readonly Dictionary<string, Material> _metalMats = new Dictionary<string, Material>(StringComparer.Ordinal);

        /// <summary>Hammered-metal Custom/Piece material for one metal style.</summary>
        internal static Material MetalMaterial(Material src, string key)
        {
            if (src != null) _srcMaterial = src;
            key = key ?? "steel";
            if (_metalMats.TryGetValue(key, out var cached) && cached != null) return cached;
            if (_metalAlb == null)
            {
                BuildPixels("metal", out var alb, out var hgt, out float nstr);
                _metalAlb = MakeTex("sb_ingot_hammered", alb, false);
                _metalNrm = MakeTex("sb_ingot_hammered_normal", NormalFromHeight(hgt, nstr), true);
            }
            var look = LookOfMetal(key);
            var m = NewPieceMaterial(_srcMaterial, "sb_ingot_" + key);
            SetIf2D(m, "_MainTex", _metalAlb);
            SetIf2D(m, "_BumpMap", _metalNrm);
            foreach (var s in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex" }) SetIf2D(m, s, null);
            if (m.HasProperty("_Color")) m.SetColor("_Color", look.Tint);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", look.Metallic);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", look.Gloss);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", look.Gloss);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.6f);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            FinishOpaque(m);
            if (key == "flametal" && m.HasProperty("_EmissionColor"))
            {
                m.SetColor("_EmissionColor", new Color(0.22f, 0.05f, 0.01f));
                m.EnableKeyword("_EMISSION");
            }
            _metalMats[key] = m;
            return m;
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

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private static float VNoise(float u, float v, int px, int py, int seed)
        {
            float x = u * px, y = v * py;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Fade(x - x0), fy = Fade(y - y0);
            float a = Mathf.Lerp(Hash01(Mod(x0, px), Mod(y0, py), seed), Hash01(Mod(x0 + 1, px), Mod(y0, py), seed), fx);
            float b = Mathf.Lerp(Hash01(Mod(x0, px), Mod(y0 + 1, py), seed), Hash01(Mod(x0 + 1, px), Mod(y0 + 1, py), seed), fx);
            return Mathf.Lerp(a, b, fy);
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

        private static float Dent(float u, float v, int seed)
        {
            // hammer dents: distance to jittered cell centres
            const int cells = 6;
            float x = u * cells, y = v * cells;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float best = 1f;
            for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    int gx = cx + ox, gy = cy + oy;
                    float px = gx + Hash01(Mod(gx, cells), Mod(gy, cells), seed);
                    float py = gy + Hash01(Mod(gx, cells), Mod(gy, cells), seed + 1);
                    float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                    if (d < best) best = d;
                }
            return Mathf.Clamp01(1f - best / 0.55f);
        }

        /// <summary>timber: weathered rough-hewn oak with grain lines and cracks; iron: dark forged iron; metal: near-white hammered metal (tinted per metal).</summary>
        private static void BuildPixels(string style, out Color32[] albedo, out float[] height, out float normalStrength)
        {
            int n = TexSize;
            albedo = new Color32[n * n];
            height = new float[n * n];
            normalStrength = style == "timber" ? 1.6f : 2.0f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float grain = Hash01(x, y, 77);
                    float r, g, b, h;
                    if (style == "timber")
                    {
                        float lines = VNoise(u, v, 3, 18, 5);
                        float fine = VNoise(u, v, 6, 32, 9);
                        float streak = Mathf.Abs(Mathf.Sin((v * 18f + lines * 1.6f) * Mathf.PI));
                        float t = 0.55f + 0.25f * lines + 0.12f * fine - 0.18f * Mathf.Pow(1f - streak, 6f);
                        float crack = Hash01(x / 2, y, 31) > 0.965f ? 0.25f : 0f;
                        t -= crack;
                        r = 118f * t + 18f; g = 84f * t + 12f; b = 52f * t + 8f;
                        h = t + 0.05f * grain;
                    }
                    else if (style == "iron")
                    {
                        float d = Dent(u, v, 13);
                        float t = 0.7f + 0.2f * d + 0.08f * grain;
                        r = 62f * t; g = 62f * t; b = 66f * t;
                        h = 0.5f + 0.4f * d;
                    }
                    else
                    {
                        float d = Dent(u, v, 21);
                        float broad = VNoise(u, v, 4, 4, 3);
                        float t = 0.80f + 0.12f * d + 0.05f * broad + 0.03f * grain;
                        r = 255f * t; g = 255f * t; b = 255f * t;
                        h = 0.5f + 0.35f * d + 0.05f * broad;
                    }
                    albedo[idx] = CB(r, g, b);
                    height[idx] = h;
                }
        }


        // ------------------------------------------------------------------ 0.0.22: 1:1 vanilla dropped ingot visuals

        private const string IngotVisPrefix = "sb_ingot_vis_";
        private static readonly string[] IngotPrefabs = { "Tin", "Copper", "Bronze", "Iron", "Silver", "BlackMetal", "Flametal", "FlametalNew" };

        private sealed class IngotVisual
        {
            public string Name;
            public GameObject Template;   // aligned long axis on X, centred in XZ, bottom at y = 0
            public Vector3 BasePos;
            public Quaternion BaseRot;
            public Vector3 BaseScale;
            public Vector3 Size;          // x length, y height, z width
        }

        private static readonly Dictionary<string, IngotVisual> _ingotVisuals = new Dictionary<string, IngotVisual>(StringComparer.OrdinalIgnoreCase);
        private static GameObject _ingotTemplateRoot;
        private static bool _ingotsReady;
        private static float _nextIngotTry;
        private static float _ingotLen = BarLen, _ingotWid = BarWid, _ingotHgt = BarHgt;
        private static int _perLayer = PerLayer;
        internal static bool IngotsReady => _ingotsReady;

        internal static bool EnsureIngotVisuals()
        {
            if (_ingotsReady) return true;
            if (Time.realtimeSinceStartup < _nextIngotTry) return false;
            _nextIngotTry = Time.realtimeSinceStartup + 1f;
            try
            {
                if (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab("Iron") == null) return false;
                if (_ingotTemplateRoot == null)
                {
                    _ingotTemplateRoot = new GameObject("sb_ingot_visual_templates");
                    _ingotTemplateRoot.transform.position = new Vector3(0f, -5000f, 0f);
                    UnityEngine.Object.DontDestroyOnLoad(_ingotTemplateRoot);
                }
                var report = new System.Text.StringBuilder();
                var lens = new List<float>(); var wids = new List<float>(); var hgts = new List<float>();
                foreach (var name in IngotPrefabs)
                {
                    var iv = new IngotVisual { Name = name };
                    GameObject prefab = null;
                    try { prefab = ObjectDB.instance.GetItemPrefab(name); } catch (Exception) { }
                    if (prefab != null)
                    {
                        try { iv.Template = BuildIngotTemplate(prefab, name, out iv.Size); }
                        catch (Exception e) { Plugin.Log?.LogWarning($"Ingot Pallet: could not prepare {name} visual: {e.Message}"); iv.Template = null; }
                    }
                    if (iv.Template != null)
                    {
                        iv.BasePos = iv.Template.transform.localPosition;
                        iv.BaseRot = iv.Template.transform.localRotation;
                        iv.BaseScale = iv.Template.transform.localScale;
                        lens.Add(iv.Size.x); wids.Add(iv.Size.z); hgts.Add(iv.Size.y);
                        report.Append($" {name}={iv.Size.x:0.###}x{iv.Size.y:0.###}x{iv.Size.z:0.###}");
                    }
                    else report.Append($" {name}=missing");
                    _ingotVisuals[name] = iv;
                }
                if (lens.Count == 0) return false;
                lens.Sort(); wids.Sort(); hgts.Sort();
                _ingotLen = lens[lens.Count / 2];
                _ingotWid = wids[wids.Count / 2];
                _ingotHgt = hgts[hgts.Count / 2];
                _ingotsReady = true;
                Plugin.Log?.LogInfo($"Ingot Pallet: 1:1 vanilla ingot visuals (length x height x width):{report}; layout size {_ingotLen:0.###} x {_ingotHgt:0.###} x {_ingotWid:0.###}; pallet {HalfW * 2f:0.##} x {HalfD * 2f:0.##} m, deck top {DeckTop:0.###} m.");
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"Ingot Pallet: vanilla ingot visual setup failed: {e.Message}");
                return false;
            }
        }

        private static GameObject BuildIngotTemplate(GameObject prefab, string name, out Vector3 size)
        {
            size = Vector3.zero;
            var vis = Visuals.MakeVisual(prefab, _ingotTemplateRoot.transform);
            if (vis == null) return null;
            vis.name = "sb_ingot_template_" + name;
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;
            var toRoot = _ingotTemplateRoot.transform.worldToLocalMatrix;
            if (!Visuals.TryGetLocalBounds(vis, toRoot, out var b0)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            // Longest horizontal axis along X, shortest axis up.
            var sz = b0.size;
            if (sz.z > sz.x && sz.z >= sz.y) vis.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            else if (sz.y > sz.x && sz.y > sz.z) vis.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            toRoot = _ingotTemplateRoot.transform.worldToLocalMatrix;
            if (!Visuals.TryGetLocalBounds(vis, toRoot, out var b)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            if (b.size.y > b.size.z * 1.15f)
            {
                vis.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * vis.transform.localRotation;
                if (!Visuals.TryGetLocalBounds(vis, toRoot, out b)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            }
            // Centre in XZ, bottom at y = 0.
            vis.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            if (!Visuals.TryGetLocalBounds(vis, toRoot, out b)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            size = b.size;
            if (size.x < 0.02f) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            return vis;
        }

        private static IngotVisual FindIngotVisual(string key)
        {
            if (!_ingotsReady || string.IsNullOrEmpty(key)) return null;
            if (_ingotVisuals.TryGetValue(key, out var iv) && iv.Template != null) return iv;
            // Style keys from the icon demo ("bronze", "iron") or modded ingots: use the matching vanilla metal, else Iron.
            string style = MetalOfName(key);
            foreach (var kv in _ingotVisuals)
                if (kv.Value.Template != null && MetalOfName(kv.Key) == style) return kv.Value;
            if (_ingotVisuals.TryGetValue("Iron", out var iron) && iron.Template != null) return iron;
            foreach (var kv in _ingotVisuals) if (kv.Value.Template != null) return kv.Value;
            return null;
        }

        private static void EnsureIngotChild(Transform slot, IngotVisual iv, float scale)
        {
            var t = slot.Find(IngotVisPrefix + iv.Name);
            if (t == null)
            {
                var vis = UnityEngine.Object.Instantiate(iv.Template, slot, false);
                vis.name = IngotVisPrefix + iv.Name;
                t = vis.transform;
                SetIngotLayer(t, slot.gameObject.layer);
            }
            t.localPosition = iv.BasePos * scale;
            t.localRotation = iv.BaseRot;
            t.localScale = iv.BaseScale * scale;
        }

        private static void SetIngotLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetIngotLayer(t.GetChild(i), layer);
        }

    }
    public class IngotPalletDisplay : MonoBehaviour
    {
        private static readonly List<IngotPalletDisplay> Live = new List<IngotPalletDisplay>();
        private Container _container;
        private Inventory _inventory;
        private Action _handler;
        private Transform _bars;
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
                _bars = transform.Find(IngotPallet.BarsName);
                _nview = GetComponent<ZNetView>();
                _ghost = IsPreview();
                if (_ghost) { IngotPallet.SetBars(_bars, null, 1f); return; }
                Live.Add(this);
                Hook();
                Refresh();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Ingot Pallet display Awake failed (ignored): {e}"); }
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
            catch (Exception e) { Plugin.Log?.LogWarning($"Ingot Pallet display refresh failed: {e.Message}"); }
        }

        internal void RefreshFromLoad()
        {
            if (_ghost && !Recheck()) return;
            try { Hook(); _signature = null; Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Ingot Pallet load refresh failed: {e.Message}"); }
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
            if (_bars == null) _bars = transform.Find(IngotPallet.BarsName);
            if (_bars == null) return;
            if (_inventory == null) Hook();
            bool show = Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value;
            float scale = Plugin.VisualScale != null ? Mathf.Clamp(Plugin.VisualScale.Value, 0.6f, 1.4f) : 1f;
            var metals = IngotPallet.Compute(_inventory, out int total);
            int visible = show ? Mathf.Clamp(total, 0, IngotPallet.BarCount) : 0;
            if (metals.Count > visible) metals.RemoveRange(visible, metals.Count - visible);
            string sig = visible + "|" + total + "|" + scale.ToString("0.###") + "|" + (IngotPallet.IngotsReady ? "v" : "p") + "|" + string.Join(",", metals);
            if (sig == _signature) return;
            _signature = sig;
            IngotPallet.SetBars(_bars, metals, scale);
        }
    }

    [HarmonyPatch(typeof(Container), "Awake")]
    internal static class IngotPallet_Container_Awake
    {
        private static void Postfix(Container __instance)
        {
            try { __instance?.GetComponent<IngotPalletDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Ingot Pallet Container.Awake postfix failed (ignored): {e}"); }
        }
    }

    [HarmonyPatch(typeof(Container), "Load")]
    internal static class IngotPallet_Container_Load
    {
        private static void Postfix(Container __instance)
        {
            try { __instance?.GetComponent<IngotPalletDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Ingot Pallet Container.Load postfix failed (ignored): {e}"); }
        }
    }
}
