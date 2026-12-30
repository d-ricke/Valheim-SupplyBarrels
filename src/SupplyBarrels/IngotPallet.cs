using System;
using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// Ingot Pallet (sb_ingot_pallet): a low Norse timber pallet (3 bottom stringer runners along Z, 8 chamfered
    /// rough-hewn deck planks across X with dark gaps and iron/wood pegs), 1.00 m wide (X) x 1.00 m deep (Z) x
    /// 0.125 m tall, grounded at y = 0. It is a real floor Container (stripped piece_chest_wood clone keeping
    /// Container, Piece, WearNTear, ZNetView), so Craft From Containers pulls from it like a chest.
    /// 2x1 grid. Accepts metal ingots/bars ("auto": Tin, Copper, Bronze, Iron, Silver, BlackMetal, Flametal,
    /// FlametalNew, plus modded items with "ingot" in the name, or Material-typed "metalbar"/"_bar" items).
    /// Shows one 1:1 vanilla dropped ingot per stored bar (no cap), bottom-up in criss-cross layers, each
    /// visible bar coloured as the metal it represents. Four inactive bottom-corner "snappoint" children. Comfort 0.
    /// </summary>
    internal static class IngotPallet
    {
        public const string Prefab = "sb_ingot_pallet";
        public const string DisplayName = "Ingot Pallet";
        public const string AutoAllowed = "auto";
        public const string Costs = "Wood:6:True";
        public const string Description = "A low 1x1 timber pallet for metal ingots (2x1). Shows one stacked bar for each ingot stored, coloured by metal.";

        public const string PalletName = "sb_ingot_pallet_base";
        public const string ColliderName = "sb_ingot_pallet_colliders";
        public const string BarsName = "sb_ingot_bars";
        // 0.0.27: invisible solid top collider, enabled only while the pallet is full, so another pallet can rest on the stack.
        public const string TopSupportName = "sb_ingot_pallet_top_support";
        private const float TopSupportThickness = 0.04f;
        private static readonly string[] TopSnapNames = { "snap_top_fl", "snap_top_fr", "snap_top_bl", "snap_top_br" };

        // Footprint (root space, metres).
        public const float HalfW = 0.50f;     // X: 0.0.23: 1.0 m footprint (1x1, half of a 2x2 wood floor panel)
        public const float HalfD = 0.50f;     // Z
        // 3-layer base pallet totaling 0.260 m exact:
        //   - Bottom: 3 flat perpendicular boards along X (0.04 m tall, y = 0.00..0.04, width 0.14 m)
        //   - Middle: 3 tall stringer runners along Z (0.16 m tall, y = 0.04..0.20, width 0.085 m)
        //   - Top:    8 chamfered deck planks along X (0.06 m tall, y = 0.20..0.26)
        // Deck top 0.26 m + 8 ingot layers (~0.74 m) = 1.00 m cube so another pallet stacks cleanly on top.
        public const float DeckTop = 0.26f;
        private const float BottomBoardTop = 0.04f;
        private const float BottomBoardWidth = 0.14f;
        private const float RunnerTop = 0.20f;
        private const float RunnerWidth = 0.085f;

        // 0.0.23: no visual cap. One 1:1 bar is drawn per stored ingot, up to whatever the container holds.
        public const int IconBars = 16;
        public const int Layers = 8;          // 0.0.27: 60 ingots (default 2x1) = 6 full 2x4 layers (48) + 2 hollow 6-bar layers (12)
        public const int FullLayersBelow = 6; // layers 0-5 are full 2x4
        public const int HollowLayers = 2;    // layers 6-7 are 6-bar hollow-centre borders
        public const int PerHollowLayer = 6;
        public const int FullStackCount = FullLayersBelow * PerLayer + HollowLayers * PerHollowLayer; // 60
        public const int PerLayer = 8;        // 0.0.26: 2 x 4 per layer (2 end-to-end along the length x 4 side-by-side)

        // 0.0.26: 2x4 layout. Usable deck = 1.0 m - 2 x 0.03 m margin = 0.94 m. Small gaps between neighbouring bars.
        public const int GridAlong = 2;       // bars end-to-end along the bar length
        public const int GridAcross = 4;      // bars side-by-side across the bar width
        private const float DeckMargin = 0.03f;
        private const float BarGap = 0.01f;

        // Ingot mesh dimensions (built with its length along X).
        private const float BarLen = 0.28f;
        private const float BarWid = 0.11f;
        private const float BarHgt = 0.065f;

        private const float Pitch5 = 0.124f;  // spacing of the 5 bars across (bar width + gap)
        private const float Pitch2 = 0.296f;  // spacing of the 2 rows (bar length + gap)

        // 0.0.23: snap points sit on the pallet's bottom corners (y = 0, bottom of the runners).
        public const float SnapHalfW = 0.50f;
        public const float SnapHalfD = 0.50f;

        public static BarrelDef MakeDef() => new BarrelDef
        {
            Prefab = Prefab, DisplayName = DisplayName, Item = AutoAllowed, ItemAmount = 0,
            Kind = PieceKind.IngotPallet, DefaultCosts = Costs, DefaultColumns = 2, DefaultRows = 1,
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

        private static GameObject FindPrefabAsset(string name) => PrefabUtil.FindPrefabAsset(name, true, true);

        private static CraftingStation FindStation(string prefabName) => PrefabUtil.FindStation(prefabName);

        /// <summary>Floor placement.</summary>
        private static void ApplyPlacement(Piece piece)
        {
            piece.m_notOnFloor = false;
            piece.m_inCeilingOnly = false;
            // 0.0.23: behave like a floor chest so it rests on, and snaps onto, floor tiles.
            // m_groundPiece would reject placement wherever the aim ray hits a piece instead of terrain.
            piece.m_groundPiece = false;
            piece.m_groundOnly = false;
            piece.m_notOnWood = false;
            piece.m_noClipping = false;
            piece.m_clipEverything = false;
            piece.m_clipGround = false;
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
                Category = Plugin.CategoryOf(rt.Def),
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
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.CategoryOf(rt.Def)); }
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

            // WearNTear.s_rayMask only checks "piece" (not "piece_nonsolid"), so base and top-support colliders
            // MUST be on layer "piece" for stacked pallets to receive structural support.
            int supportLayer = LayerMask.NameToLayer("piece");
            if (supportLayer < 0) supportLayer = layer;

            var cols = new GameObject(ColliderName);
            cols.transform.SetParent(root, false);
            cols.layer = supportLayer;
            try { cols.tag = tag; } catch (Exception) { }
            AddBox(cols, new Vector3(0f, DeckTop * 0.5f, 0f), new Vector3(HalfW * 2f, DeckTop, HalfD * 2f));

            // Bars (all hidden on the prefab: the placement ghost shows an empty wood pallet).
            var barsRoot = new GameObject(BarsName);
            barsRoot.transform.SetParent(root, false);
            barsRoot.layer = layer;
            var barMesh = BuildIngotMesh();
            _meshes.Add(barMesh);
            _fallbackBarMesh = barMesh;
            // Bar slots are created on demand by SetBars (one per stored ingot, no fixed cap).
            EnsureBarSlots(barsRoot.transform, IconBars);

            AddSnapPoints(root);
            AddTopStackSupport(root, supportLayer, tag);

            try
            {
                var wnt = clone.GetComponent<WearNTear>();
                if (wnt != null)
                {
                    wnt.m_materialType = WearNTear.MaterialType.Wood;
                    wnt.m_burnable = true;
                    // piece_chest_wood defaults m_supports = false, which makes Player.UpdatePlacementGhost reject
                    // placing another piece on top. Start false (not stackable while empty); SetStackTop enables it when full.
                    wnt.m_supports = false;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: could not set wear type: {e.Message}"); }

            Plugin.Log?.LogInfo($"{DisplayName}: hid {hidden} chest renderers, disabled {disabledCols} chest colliders, removed {removedSnaps} inherited snap points; " +
                                $"pallet {palletMesh.vertexCount} verts, ingot {barMesh.vertexCount} verts; slots on demand; layer {layer}({LayerMask.LayerToName(layer)}); " +
                                $"timber {(timber != null && timber.shader != null ? timber.shader.name : "none")}.");
        }

        private const string BarSlotPrefix = "sb_ingot_slot_";
        private static Mesh _fallbackBarMesh;

        /// <summary>0.0.23: make sure the bars root has at least 'needed' slot children (slots are never destroyed, only hidden).</summary>
        private static void EnsureBarSlots(Transform bars, int needed)
        {
            if (bars == null || _fallbackBarMesh == null) return;
            var have = new HashSet<int>();
            for (int c = 0; c < bars.childCount; c++)
            {
                var ch = bars.GetChild(c);
                int idx;
                if (ch.name.StartsWith(BarSlotPrefix, StringComparison.Ordinal) && int.TryParse(ch.name.Substring(BarSlotPrefix.Length), out idx)) have.Add(idx);
            }
            for (int i = 0; i < needed; i++)
            {
                if (have.Contains(i)) continue;
                var go = new GameObject(BarSlotPrefix + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                go.layer = bars.gameObject.layer;
                go.transform.SetParent(bars, false);
                go.AddComponent<MeshFilter>().sharedMesh = _fallbackBarMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = MetalMaterial(_srcMaterial, "steel");
                go.SetActive(false);
            }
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
            // Bottom corners only. Floor tiles carry snap points at their top-surface corners, so matching a
            // pallet corner to a floor corner puts the pallet flush on top of the tile, aligned to it.
            // Edge midpoints are deliberately omitted: a midpoint snapping to a floor corner would shift the
            // pallet half a metre sideways and break the alignment.
            var pts = new (string name, Vector3 pos)[]
            {
                ("snap_corner_fl", new Vector3(-SnapHalfW, 0f, -SnapHalfD)),
                ("snap_corner_fr", new Vector3(SnapHalfW, 0f, -SnapHalfD)),
                ("snap_corner_bl", new Vector3(-SnapHalfW, 0f, SnapHalfD)),
                ("snap_corner_br", new Vector3(SnapHalfW, 0f, SnapHalfD)),
            };
            foreach (var oldName in new[] { "snap_left", "snap_right", "snap_front", "snap_back" })
            {
                var oldEdge = root.Find(oldName);
                if (oldEdge != null) UnityEngine.Object.DestroyImmediate(oldEdge.gameObject);
            }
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

        /// <summary>
        /// 0.0.27: invisible solid top collider plus 4 top-corner snap points, used to stack another pallet on a full one.
        /// Built disabled / untagged; IngotPalletDisplay enables them only while the pallet is full.
        /// </summary>
        private static void AddTopStackSupport(Transform root, int layer, string tag)
        {
            var old = root.Find(TopSupportName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(TopSupportName);
            go.transform.SetParent(root, false);
            go.layer = layer;
            try { go.tag = tag; } catch (Exception) { }
            float top = DeckTop + Layers * 0.0925f;   // placeholder; moved to the real stack top at runtime
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(HalfW * 2f, TopSupportThickness, HalfD * 2f);
            bc.center = new Vector3(0f, top - TopSupportThickness * 0.5f, 0f);
            bc.isTrigger = false;
            bc.enabled = false;

            var pts = new (string name, Vector3 pos)[]
            {
                (TopSnapNames[0], new Vector3(-SnapHalfW, top, -SnapHalfD)),
                (TopSnapNames[1], new Vector3(SnapHalfW, top, -SnapHalfD)),
                (TopSnapNames[2], new Vector3(-SnapHalfW, top, SnapHalfD)),
                (TopSnapNames[3], new Vector3(SnapHalfW, top, SnapHalfD)),
            };
            foreach (var p in pts)
            {
                var o = root.Find(p.name);
                if (o != null) UnityEngine.Object.DestroyImmediate(o.gameObject);
                var sp = new GameObject(p.name);
                sp.transform.SetParent(root, false);
                sp.transform.localPosition = p.pos;
                sp.transform.localRotation = Quaternion.identity;
                try { sp.tag = "Untagged"; } catch (Exception) { }
                sp.SetActive(false);
            }
        }

        /// <summary>
        /// 0.0.27: when 'full', enable the invisible top collider with its top face at the top of the full stack and
        /// tag the 4 top-corner snap points "snappoint" at that height. Otherwise disable the collider and untag them.
        /// </summary>
        internal static void SetStackTop(Transform root, bool full, int capacity, float scale)
        {
            if (root == null) return;
            var wnt = root.GetComponent<WearNTear>();
            if (wnt != null && wnt.m_supports != full) wnt.m_supports = full;
            var sup = root.Find(TopSupportName);
            float top = StackTop(Mathf.Max(1, capacity), scale);
            if (sup != null)
            {
                int pieceLayer = LayerMask.NameToLayer("piece");
                if (pieceLayer >= 0 && sup.gameObject.layer != pieceLayer) sup.gameObject.layer = pieceLayer;
                var bc = sup.GetComponent<BoxCollider>();
                if (bc != null)
                {
                    bc.center = new Vector3(0f, top - TopSupportThickness * 0.5f, 0f);
                    if (bc.enabled != full) bc.enabled = full;
                }
            }
            foreach (var name in TopSnapNames)
            {
                var sp = root.Find(name);
                if (sp == null) continue;
                var lp = sp.localPosition;
                if (!Mathf.Approximately(lp.y, top)) sp.localPosition = new Vector3(lp.x, top, lp.z);
                string want = full ? "snappoint" : "Untagged";
                try { if (!sp.CompareTag(want)) sp.tag = want; }
                catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: could not tag {name}: {e.Message}"); }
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
        /// 0.0.26: uniform fit scale so a 2 x 4 layer (2 bars end-to-end along the length x 4 bars side-by-side
        /// across the width) fits inside the usable deck (0.94 m) as a roughly square block. Sized from the largest
        /// measured vanilla ingot, so every metal fits. Never scales up (clamped to &lt;= 1).
        /// along  = (usable - (GridAlong - 1) * gap) / (GridAlong * len)
        /// across = (usable - (GridAcross - 1) * gap) / (GridAcross * wid)
        /// fitScale = min(1, along, across)
        /// </summary>
        internal static float FitScale()
        {
            EnsureIngotVisuals();
            float usable = HalfW * 2f - 2f * DeckMargin;
            float len = Mathf.Max(0.01f, _ingotMaxLen);
            float wid = Mathf.Max(0.01f, _ingotMaxWid);
            float along = (usable - (GridAlong - 1) * BarGap) / (GridAlong * len);
            float across = (usable - (GridAcross - 1) * BarGap) / (GridAcross * wid);
            return Mathf.Clamp(Mathf.Min(along, across), 0.05f, 1f);
        }

        /// <summary>
        /// 0.0.27: one position per stored ingot (no cap), bottom-up.
        /// Layers 0-5: alternating criss-cross 2 x 4 layers (8 bars each), exactly as 0.0.26.
        /// Layers 6-7: 6 bars each, a hollow square border around a 2-ingot empty square in the centre.
        ///   Layer 6: 2 bars along X on the front edge, 2 along X on the back edge, 1 along Z on the left middle,
        ///            1 along Z on the right middle. Layer 7: the same border rotated 90 degrees around Y.
        /// Layers 8+: (custom grids above 60) full 2 x 4 layers again, alternating criss-cross.
        /// Bars are uniformly scaled by fitScale (x Visual Item Scale). Layer pitch = scaled bar height.
        /// </summary>
        internal static List<BarPlacement> BarLayout(float scale, int count)
        {
            EnsureIngotVisuals();
            var list = new List<BarPlacement>();
            count = Mathf.Max(0, count);
            float fit = FitScale();
            float k = scale * fit;
            float len = _ingotMaxLen * k, wid = _ingotMaxWid * k, hgt = _ingotMaxHgt * k;
            float gap = BarGap;
            const int cols = GridAcross;   // side-by-side across the bar width
            const int rows = GridAlong;    // end-to-end along the bar length
            float pitchC = wid + gap;
            float pitchR = len + gap;
            const int perLayer = GridAlong * GridAcross;
            int i = 0;
            for (int L = 0; list.Count < count && L < 10000; L++)
            {
                bool cross = (L & 1) == 1;
                float y = DeckTop + L * hgt;
                if (L >= FullLayersBelow && L < FullLayersBelow + HollowLayers)
                {
                    HollowLayer(list, count, L, y, len, wid, gap, ref i);
                    continue;
                }
                for (int n = 0; n < perLayer && list.Count < count; n++, i++)
                {
                    int row = n / cols;
                    int j = n % cols;
                    float across = (j - (cols - 1) * 0.5f) * pitchC;
                    float along = (row - (rows - 1) * 0.5f) * pitchR;
                    Vector3 pos;
                    float yaw;
                    if (!cross) { pos = new Vector3(across, y, along); yaw = 90f; }
                    else { pos = new Vector3(along, y, across); yaw = 0f; }
                    pos += new Vector3(0.003f * k * Jit(i, 1), 0f, 0.003f * k * Jit(i, 2));
                    yaw += 1.2f * Jit(i, 3);
                    list.Add(new BarPlacement { Pos = pos, Rot = Quaternion.Euler(0f, yaw, 0f) });
                }
            }
            return list;
        }

        /// <summary>
        /// 0.0.27: 6-bar hollow border. Outer half-spans match the 2 x 4 block: X half = len + gap/2 (2 bars end-to-end),
        /// Z half = (4 * wid + 3 * gap) / 2. The two end bars along Z sit in the middle band, between the inner faces
        /// of the front/back bars, so nothing overlaps. No jitter, so the border stays flush.
        /// </summary>
        private static void HollowLayer(List<BarPlacement> list, int count, int layer, float y, float len, float wid, float gap, ref int i)
        {
            float halfX = len + gap * 0.5f;                       // outer edge along X
            float halfZ = (GridAcross * wid + (GridAcross - 1) * gap) * 0.5f; // outer edge along Z
            float pair = (len + gap) * 0.5f;                      // centres of the two end-to-end bars
            float edgeZ = halfZ - wid * 0.5f;                     // front/back bar centres
            float sideX = halfX - wid * 0.5f;                     // left/right bar centres
            // x, z, yaw (yaw 0 = length along X, yaw 90 = length along Z)
            var slots = new[]
            {
                new Vector3(-pair, -edgeZ, 0f),
                new Vector3(pair, -edgeZ, 0f),
                new Vector3(-pair, edgeZ, 0f),
                new Vector3(pair, edgeZ, 0f),
                new Vector3(-sideX, 0f, 90f),
                new Vector3(sideX, 0f, 90f),
            };
            bool rot = layer == FullLayersBelow + 1;   // layer 7: rotate the border 90 degrees around Y
            for (int n = 0; n < slots.Length && list.Count < count; n++, i++)
            {
                float x = slots[n].x, z = slots[n].y, yaw = slots[n].z;
                if (rot) { float nx = z, nz = -x; x = nx; z = nz; yaw += 90f; }
                list.Add(new BarPlacement { Pos = new Vector3(x, y, z), Rot = Quaternion.Euler(0f, yaw, 0f) });
            }
        }

        /// <summary>0.0.27: number of layers occupied by 'count' ingots (partial top layer counts).</summary>
        internal static int LayersFor(int count)
        {
            if (count <= 0) return 0;
            int fullBelow = FullLayersBelow * PerLayer;
            if (count <= fullBelow) return (count + PerLayer - 1) / PerLayer;
            if (count <= FullStackCount)
                return FullLayersBelow + (count - fullBelow + PerHollowLayer - 1) / PerHollowLayer;
            int extra = count - FullStackCount;
            return FullLayersBelow + HollowLayers + (extra + PerLayer - 1) / PerLayer;
        }

        /// <summary>0.0.27: scaled ingot layer pitch (bar height x fit scale x Visual Item Scale).</summary>
        internal static float LayerPitch(float scale)
        {
            EnsureIngotVisuals();
            return _ingotMaxHgt * scale * FitScale();
        }

        /// <summary>0.0.27: y of the top of a stack of 'count' ingots.</summary>
        internal static float StackTop(int count, float scale) => DeckTop + LayersFor(count) * LayerPitch(scale);

        /// <summary>0.0.27: ingots the pallet holds when every slot is a full ingot stack.</summary>
        internal static int Capacity(Container container, Inventory inv)
        {
            int w = inv != null ? inv.GetWidth() : (container != null ? container.m_width : 2);
            int h = inv != null ? inv.GetHeight() : (container != null ? container.m_height : 1);
            int stack = 30;
            try
            {
                if (inv != null)
                    foreach (var it in inv.GetAllItems())
                        if (it?.m_shared != null && it.m_shared.m_maxStackSize > 0) { stack = it.m_shared.m_maxStackSize; break; }
            }
            catch (Exception) { }
            return Mathf.Max(1, w * h * stack);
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
        /// One entry per stored bar (inventory order, slot order). 0.0.23: no cap, so the drawn count equals the stored count.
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
                for (int k = 0; k < s; k++) metals.Add(m);
            }
            return metals;
        }

        /// <summary>Shows one bar per entry in 'metals' (null/empty = empty pallet), using the 1:1 vanilla dropped ingot mesh when available.</summary>
        internal static void SetBars(Transform bars, List<string> metals, float scale)
        {
            if (bars == null) return;
            EnsureIngotVisuals();
            int count = metals == null ? 0 : metals.Count;
            var layout = BarLayout(scale, count);
            float drawScale = scale * FitScale();   // 0.0.26: uniform shrink so 2 x 4 layers fit the deck as a square block
            EnsureBarSlots(bars, count);
            for (int c = 0; c < bars.childCount; c++)
            {
                var ch = bars.GetChild(c);
                if (!ch.name.StartsWith("sb_ingot_", StringComparison.Ordinal)) continue;
                int idx;
                if (!ch.name.StartsWith(BarSlotPrefix, StringComparison.Ordinal)) continue;
                if (!int.TryParse(ch.name.Substring(BarSlotPrefix.Length), out idx)) continue;
                bool on = idx < count && idx < layout.Count;
                if (ch.gameObject.activeSelf != on) ch.gameObject.SetActive(on);
                if (!on) continue;
                ch.localPosition = layout[idx].Pos;
                ch.localRotation = layout[idx].Rot;
                string key = metals[idx] ?? "Iron";
                var vis = FindIngotVisual(key);
                bool vanilla = vis != null && vis.Template != null;
                if (vanilla) EnsureIngotChild(ch, vis, drawScale);
                for (int k = 0; k < ch.childCount; k++)
                {
                    var sub = ch.GetChild(k);
                    if (!sub.name.StartsWith(IngotVisPrefix, StringComparison.Ordinal)) continue;
                    bool want = vanilla && sub.name == IngotVisPrefix + vis.Name;
                    if (sub.gameObject.activeSelf != want) sub.gameObject.SetActive(want);
                }
                var mr = ch.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = !vanilla;
                ch.localScale = vanilla ? Vector3.one : new Vector3(drawScale, drawScale, drawScale);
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
            // Layer 1 (bottom): 3 flat boards along X (perpendicular to the runners), flush at front/center/back (y = 0.00..0.04).
            float[] bz = { -HalfD + BottomBoardWidth * 0.5f, 0f, HalfD - BottomBoardWidth * 0.5f };
            float botCy = BottomBoardTop * 0.5f;
            foreach (float z in bz)
                AddBeam(mb, 0, new Vector3(-HalfW, botCy, z), new Vector3(HalfW, botCy, z), BottomBoardWidth, BottomBoardTop, Vector3.forward, 0.16f);

            // Layer 2 (middle): 3 tall stringer runners along Z (y = 0.04..0.20, height 0.16 m).
            float runnerH = (RunnerTop - BottomBoardTop) + 0.002f;
            float runnerCy = (BottomBoardTop + RunnerTop) * 0.5f;
            float[] rx = { -0.42f, 0f, 0.42f };
            foreach (float x in rx)
                AddBeam(mb, 0, new Vector3(x, runnerCy, -HalfD + 0.01f), new Vector3(x, runnerCy, HalfD - 0.01f), RunnerWidth, runnerH, Vector3.right, 0.16f);

            // Layer 3 (top): 8 chamfered deck planks along X (y = 0.20..0.26, height 0.06 m).
            const int planks = 8;
            float gap = 0.007f;
            float plankD = (HalfD * 2f - gap * (planks - 1)) / planks;
            float plankH = DeckTop - RunnerTop;
            float cy = RunnerTop + plankH * 0.5f;
            for (int k = 0; k < planks; k++)
            {
                float z = -HalfD + plankD * 0.5f + k * (plankD + gap);
                float wob = 0.0015f * Jit(k, 9);
                AddBeam(mb, 0, new Vector3(-HalfW, cy, z + wob), new Vector3(HalfW, cy, z - wob), plankD, plankH, Vector3.forward, 0.22f);
                foreach (float x in rx)
                {
                    bool ironNail = (k == 0 || k == planks - 1) && Mathf.Abs(x) > 0.1f || k == 2 && Mathf.Abs(x) < 0.1f;
                    AddPeg(mb, ironNail ? 1 : 0, x, z, DeckTop - 0.002f, DeckTop + (ironNail ? 0.0015f : 0.001f), ironNail ? 0.006f : 0.005f);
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

        private static void SetIf2D(Material m, string slot, Texture tex) => MaterialUtil.SetIf2D(m, slot, tex);

        private static Material NewPieceMaterial(Material src, string name) => MaterialUtil.NewPieceMaterial(src, name);

        private static void FinishOpaque(Material m) => MaterialUtil.FinishOpaque(m);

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
        // 0.0.25: largest measured vanilla ingot, used to size the layer fit scale (0.0.26: 2 x 4).
        private static float _ingotMaxLen = BarLen, _ingotMaxWid = BarWid, _ingotMaxHgt = BarHgt;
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
                _ingotMaxLen = lens[lens.Count - 1];
                _ingotMaxWid = wids[wids.Count - 1];
                _ingotMaxHgt = hgts[hgts.Count - 1];
                _ingotsReady = true;
                Plugin.Log?.LogInfo($"Ingot Pallet: 1:1 vanilla ingot visuals (length x height x width):{report}; layout size {_ingotLen:0.###} x {_ingotHgt:0.###} x {_ingotWid:0.###}; largest {_ingotMaxLen:0.###} x {_ingotMaxHgt:0.###} x {_ingotMaxWid:0.###}; 2x4 fit scale {FitScale():0.###}; pallet {HalfW * 2f:0.##} x {HalfD * 2f:0.##} m, deck top {DeckTop:0.###} m.");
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
                if (_ghost) { IngotPallet.SetBars(_bars, null, 1f); IngotPallet.SetStackTop(transform, false, 60, 1f); return; }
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
            int visible = show ? Mathf.Max(0, total) : 0;
            if (metals.Count > visible) metals.RemoveRange(visible, metals.Count - visible);
            int capacity = IngotPallet.Capacity(_container, _inventory);
            bool full = total >= capacity;
            string sig = visible + "|" + total + "|" + capacity + "|" + scale.ToString("0.###") + "|" + (IngotPallet.IngotsReady ? "v" : "p") + "|" + string.Join(",", metals);
            if (sig == _signature) return;
            _signature = sig;
            IngotPallet.SetBars(_bars, metals, scale);
            // 0.0.27: stackable top only while full (independent of Show Items On Top, since it is invisible).
            IngotPallet.SetStackTop(transform, full, capacity, scale);
            WearGuard.Sync(gameObject);
        }
    }
}
