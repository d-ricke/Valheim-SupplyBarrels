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
    /// Wall Arrow Rack (sb_arrow_quiver_wall): a compact horizontal wall rack on a fine-wood backing plank (5% longer than
    /// the arrow bundle, 5% taller than the hooks and arrows, thickness 5% of its length) flush against the wall (z = 0).
    /// Two carved, notched fine-wood wall hooks,
    /// each a small fine-wood wall block pinned to the plank by one visible hammered bronze nail head, with an
    /// upward-curving cradle arm projecting toward local -Z (the room side). The hooks are ~0.36 m apart along X.
    /// A horizontal bundle of up to 20 arrows/bolts lies along X across the two hooks, arrowheads on -X, shafts across
    /// the middle and 3-vane fletching on +X, so nearly the whole bundle is openly visible. The bundle grows from
    /// 0 (empty hooks) to 20 in proportion to the stored stack (of its max stack size, 100 in vanilla).
    /// Arrowhead, shaft and fletching colours follow the stored arrow/bolt type; bolts are shorter and stouter.
    /// Four inactive "snappoint" children on the z = 0 wall plane let racks snap side by side and into columns.
    /// Built on a stripped piece_chest_wood clone (Piece, WearNTear, ZNetView, Container). 1x1 container. Comfort 0.
    /// </summary>
    internal static class WallQuiver
    {
        public const string Prefab = "sb_arrow_quiver_wall";
        public const string DisplayName = "Wall Arrow Rack";
        public const string AutoAllowed = "auto";
        public const string Costs = "BronzeNails:2:True,FineWood:1:True";
        public const string Description = "Two fine-wood wall hooks with bronze nails that cradle one bundle of up to 100 arrows or bolts, shown lying across the hooks.";

        public const string FrameName = "sb_arrow_rack_frame";
        public const string ColliderName = "sb_arrow_rack_colliders";
        public const string BundleName = "sb_arrow_rack_bundle";

        // Footprint (root space, metres): ~0.76 wide (X, bundle length) x ~0.15 deep (Z) x ~0.17 tall (Y).
        public const float HookX = 0.18f;          // hooks at x = -0.18 and +0.18 (0.36 m apart)
        public const float BundleZ = -0.088f - PlankDepth; // bundle axis depth, shifted forward onto the backing plank

        // Fine-wood backing plank, flush against the wall (z 0 .. -PlankDepth), hooks and bundle mounted on its front face.
        // Measured spans of the hooks + arrow bundle (root space, before the plank shift):
        //   X: arrow bundle -0.3802 .. +0.3801 = 0.7603 m (wider than the hooks, -0.211 .. +0.211)
        //   Y: hooks + arrows 0.0115 .. 0.1600 = 0.1485 m
        public const float ArrowSpanX = 0.7603f;
        public const float ContentMinY = 0.0115f;
        public const float ContentMaxY = 0.1600f;
        public const float PlankWidth = ArrowSpanX * 1.05f;                        // ~0.7983 m, 5% longer than the arrows
        public const float PlankHeight = (ContentMaxY - ContentMinY) * 1.05f;       // ~0.1559 m, 5% taller than hooks + arrows
        public const float PlankDepth = PlankWidth * 0.05f;                         // ~0.0399 m, 5% of the plank length
        public const float PlankCenterY = (ContentMinY + ContentMaxY) * 0.5f;       // ~0.0858 m, centred on the hooks + arrows
        public const float BundleBottomY = 0.062f;
        public const float ArrowHalfLen = 0.375f; // arrow: 0.75 m tip to nock
        public const float BoltHalfLen = 0.295f;  // bolt: 0.59 m, stouter
        public const int ArrowCount = 20;
        public const int IconArrows = 14;

        // Snap points on the wall plane.
        public const float HalfSnapW = 0.425f;    // 0.85 m horizontal pitch
        public const float HalfSnapH = 0.13f;     // 0.26 m vertical pitch

        public static BarrelDef MakeDef() => new BarrelDef
        {
            Prefab = Prefab, DisplayName = DisplayName, Item = AutoAllowed, ItemAmount = 0,
            IsArrowQuiver = true, DefaultCosts = Costs, DefaultColumns = 1, DefaultRows = 1,
        };

        public static bool IsQuiver(BarrelRuntime rt) => rt?.Def != null && rt.Def.IsArrowQuiver;

        // ------------------------------------------------------------------ allowed items

        public static bool IsAuto(string raw)
        {
            var t = (raw ?? "").Trim();
            return t.Length == 0 || t == "*" || t.Equals(AutoAllowed, StringComparison.OrdinalIgnoreCase);
        }

        private static readonly string[] NotAmmoWords = { "bomb", "throw", "grenade", "flask" };

        /// <summary>Arrows and crossbow bolts: prefab/shared name contains "arrow" or "bolt", or an ammo-typed item that is not a bomb/throwable.</summary>
        public static bool IsArrowOrBolt(ItemDrop.ItemData item)
        {
            if (item?.m_shared == null) return false;
            string prefab = (BarrelLookup.ItemPrefabName(item) ?? "").ToLowerInvariant();
            string shared = (item.m_shared.m_name ?? "").ToLowerInvariant();
            foreach (var w in NotAmmoWords)
                if (prefab.Contains(w) || shared.Contains(w)) return false;
            if (prefab.Contains("arrow") || prefab.Contains("bolt") || shared.Contains("arrow") || shared.Contains("bolt")) return true;
            var t = item.m_shared.m_itemType;
            return t == ItemDrop.ItemData.ItemType.Ammo || t == ItemDrop.ItemData.ItemType.AmmoNonEquipable;
        }

        /// <summary>"auto" (or empty / "*"): any arrow or bolt; otherwise a comma-separated list of item prefab names.</summary>
        public static bool Allowed(BarrelRuntime rt, ItemDrop.ItemData item)
        {
            string raw = rt?.AllowedItems?.Value ?? AutoAllowed;
            if (IsAuto(raw)) return IsArrowOrBolt(item);
            string name = BarrelLookup.ItemPrefabName(item) ?? "";
            string shared = item?.m_shared?.m_name ?? "";
            foreach (var part in raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string p = part.Trim();
                if (p.Equals(name, StringComparison.OrdinalIgnoreCase) || p.Equals(shared, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static bool IsBolt(string prefabName) => (prefabName ?? "").IndexOf("bolt", StringComparison.OrdinalIgnoreCase) >= 0;

        // ------------------------------------------------------------------ ammo colours

        public struct AmmoLook
        {
            public Color Shaft, Fletch, Head;
        }

        private static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        /// <summary>Shaft / fletching / arrowhead colours by stored prefab name.</summary>
        public static AmmoLook LookOf(string prefab)
        {
            string n = (prefab ?? "").ToLowerInvariant();
            AmmoLook L(Color shaft, Color fletch, Color head) => new AmmoLook { Shaft = shaft, Fletch = fletch, Head = head };
            Color wood = C(150, 112, 66), darkWood = C(92, 66, 42), charred = C(40, 34, 30);
            if (n.Contains("bolt"))
            {
                if (n.Contains("blackmetal")) return L(C(52, 50, 52), C(38, 36, 40), C(30, 30, 34));
                if (n.Contains("carapace")) return L(C(70, 62, 52), C(48, 140, 150), C(60, 70, 72));
                if (n.Contains("charred")) return L(charred, C(210, 70, 30), C(45, 40, 38));
                if (n.Contains("iron")) return L(darkWood, C(140, 144, 150), C(120, 122, 128));
                if (n.Contains("bone")) return L(C(205, 196, 170), C(222, 214, 190), C(190, 182, 158));
                return L(wood, C(215, 200, 170), C(150, 150, 150));
            }
            if (n.Contains("flint")) return L(wood, C(205, 205, 200), C(120, 120, 118));
            if (n.Contains("fire")) return L(C(60, 46, 36), C(235, 95, 30), C(70, 50, 40));
            if (n.Contains("bronze")) return L(wood, C(196, 140, 62), C(184, 128, 58));
            if (n.Contains("iron")) return L(darkWood, C(150, 154, 160), C(125, 128, 134));
            if (n.Contains("obsidian")) return L(C(48, 40, 52), C(62, 36, 84), C(34, 26, 40));
            if (n.Contains("poison")) return L(darkWood, C(90, 200, 50), C(80, 120, 60));
            if (n.Contains("silver")) return L(C(190, 176, 146), C(228, 230, 236), C(210, 214, 222));
            if (n.Contains("frost")) return L(C(170, 196, 214), C(110, 220, 235), C(150, 210, 230));
            if (n.Contains("needle")) return L(C(206, 190, 150), C(220, 170, 70), C(200, 184, 146));
            if (n.Contains("carapace")) return L(C(70, 62, 52), C(48, 150, 160), C(60, 70, 72));
            if (n.Contains("charred")) return L(charred, C(215, 72, 28), C(45, 40, 38));
            // ArrowWood and any unknown/modded arrow: warm wood shaft, natural tan/white feathers, grey stone tip.
            return L(wood, C(222, 210, 182), C(140, 136, 128));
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

        /// <summary>Same wall-placement flags as the Potion Shelf and the Wall Weapon Rack.</summary>
        private static void ApplyPlacement(Piece piece)
        {
            piece.m_groundPiece = false;
            piece.m_groundOnly = false;
            piece.m_cultivatedGroundOnly = false;
            piece.m_inCeilingOnly = false;
            piece.m_notOnFloor = true;
            piece.m_notOnTiltingSurface = false; // piece_chest_wood sets this; with m_notOnFloor it would reject walls too
            piece.m_noClipping = true;
            piece.m_noInWater = true;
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

            try { BuildRack(clone, container); }
            catch (Exception e) { Plugin.Log?.LogError($"{DisplayName}: modelling failed: {e}"); }

            // Hammer icon from the -Z room side: hooks, nails and a crisp bundle of ~14 wood arrows.
            Sprite icon = null;
            var bundle = clone.transform.Find(BundleName);
            try
            {
                SetBundle(bundle, IconArrows, false, LookOf("ArrowWood"), 1f);
                icon = BarrelIcons.Render(clone, DisplayName, true);
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: icon render failed: {e.Message}"); }
            finally { SetBundle(bundle, 0, false, LookOf("ArrowWood"), 1f); }
            if (icon == null && piece != null) icon = piece.m_icon;
            if (icon != null && piece != null) piece.m_icon = icon;

            if (clone.GetComponent<WallQuiverDisplay>() == null) clone.AddComponent<WallQuiverDisplay>();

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

        private static void BuildRack(GameObject clone, Container container)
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

            // Strip the wooden chest (same approach as the Wood Holders and Weapon Racks).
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
            // Destroy (not just disable) the chest's inherited colliders, before our ColliderName boxes are added,
            // so ghost-clipping checks cannot hit them.
            int disabledCols = 0;
            foreach (var c in clone.GetComponentsInChildren<Collider>(true))
            {
                if (c == null) continue;
                UnityEngine.Object.DestroyImmediate(c);
                disabledCols++;
            }
            // Remove snap points inherited from the chest so only our four remain.
            int removedSnaps = 0;
            foreach (var t in clone.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == root) continue;
                bool snap = false;
                try { snap = t.CompareTag("snappoint"); } catch (Exception) { }
                if (snap) { UnityEngine.Object.DestroyImmediate(t.gameObject); removedSnaps++; }
            }
            container.m_open = null;
            container.m_closed = null;
            foreach (var bh in clone.GetComponentsInChildren<Behaviour>(true))
            {
                if (bh == null) continue;
                string tn = bh.GetType().Name;
                if (tn == "Animation" || tn == "Animator") bh.enabled = false;
            }

            var fineWood = MakeMaterial(src, "finewood", "sb_arrow_rack_finewood");
            var bronze = MakeMaterial(src, "bronze", "sb_arrow_rack_bronze");
            var shaft = MakeMaterial(src, "plain", "sb_arrow_shaft");
            var fletch = MakeMaterial(src, "feather", "sb_arrow_fletching");

            var frameMesh = BuildFrameMesh();
            _meshes.Add(frameMesh);
            var frame = new GameObject(FrameName);
            frame.transform.SetParent(root, false);
            frame.layer = layer;
            frame.AddComponent<MeshFilter>().sharedMesh = frameMesh;
            frame.AddComponent<MeshRenderer>().sharedMaterials = new[] { fineWood, bronze };
            try { frame.tag = tag; } catch (Exception) { }

            // Tight piece-layer colliders: one per hook block/arm.
            var cols = new GameObject(ColliderName);
            cols.transform.SetParent(root, false);
            cols.layer = layer;
            try { cols.tag = tag; } catch (Exception) { }
            // Backing plank: z 0 (wall) .. -PlankDepth.
            AddBox(cols, new Vector3(0f, PlankCenterY, -PlankDepth * 0.5f), new Vector3(PlankWidth, PlankHeight, PlankDepth));
            foreach (float hx in new[] { -HookX, HookX })
                AddBox(cols, new Vector3(hx, 0.075f, -0.072f - PlankDepth), new Vector3(0.06f, 0.15f, 0.144f));
            AddBox(cols, new Vector3(0f, 0.085f, BundleZ), new Vector3(0.50f, 0.07f, 0.07f));   // bundle between the hooks

            // Bundle: 20 pre-placed arrows (+ a bolt variant each), all hidden on the prefab (empty placement ghost).
            var oldBundle = root.Find(BundleName);
            if (oldBundle != null) UnityEngine.Object.DestroyImmediate(oldBundle.gameObject);
            var bundle = new GameObject(BundleName);
            bundle.layer = layer;
            bundle.transform.SetParent(root, false);
            var arrowMesh = BuildAmmoMesh(false);
            var boltMesh = BuildAmmoMesh(true);
            _meshes.Add(arrowMesh); _meshes.Add(boltMesh);
            var layout = BundleLayout();
            for (int i = 0; i < layout.Count; i++)
            {
                var L = layout[i];
                foreach (bool bolt in new[] { false, true })
                {
                    var go = new GameObject((bolt ? "sb_bolt_" : "sb_arrow_") + i.ToString("00"));
                    go.layer = layer;
                    go.transform.SetParent(bundle.transform, false);
                    go.transform.localPosition = L.Pos;
                    go.transform.localRotation = L.Rot;
                    go.AddComponent<MeshFilter>().sharedMesh = bolt ? boltMesh : arrowMesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = new[] { shaft, fletch, shaft };
                    go.SetActive(false);
                }
            }

            AddSnapPoints(root);

            try
            {
                var wnt = clone.GetComponent<WearNTear>();
                if (wnt != null)
                {
                    wnt.m_materialType = WearNTear.MaterialType.Wood;
                    wnt.m_burnable = true;
                    wnt.m_noSupportWear = true;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: could not set wear type: {e.Message}"); }

            Plugin.Log?.LogInfo($"{DisplayName}: hid {hidden} chest renderers, removed {disabledCols} chest colliders, removed {removedSnaps} inherited snap points; " +
                                $"frame {frameMesh.vertexCount} verts, {layout.Count} arrows + {layout.Count} bolts; layer {layer}({LayerMask.LayerToName(layer)}); " +
                                $"wood {(fineWood != null && fineWood.shader != null ? fineWood.shader.name : "none")}.");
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
                ("snap_left", new Vector3(-HalfSnapW, 0f, 0f)),
                ("snap_right", new Vector3(HalfSnapW, 0f, 0f)),
                ("snap_top", new Vector3(0f, HalfSnapH, 0f)),
                ("snap_bottom", new Vector3(0f, -HalfSnapH, 0f)),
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

        // ------------------------------------------------------------------ bundle layout & display

        internal struct AmmoPlacement { public Vector3 Pos; public Quaternion Rot; }

        private static float Jit(int i, int k)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + k * 668265263 + 4211);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f * 2f - 1f;
            }
        }

        private static readonly int[] RowCounts = { 5, 4, 5, 4, 2 }; // bottom row first, sums to 20

        /// <summary>20 horizontal arrows stacked bottom row first in a cradled bundle, with small deterministic jitter.</summary>
        internal static List<AmmoPlacement> BundleLayout()
        {
            var list = new List<AmmoPlacement>();
            const float pitchZ = 0.0115f, pitchY = 0.0102f, r = 0.0052f;
            int i = 0;
            for (int row = 0; row < RowCounts.Length && i < ArrowCount; row++)
            {
                int count = RowCounts[row];
                float y = BundleBottomY + r + row * pitchY;
                for (int j = 0; j < count && i < ArrowCount; j++, i++)
                {
                    float z = BundleZ + (j - (count - 1) * 0.5f) * pitchZ;
                    var p = new AmmoPlacement
                    {
                        Pos = new Vector3(0.006f * Jit(i, 1), y + 0.0008f * Jit(i, 2), z + 0.0008f * Jit(i, 3)),
                    };
                    float yaw = 1.2f * Jit(i, 4);    // around Y
                    float pitch = 0.9f * Jit(i, 5);  // around Z
                    float roll = 60f * Jit(i, 6) + 18f * i; // around X: rotates the fletching vanes
                    p.Rot = Quaternion.Euler(roll, yaw, pitch);
                    list.Add(p);
                }
            }
            return list;
        }

        private static MaterialPropertyBlock _pb;

        private static void ApplyTint(MeshRenderer mr, int sub, Color c)
        {
            if (_pb == null) _pb = new MaterialPropertyBlock();
            _pb.Clear();
            mr.GetPropertyBlock(_pb, sub);
            _pb.SetColor("_Color", c);
            mr.SetPropertyBlock(_pb, sub);
        }

        /// <summary>Shows the first 'count' bundle positions using arrows or bolts, tinted for the ammo type.</summary>
        internal static void SetBundle(Transform bundle, int count, bool bolts, AmmoLook look, float scale)
        {
            if (bundle == null) return;
            for (int c = 0; c < bundle.childCount; c++)
            {
                var ch = bundle.GetChild(c);
                bool isBolt = ch.name.StartsWith("sb_bolt_", StringComparison.Ordinal);
                int idx;
                if (!int.TryParse(ch.name.Substring(ch.name.Length - 2), out idx)) continue;
                bool on = idx < count && isBolt == bolts;
                if (ch.gameObject.activeSelf != on) ch.gameObject.SetActive(on);
                if (!on) continue;
                ch.localScale = new Vector3(1f, scale, scale);
                var mr = ch.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                ApplyTint(mr, 0, look.Shaft);
                ApplyTint(mr, 1, look.Fletch);
                ApplyTint(mr, 2, look.Head);
            }
        }

        /// <summary>Visible count from the stored stack: 0 when empty, else ceil(total / capacity * 20) clamped to 1..20.</summary>
        internal static int Compute(Inventory inv, out bool bolts, out AmmoLook look)
        {
            bolts = false; look = LookOf("ArrowWood");
            if (inv == null) return 0;
            int total = 0, slots = Mathf.Max(1, inv.GetWidth() * inv.GetHeight()), occupied = 0;
            float capacity = 0f;
            ItemDrop.ItemData best = null;
            foreach (var it in inv.GetAllItems())
            {
                if (it == null) continue;
                occupied++;
                int s = Mathf.Max(0, it.m_stack);
                total += s;
                int ms = it.m_shared != null ? it.m_shared.m_maxStackSize : 100;
                capacity += ms > 0 ? ms : 100;
                if (best == null || s > best.m_stack) best = it;
            }
            capacity += Mathf.Max(0, slots - occupied) * 100f;
            if (total <= 0 || capacity <= 0f) return 0;
            if (best != null)
            {
                string n = BarrelLookup.ItemPrefabName(best) ?? "";
                bolts = IsBolt(n) || IsBolt(best.m_shared?.m_name);
                look = LookOf(n.Length > 0 ? n : best.m_shared?.m_name);
            }
            float ratio = Mathf.Clamp01(total / capacity);
            return Mathf.Clamp(Mathf.CeilToInt(ratio * ArrowCount), 1, ArrowCount);
        }

        // ------------------------------------------------------------------ mesh building

        private static readonly List<Mesh> _meshes = new List<Mesh>();

        private sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int>[] T = { new List<int>(), new List<int>(), new List<int>() };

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

            /// <summary>Triangle without re-winding (double-sided vanes add both orders explicitly).</summary>
            public void TriRaw(int sub, int a, int b, int c) { T[sub].Add(a); T[sub].Add(b); T[sub].Add(c); }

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

        private const float UvScale = 2.4f;

        private static Vector2 UVProj(Vector3 p, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az) return new Vector2(p.z, p.y) * UvScale;
            if (ay >= az) return new Vector2(p.x, p.z) * UvScale;
            return new Vector2(p.x, p.y) * UvScale;
        }

        /// <summary>Box beam from a to b with a chamfered (octagonal) cross-section; w along u, h along v.</summary>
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

        /// <summary>Hammered bronze nail head: squat faceted dome on the front face of a wall block, facing -Z.</summary>
        private static void AddNailHead(MB mb, int sub, Vector3 center, float radius)
        {
            const int seg = 8;
            Vector3 axis = Vector3.back;
            Vector3 top = center + axis * radius * 0.55f;
            int topIdx = mb.Add(top, axis, new Vector2(0.5f, 0.5f));
            var rimA = new int[seg]; var rimB = new int[seg]; var baseR = new int[seg];
            for (int k = 0; k < seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg + Mathf.PI / seg;
                Vector3 rad = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 pr = center + rad * radius * 0.82f + axis * radius * 0.38f;
                Vector3 pb = center + rad * radius;
                rimA[k] = mb.Add(pr, (axis + rad).normalized, new Vector2(0.5f + 0.4f * rad.x, 0.5f + 0.4f * rad.y));
                rimB[k] = mb.Add(pr, (rad + axis * 0.3f).normalized, new Vector2(0.5f + 0.4f * rad.x, 0.5f + 0.4f * rad.y));
                baseR[k] = mb.Add(pb, (rad + axis * 0.3f).normalized, new Vector2(0.5f + 0.5f * rad.x, 0.5f + 0.5f * rad.y));
            }
            for (int k = 0; k < seg; k++)
            {
                int k2 = (k + 1) % seg;
                float am = (k + 0.5f) * Mathf.PI * 2f / seg + Mathf.PI / seg;
                Vector3 midRad = new Vector3(Mathf.Cos(am), Mathf.Sin(am), 0f);
                mb.Tri(sub, topIdx, rimA[k], rimA[k2], (axis * 1.5f + midRad * 0.5f).normalized);
                mb.Quad(sub, rimB[k], baseR[k], baseR[k2], rimB[k2], midRad);
            }
        }

        /// <summary>
        /// Fine-wood backing plank against the wall, plus two fine-wood wall blocks with bronze nail heads and
        /// upward-curving notched cradle hooks mounted on the plank's front face (shifted forward by PlankDepth).
        /// </summary>
        private static Mesh BuildFrameMesh()
        {
            var mb = new MB();
            // Backing plank: chamfered fine-wood board, z 0 (wall) .. -PlankDepth. Front/back UVs run along X (wood grain).
            AddBeam(mb, 0, new Vector3(-PlankWidth * 0.5f, PlankCenterY, -PlankDepth * 0.5f),
                    new Vector3(PlankWidth * 0.5f, PlankCenterY, -PlankDepth * 0.5f), PlankHeight, PlankDepth, Vector3.up, 0.25f);
            const float fz = -PlankDepth; // hooks sit on the front face of the plank
            foreach (float hx in new[] { -HookX, HookX })
            {
                // Wall block: carved fine-wood block against the wall (z -0.03..0), slightly tapered top.
                AddBeam(mb, 0, new Vector3(hx, 0.012f, -0.015f + fz), new Vector3(hx, 0.150f, -0.015f + fz), 0.056f, 0.030f, Vector3.right, 0.22f);
                // Small carved cap on top of the block.
                AddBeam(mb, 0, new Vector3(hx, 0.146f, -0.017f + fz), new Vector3(hx, 0.160f, -0.017f + fz), 0.062f, 0.034f, Vector3.right, 0.3f);
                // Bronze nail head pinning the block to the wall, above the cradle arm.
                AddNailHead(mb, 1, new Vector3(hx, 0.118f, -0.030f + fz), 0.0125f);

                // Cradle arm: out from the block toward -Z, dipping slightly, then curving up to a hooked lip.
                Vector2[] path =
                {
                    new Vector2(-0.022f, 0.050f), new Vector2(-0.060f, 0.044f), new Vector2(-0.098f, 0.043f),
                    new Vector2(-0.124f, 0.052f), new Vector2(-0.138f, 0.072f), new Vector2(-0.142f, 0.096f),
                };
                for (int k = 0; k < path.Length - 1; k++)
                {
                    var a = new Vector3(hx, path[k].y, path[k].x + fz);
                    var b = new Vector3(hx, path[k + 1].y, path[k + 1].x + fz);
                    AddBeam(mb, 0, a, b, 0.034f, 0.020f, Vector3.right, 0.3f);
                }
                // Carved knob on the hook tip.
                AddBeam(mb, 0, new Vector3(hx, 0.094f, -0.142f + fz), new Vector3(hx, 0.106f, -0.143f + fz), 0.038f, 0.022f, Vector3.right, 0.35f);
                // Small carved brace under the arm where it leaves the block.
                AddBeam(mb, 0, new Vector3(hx, 0.018f, -0.026f + fz), new Vector3(hx, 0.040f, -0.056f + fz), 0.026f, 0.016f, Vector3.right, 0.3f);
            }
            return mb.Build("sb_arrow_rack_frame", 2);
        }

        /// <summary>
        /// One horizontal arrow or bolt along X, centred at the origin: arrowhead on -X (submesh 2), shaft (submesh 0),
        /// 3-vane fletching and nock on +X (fletching submesh 1).
        /// </summary>
        private static Mesh BuildAmmoMesh(bool bolt)
        {
            var mb = new MB();
            float half = bolt ? BoltHalfLen : ArrowHalfLen;
            float r = bolt ? 0.0052f : 0.0040f;
            float headLen = bolt ? 0.050f : 0.062f;
            float headW = bolt ? 0.0090f : 0.0075f;
            float fletchLen = bolt ? 0.070f : 0.090f;
            float vaneH = bolt ? 0.011f : 0.013f;
            float xTip = -half, xHeadBase = -half + headLen, xTail = half, xFletchStart = half - fletchLen - 0.012f;
            const int seg = 6;

            // Shaft: hexagonal prism along X.
            var ringA = new int[seg]; var ringB = new int[seg];
            for (int k = 0; k < seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg;
                Vector3 rad = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                Vector3 pa = new Vector3(xHeadBase, 0f, 0f) + rad * r, pb = new Vector3(xTail, 0f, 0f) + rad * r;
                ringA[k] = mb.Add(pa, rad, new Vector2(0f, k / (float)seg));
                ringB[k] = mb.Add(pb, rad, new Vector2(1f, k / (float)seg));
            }
            for (int k = 0; k < seg; k++)
            {
                int k2 = (k + 1) % seg;
                float am = (k + 0.5f) * Mathf.PI * 2f / seg;
                mb.Quad(0, ringA[k], ringB[k], ringB[k2], ringA[k2], new Vector3(0f, Mathf.Cos(am), Mathf.Sin(am)));
            }
            // Nock end cap.
            int capC = mb.Add(new Vector3(xTail, 0f, 0f), Vector3.right, new Vector2(0.5f, 0.5f));
            for (int k = 0; k < seg; k++) mb.Tri(0, capC, ringB[k], ringB[(k + 1) % seg], Vector3.right);

            // Arrowhead / bolt head: flattened diamond blade (arrows) or stout bodkin (bolts), tip at xTip.
            float xMid = xHeadBase - headLen * 0.38f;
            Vector3 tip = new Vector3(xTip, 0f, 0f);
            Vector3[] blade =
            {
                new Vector3(xMid, headW, 0f), new Vector3(xHeadBase + 0.004f, headW * 0.35f, 0f),
                new Vector3(xHeadBase + 0.004f, 0f, headW * (bolt ? 0.7f : 0.28f)), new Vector3(xHeadBase + 0.004f, -headW * 0.35f, 0f),
                new Vector3(xMid, -headW, 0f), new Vector3(xHeadBase + 0.004f, 0f, -headW * (bolt ? 0.7f : 0.28f)),
            };
            // Simpler: octahedral bipyramid around the head, flattened in Z for arrows.
            float zf = bolt ? 0.8f : 0.30f;
            Vector3[] eq =
            {
                new Vector3(xMid, headW, 0f), new Vector3(xMid, 0f, headW * zf), new Vector3(xMid, -headW, 0f), new Vector3(xMid, 0f, -headW * zf),
            };
            Vector3 backC = new Vector3(xHeadBase + 0.003f, 0f, 0f);
            var eqi = new int[4];
            for (int k = 0; k < 4; k++) eqi[k] = mb.Add(eq[k], (eq[k] - new Vector3(xMid, 0f, 0f)).normalized + Vector3.left * 0.2f, new Vector2(k / 4f, 0.5f));
            int tipI = mb.Add(tip, Vector3.left, new Vector2(0f, 0.5f));
            int backI = mb.Add(backC, Vector3.right, new Vector2(1f, 0.5f));
            for (int k = 0; k < 4; k++)
            {
                int k2 = (k + 1) % 4;
                Vector3 m1 = ((eq[k] + eq[k2]) * 0.5f - new Vector3(xMid, 0f, 0f)).normalized;
                mb.Tri(2, tipI, eqi[k], eqi[k2], m1 + Vector3.left * 0.6f);
                mb.Tri(2, backI, eqi[k], eqi[k2], m1 + Vector3.right * 0.6f);
            }

            // Fletching: three vanes 120 degrees apart around the shaft near the nock.
            for (int v = 0; v < 3; v++)
            {
                float a = v * Mathf.PI * 2f / 3f + Mathf.PI / 2f;
                Vector3 rad = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                Vector3 side = new Vector3(0f, -Mathf.Sin(a), Mathf.Cos(a));
                float x0 = xFletchStart, x1 = xTail - 0.010f;
                Vector3 p0 = new Vector3(x0, 0f, 0f) + rad * r * 0.9f;                      // leading root
                Vector3 p1 = new Vector3(x0 + fletchLen * 0.30f, 0f, 0f) + rad * (r + vaneH); // leading outer edge
                Vector3 p2 = new Vector3(x1 - fletchLen * 0.12f, 0f, 0f) + rad * (r + vaneH * 0.92f);
                Vector3 p3 = new Vector3(x1, 0f, 0f) + rad * r * 0.9f;                      // trailing root
                int i0 = mb.Add(p0, side, new Vector2(0f, 0f));
                int i1 = mb.Add(p1, side, new Vector2(0.3f, 1f));
                int i2 = mb.Add(p2, side, new Vector2(0.9f, 1f));
                int i3 = mb.Add(p3, side, new Vector2(1f, 0f));
                int j0 = mb.Add(p0, -side, new Vector2(0f, 0f));
                int j1 = mb.Add(p1, -side, new Vector2(0.3f, 1f));
                int j2 = mb.Add(p2, -side, new Vector2(0.9f, 1f));
                int j3 = mb.Add(p3, -side, new Vector2(1f, 0f));
                mb.TriRaw(1, i0, i1, i2); mb.TriRaw(1, i0, i2, i3);
                mb.TriRaw(1, j0, j2, j1); mb.TriRaw(1, j0, j3, j2);
            }
            return mb.Build(bolt ? "sb_bolt" : "sb_arrow", 3);
        }

        // ------------------------------------------------------------------ materials & textures

        private static bool Is2DShaderProperty(Material m, string slot)
        {
            try { return m.HasProperty(slot); } catch (Exception) { return false; }
        }

        private static void SetIf2D(Material m, string slot, Texture tex)
        {
            if (Is2DShaderProperty(m, slot)) m.SetTexture(slot, tex);
        }

        private static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>(StringComparer.Ordinal);

        /// <summary>Custom/Piece material (DX11-safe) with procedural textures: finewood, bronze, plain (tintable near-white), feather.</summary>
        private static Material MakeMaterial(Material src, string style, string name)
        {
            if (_mats.TryGetValue(style, out var cached) && cached != null) return cached;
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
            BuildPixels(style, out var alb, out var hgt, out float nstr);
            SetIf2D(m, "_MainTex", MakeTex(name, alb, false));
            SetIf2D(m, "_BumpMap", MakeTex(name + "_normal", NormalFromHeight(hgt, nstr), true));
            foreach (var s in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex" }) SetIf2D(m, s, null);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            bool bronze = style == "bronze";
            float gloss = bronze ? 0.38f : 0.14f;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", bronze ? 0.6f : 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bronze ? 0.6f : 0.7f);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            foreach (var p in new[] { "_Cutoff", "_Moss", "_MossAmount", "_Wear", "_Snow", "_SnowAmount" })
                if (m.HasProperty(p)) m.SetFloat(p, 0f);
            foreach (var k in new[] { "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON", "_METALLICGLOSSMAP", "_SPECGLOSSMAP", "_EMISSION" }) m.DisableKeyword(k);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            _mats[style] = m;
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

        private static void BuildPixels(string style, out Color32[] albedo, out float[] height, out float normalStrength)
        {
            int n = TexSize;
            albedo = new Color32[n * n];
            height = new float[n * n];
            normalStrength = style == "bronze" ? 2.0f : 1.4f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float grain = Hash01(x, y, 77);
                    float broad = VNoise(u, v, 4, 4, 5) * 0.6f + VNoise(u, v, 8, 8, 9) * 0.4f;
                    float r, g, b, h;
                    if (style == "bronze")
                    {
                        float dent = VNoise(u, v, 8, 8, 51);
                        float shade = 0.88f + (broad - 0.5f) * 0.26f - Mathf.Clamp01(0.5f - dent) * 0.3f + (grain - 0.5f) * 0.08f;
                        r = 176f * shade; g = 124f * shade; b = 62f * shade;
                        float patina = Mathf.Clamp01((VNoise(u, v, 6, 6, 57) - 0.66f) * 3f) * 0.35f;
                        r = Mathf.Lerp(r, 80f, patina); g = Mathf.Lerp(g, 120f, patina); b = Mathf.Lerp(b, 100f, patina);
                        h = 0.6f + (dent - 0.5f) * 0.5f;
                    }
                    else if (style == "finewood")
                    {
                        float warp = (VNoise(u, v, 3, 2, 31) - 0.5f) * 0.12f;
                        float lines = 0.5f + 0.5f * Mathf.Sin((v + warp) * 2f * Mathf.PI * 11f + VNoise(u, v, 6, 3, 33) * 2.5f);
                        float streak = VNoise(u, v, 2, 12, 35);
                        float shade = 0.98f - Mathf.Pow(lines, 4f) * 0.16f + (streak - 0.5f) * 0.12f + (grain - 0.5f) * 0.06f;
                        r = 184f * shade; g = 146f * shade; b = 98f * shade;
                        h = 0.75f - Mathf.Pow(lines, 4f) * 0.18f + (grain - 0.5f) * 0.05f;
                    }
                    else if (style == "feather")
                    {
                        // Near-white feather with fine diagonal barbs, tinted per ammo type.
                        float barb = 0.5f + 0.5f * Mathf.Sin((u * 1.0f + v * 2.2f) * 2f * Mathf.PI * 18f);
                        float shade = 0.97f - Mathf.Pow(barb, 3f) * 0.10f + (grain - 0.5f) * 0.04f;
                        r = 236f * shade; g = 234f * shade; b = 230f * shade;
                        h = 0.7f - Mathf.Pow(barb, 3f) * 0.2f;
                    }
                    else
                    {
                        // Plain near-white with faint grain, tinted per ammo type (shafts and heads).
                        float lines = VNoise(u, v, 2, 16, 41);
                        float shade = 0.97f + (lines - 0.5f) * 0.08f + (grain - 0.5f) * 0.03f;
                        r = 232f * shade; g = 230f * shade; b = 226f * shade;
                        h = 0.7f + (lines - 0.5f) * 0.1f;
                    }
                    albedo[idx] = CB(r, g, b);
                    height[idx] = h;
                }
        }
    }

    /// <summary>
    /// Per placed Wall Arrow Rack: shows 0-20 arrows/bolts across the hooks in proportion to the stored stack,
    /// tinted by ammo type. Refreshes on inventory change/load, every 0.5 s, and on Show Items On Top / Visual Item Scale changes.
    /// </summary>
    public class WallQuiverDisplay : MonoBehaviour
    {
        private static readonly List<WallQuiverDisplay> Live = new List<WallQuiverDisplay>();
        private Container _container;
        private Inventory _inventory;
        private Action _handler;
        private Transform _bundle;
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
                _bundle = transform.Find(WallQuiver.BundleName);
                _nview = GetComponent<ZNetView>();
                _ghost = IsPreview();
                if (_ghost) { WallQuiver.SetBundle(_bundle, 0, false, WallQuiver.LookOf("ArrowWood"), 1f); return; }
                Live.Add(this);
                Hook();
                Refresh();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Wall Arrow Rack display Awake failed (ignored): {e}"); }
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
            catch (Exception e) { Plugin.Log?.LogWarning($"Wall Arrow Rack display refresh failed: {e.Message}"); }
        }

        internal void RefreshFromLoad()
        {
            if (_ghost && !Recheck()) return;
            try { Hook(); _signature = null; Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Wall Arrow Rack load refresh failed: {e.Message}"); }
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
            if (_bundle == null) _bundle = transform.Find(WallQuiver.BundleName);
            if (_bundle == null) return;
            if (_inventory == null) Hook();
            bool show = Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value;
            float scale = Plugin.VisualScale != null ? Mathf.Clamp(Plugin.VisualScale.Value, 0.6f, 1.4f) : 1f;
            int count = show ? WallQuiver.Compute(_inventory, out bool bolts, out var look) : 0;
            WallQuiver.Compute(_inventory, out bool b2, out var look2);
            string sig = count + "|" + b2 + "|" + scale.ToString("0.###") + "|" + ColorUtility.ToHtmlStringRGB(look2.Shaft) + ColorUtility.ToHtmlStringRGB(look2.Fletch) + ColorUtility.ToHtmlStringRGB(look2.Head);
            if (sig == _signature) return;
            _signature = sig;
            WallQuiver.SetBundle(_bundle, count, b2, look2, scale);
        }
    }

    [HarmonyPatch(typeof(Container), "Awake")]
    internal static class WallQuiver_Container_Awake
    {
        private static void Postfix(Container __instance)
        {
            try { __instance?.GetComponent<WallQuiverDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Wall Arrow Rack Container.Awake postfix failed (ignored): {e}"); }
        }
    }

    [HarmonyPatch(typeof(Container), "Load")]
    internal static class WallQuiver_Container_Load
    {
        private static void Postfix(Container __instance)
        {
            try { __instance?.GetComponent<WallQuiverDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Wall Arrow Rack Container.Load postfix failed (ignored): {e}"); }
        }
    }
}
