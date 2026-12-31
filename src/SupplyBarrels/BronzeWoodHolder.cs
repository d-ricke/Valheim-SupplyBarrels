using System;
using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>One material tier of the wood holder: same cradle geometry, its own frame material, station, recipe and grid.</summary>
    internal sealed class WoodHolderTier
    {
        public string Prefab;
        public string DisplayName;
        public string Style;        // wood, copper, bronze, iron, blackmetal, blackmarble, crystal
        public string FrameWord;    // used in the piece description
        public int Columns;
        public int Rows;
        public string Station;      // Jotunn CraftingStations value
        public string StationPrefab;
        public string Costs;        // config Crafting Costs default
        public string CostItem;
        public int CostAmount;
    }

    /// <summary>
    /// Wood Holders, 7 material tiers (sb_wood_holder_wood/copper/bronze/iron/blackmetal/blackmarble/crystal): the same
    /// procedurally modelled hearthside firewood cradle (two flared U-shaped side cradles on splayed feet, two lower
    /// crossbars, upper tie rails, a riveted centre strap and side X-braces), each built on a stripped piece_chest_wood
    /// clone so it keeps Piece, WearNTear, ZNetView and Container. Every tier stores the six Valheim wood types and shows
    /// a full pile of chunky faceted logs across the cradle, bottom row first, in proportion to how full that tier's container is. Visible logs
    /// are tinted by the wood types stored. Comfort is 0.
    /// </summary>
    internal static class BronzeWoodHolder
    {
        public const string Prefab = "sb_wood_holder_bronze";
        public const string DisplayName = "Bronze Wood Holder";
        public const string DefaultAllowed =
            "Wood,FineWood,RoundLog,ElderBark,YggdrasilWood,Blackwood";

        public static readonly List<WoodHolderTier> Tiers = new List<WoodHolderTier>
        {
            new WoodHolderTier { Prefab = "sb_wood_holder_wood",        DisplayName = "Wood Holder",              Style = "wood",        FrameWord = "weathered timber",          Columns = 2, Rows = 2, Station = CraftingStations.Workbench,   StationPrefab = "piece_workbench",   Costs = "Wood:8:True",        CostItem = "Wood",        CostAmount = 8 },
            new WoodHolderTier { Prefab = "sb_wood_holder_copper",      DisplayName = "Copper Wood Holder",       Style = "copper",      FrameWord = "hammered copper",           Columns = 4, Rows = 2, Station = CraftingStations.Forge,       StationPrefab = "forge",             Costs = "Copper:4:True",      CostItem = "Copper",      CostAmount = 4 },
            new WoodHolderTier { Prefab = "sb_wood_holder_bronze",      DisplayName = "Bronze Wood Holder",       Style = "bronze",      FrameWord = "hand-forged bronze",        Columns = 4, Rows = 4, Station = CraftingStations.Forge,       StationPrefab = "forge",             Costs = "Bronze:4:True",      CostItem = "Bronze",      CostAmount = 4 },
            new WoodHolderTier { Prefab = "sb_wood_holder_iron",        DisplayName = "Iron Wood Holder",         Style = "iron",        FrameWord = "dark forged iron",          Columns = 6, Rows = 5, Station = CraftingStations.Forge,       StationPrefab = "forge",             Costs = "Iron:4:True",        CostItem = "Iron",        CostAmount = 4 },
            new WoodHolderTier { Prefab = "sb_wood_holder_blackmetal",  DisplayName = "Black Metal Wood Holder",  Style = "blackmetal",  FrameWord = "black metal",               Columns = 6, Rows = 6, Station = CraftingStations.Forge,       StationPrefab = "forge",             Costs = "BlackMetal:4:True",  CostItem = "BlackMetal",  CostAmount = 4 },
            new WoodHolderTier { Prefab = "sb_wood_holder_blackmarble", DisplayName = "Black Marble Wood Holder", Style = "blackmarble", FrameWord = "carved black marble",       Columns = 7, Rows = 6, Station = CraftingStations.Stonecutter, StationPrefab = "piece_stonecutter", Costs = "BlackMarble:6:True", CostItem = "BlackMarble", CostAmount = 6 },
            new WoodHolderTier { Prefab = "sb_wood_holder_crystal",     DisplayName = "Crystal Wood Holder",      Style = "crystal",     FrameWord = "faceted pale-blue crystal", Columns = 8, Rows = 6, Station = CraftingStations.Stonecutter, StationPrefab = "piece_stonecutter", Costs = "Crystal:6:True",     CostItem = "Crystal",     CostAmount = 6 },
        };

        public static WoodHolderTier TierOf(string prefab)
        {
            foreach (var t in Tiers) if (t.Prefab == prefab) return t;
            return null;
        }

        public static WoodHolderTier TierOf(BarrelRuntime rt) => rt?.Def != null ? TierOf(rt.Def.Prefab) : null;

        private static string DescriptionOf(WoodHolderTier t) =>
            $"A {t.FrameWord} hearthside firewood cradle. Stores wood ({t.Columns}x{t.Rows}, {t.Columns * t.Rows} stacks) and shows stacked logs as it fills.";

        public const string FrameName = "sb_bronze_frame";
        public const string LogsName = "sb_wood_logs";
        public const string ColliderName = "sb_bronze_colliders";

        // Footprint (root space, metres): ~0.95 wide (X, incl. splayed feet) x ~0.50 deep (Z) x ~0.85 tall (Y).
        public const float HalfWidth = 0.475f;
        public const float HalfDepth = 0.25f;
        public const float TopY = 0.85f;

        public const int LogCount = 24;
        public const int IconLogs = 12;          // half-full stack in the Hammer build-menu icon
        private const int LogSides = 8;

        // Layout of the log bed (log axes run along X, between the two side cradles).
        private const float CradleX = 0.405f;    // side cradle centre planes
        private const float BarT = 0.05f;        // forged bar thickness
        private const float LogRadius = 0.050f;
        private const float LogHalfLen = 0.385f; // log ends sit just outside the side cradles, like stacked firewood
        private const float RowPitchZ = 0.096f;
        private const float RowPitchY = 0.086f;
        private static readonly int[] RowCounts = { 5, 4, 5, 4, 5, 1 }; // bottom row first; sums to 24

        public static List<BarrelDef> MakeDefs()
        {
            var list = new List<BarrelDef>();
            foreach (var t in Tiers)
                list.Add(new BarrelDef
                {
                    Prefab = t.Prefab,
                    DisplayName = t.DisplayName,
                    Item = DefaultAllowed,
                    ItemAmount = 0,
                    Kind = PieceKind.WoodHolder,
                    DefaultCosts = t.Costs,
                    DefaultColumns = t.Columns,
                    DefaultRows = t.Rows,
                });
            return list;
        }

        public static bool IsHolder(BarrelRuntime rt) => TierOf(rt) != null;

        // ------------------------------------------------------------------ registration

        private static GameObject FindPrefabAsset(string name) => PrefabUtil.FindPrefabAsset(name, true, true);

        public static bool Register(BarrelRuntime rt, bool inMainScene)
        {
            var tier = TierOf(rt);
            if (tier == null) return false;
            string Prefab = tier.Prefab;
            string DisplayName = tier.DisplayName;
            string Description = DescriptionOf(tier);
            string baseName = "piece_chest_wood";
            GameObject basePrefab = FindPrefabAsset(baseName);
            if (basePrefab == null)
            {
                baseName = "piece_chest";
                basePrefab = FindPrefabAsset(baseName);
            }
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
            }

            try { BuildHolder(clone, container, tier); }
            catch (Exception e) { Plugin.Log?.LogError($"{DisplayName}: modelling failed: {e}"); }

            // Hammer icon: this tier's cradle with a half-full stack of logs, so it reads as a firewood holder.
            Sprite icon = null;
            try
            {
                SetLogCount(clone.transform.Find(LogsName), IconLogs, null, null, true);
                icon = BarrelIcons.Render(clone, DisplayName);
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: icon render failed: {e.Message}"); }
            finally { SetLogCount(clone.transform.Find(LogsName), 0, null); }
            if (icon == null && piece != null) icon = piece.m_icon;
            if (icon != null && piece != null) piece.m_icon = icon;

            if (clone.GetComponent<BronzeWoodHolderDisplay>() == null) clone.AddComponent<BronzeWoodHolderDisplay>();

            var cfg = new PieceConfig
            {
                Name = DisplayName,
                Description = Description,
                PieceTable = PieceTables.Hammer,
                Category = Plugin.CategoryOf(rt.Def),
                Icon = icon,
                Enabled = rt.Enabled.Value,
                CraftingStation = tier.Station,
            };
            cfg.AddRequirement(tier.CostItem, tier.CostAmount, true);

            if (!PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg)))
            {
                Plugin.Log?.LogError($"Jotunn refused to add piece {Prefab}.");
                return false;
            }
            rt.PrefabObject = clone;
            Plugin.ApplyPieceSettingsSafe(rt);
            // Keep this tier's station even if the cloned chest carried another one.
            var station = FindStation(tier.StationPrefab);
            var built = clone.GetComponent<Piece>();
            if (built != null && station != null) built.m_craftingStation = station;
            if (built != null) built.m_comfort = 0;

            if (inMainScene)
            {
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.CategoryOf(rt.Def)); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Late PieceTable registration note for {Prefab}: {e.Message}"); }
            }
            Plugin.Log?.LogInfo($"{DisplayName} registered (base: {baseName}, {container.m_width}x{container.m_height}, station {tier.StationPrefab}, cost {tier.Costs}, icon {(icon != null ? "rendered" : "missing")}).");
            return true;
        }

        private static CraftingStation FindStation(string prefabName) => PrefabUtil.FindStation(prefabName);

        // ------------------------------------------------------------------ prefab build

        private static void BuildHolder(GameObject clone, Container container, WoodHolderTier tier)
        {
            string DisplayName = tier.DisplayName;
            var root = clone.transform;

            // Source material / layer: prefer a Custom/Piece material (never Valheim/Snow Mesh), and the layer/tag of
            // an original non-trigger collider, like the Stone Round Table.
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

            // Strip the wooden chest: hide every original renderer (forceRenderingOff, which WearNTear/LODGroup cannot
            // undo; GameObjects are kept because WearNTear references its new/worn/broken states), disable LODGroups
            // and original colliders, stop lid open/close swapping, and drop lid animation.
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
            container.m_open = null;
            container.m_closed = null;
            // Lid animation: disable Animation/Animator without referencing UnityEngine.AnimationModule.
            foreach (var bh in clone.GetComponentsInChildren<Behaviour>(true))
            {
                if (bh == null) continue;
                string tn = bh.GetType().Name;
                if (tn == "Animation" || tn == "Animator") bh.enabled = false;
            }

            var bronze = MakeFrameMaterial(src, tier);
            var bark = MakeWoodMaterial(src, GetBarkTexture(), GetBarkNormal(), "sb_log_bark", 0.12f);
            var end = MakeWoodMaterial(src, GetEndTexture(), GetEndNormal(), "sb_log_endgrain", 0.18f);

            // Frame
            var frameMesh = BuildFrameMesh();
            _frameMesh = frameMesh;
            _baseFrameMesh = frameMesh;
            var frame = new GameObject(FrameName);
            frame.transform.SetParent(root, false);
            frame.layer = layer;
            frame.AddComponent<MeshFilter>().sharedMesh = frameMesh;
            frame.AddComponent<MeshRenderer>().sharedMaterial = bronze;
            try { frame.tag = tag; } catch (Exception) { }

            // Colliders sized to the rack, on the piece layer.
            var cols = new GameObject(ColliderName);
            cols.transform.SetParent(root, false);
            cols.layer = layer;
            try { cols.tag = tag; } catch (Exception) { }
            AddBox(cols, new Vector3(0f, 0.40f, 0f), new Vector3(0.86f, 0.80f, 0.46f));                  // log bed / body
            AddBox(cols, new Vector3(-CradleX, 0.42f, 0f), new Vector3(0.07f, 0.84f, 0.50f));             // left cradle
            AddBox(cols, new Vector3(CradleX, 0.42f, 0f), new Vector3(0.07f, 0.84f, 0.50f));              // right cradle
            var parts = new HolderParts { Root = clone, Frame = frame.GetComponent<MeshFilter>(), Layer = layer, Bark = bark, End = end };
            foreach (var bc in cols.GetComponents<BoxCollider>())
            {
                parts.Cols.Add(bc);
                parts.ColCenters.Add(bc.center);
                parts.ColSizes.Add(bc.size);
            }

            // Logs (all hidden on the prefab: the placement ghost shows an empty cradle).
            var logs = new GameObject(LogsName);
            logs.transform.SetParent(root, false);
            logs.layer = layer;
            parts.Logs = logs.transform;
            _holders.Add(parts);
            var layout = LogLayout();
            int slotCount = Mathf.Max(layout.Count, Mathf.Max(LogCount, MaxSlots));
            for (int i = 0; i < slotCount; i++)
            {
                var L = layout[i % layout.Count];
                var mesh = BuildLogMesh(L.HalfLen, L.Radius, L.Seed);
                _logMeshes.Add(mesh);
                var go = new GameObject("sb_log_" + i.ToString("00"));
                go.layer = layer;
                go.transform.SetParent(logs.transform, false);
                go.transform.localPosition = L.Pos;
                go.transform.localRotation = L.Rot;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { bark, end };
                go.SetActive(false);
            }
            try { EnsureWoodVisuals(); ApplyHolderScale(true); }
            catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: 1:1 wood sizing failed: {e.Message}"); }

            try
            {
                var wnt = clone.GetComponent<WearNTear>();
                if (wnt != null)
                {
                    bool timber = tier.Style == "wood";
                    bool stone = tier.Style == "blackmarble" || tier.Style == "crystal";
                    wnt.m_materialType = timber ? WearNTear.MaterialType.Wood : stone ? WearNTear.MaterialType.Stone : WearNTear.MaterialType.Iron;
                    wnt.m_burnable = timber;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"{DisplayName}: could not set wear type: {e.Message}"); }

            Plugin.Log?.LogInfo($"{DisplayName}: hid {hidden} chest renderers, disabled {disabledCols} chest colliders; " +
                                $"frame {frameMesh.vertexCount} verts, {layout.Count} logs; layer {layer}({LayerMask.LayerToName(layer)}); " +
                                $"frame material {(bronze != null ? bronze.name : "none")}/{(bronze != null && bronze.shader != null ? bronze.shader.name : "none")}.");
        }

        private static void AddBox(GameObject parent, Vector3 center, Vector3 size)
        {
            var bc = parent.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
            bc.isTrigger = false;
        }

        private static Mesh _frameMesh;
        private static readonly List<Mesh> _logMeshes = new List<Mesh>();

        // ------------------------------------------------------------------ log layout

        internal struct LogPlacement
        {
            public Vector3 Pos;
            public Quaternion Rot;
            public float HalfLen;
            public float Radius;
            public int Seed;
        }

        private static float Jit(int i, int k)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + k * 668265263 + 9176);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f * 2f - 1f; // -1..1
            }
        }

        /// <summary>
        /// 0.0.21: compact grid of vanilla-size logs, bottom layer first. Layers x depth are chosen from the measured
        /// wood size (see PlanStack); logs are packed at PackFactor of their tight size so neighbours touch, the bottom
        /// layer rests on the lower crossbars, and each log is bottom-aligned to its layer (see ApplyLayout).
        /// </summary>
        internal static List<LogPlacement> LogLayout()
        {
            var list = new List<LogPlacement>();
            PlanStack();
            float mul = _woodReady ? VisualMul() : 1f;
            float pitchZ = _pitchZ;
            float pitchY = _pitchY;
            int i = 0;
            for (int layer = 0; layer < _nestLayers; layer++)
            {
                float y = _bedTop + _nestH * 0.5f * mul + layer * pitchY;
                for (int j = 0; j < _nestDepth; j++, i++)
                {
                    float z = (j - (_nestDepth - 1) * 0.5f) * pitchZ;
                    var p = new LogPlacement
                    {
                        HalfLen = (_woodReady ? _refLenUse * 0.5f * mul : LogHalfLen),
                        Radius = (_woodReady ? _packH * 0.5f * mul : LogRadius),
                        Seed = i,
                    };
                    // 0.0.23: semi-random, densely hand-stacked look. Deterministic per slot (slot index + layer + depth),
                    // so the pile is identical on every refresh and every client.
                    int seed = i * 31 + layer * 7 + j * 13;
                    // End-for-end 180 degree yaw flips, alternating along the stack with some random swaps, so the
                    // curled ends face opposite ways and nest instead of all curving the same way.
                    bool flip = ((i + layer) & 1) == 1;
                    if (Jit(seed, 12) > 0.55f) flip = !flip;
                    // Horizontal end stagger: 3-6% of the log length either way.
                    float stag = (0.03f + 0.03f * (Jit(seed, 3) * 0.5f + 0.5f)) * (Jit(seed, 4) < 0f ? -1f : 1f);
                    float x = stag * 2f * p.HalfLen;
                    // Small depth nesting offset, kept inside the side posts.
                    float zOff = 0.06f * pitchZ * Jit(seed, 5);
                    // Upper layers settle slightly into the gaps below; the bottom layer stays on the bed.
                    float yOff = layer == 0 ? 0f : -0.05f * pitchY * (0.5f + 0.5f * Jit(seed, 9));
                    p.Pos = new Vector3(x, y + yOff, z + zOff);
                    float yaw = (flip ? 180f : 0f) + YawJitDeg * Jit(seed, 6);   // +/-3 degrees yaw
                    float pitch = 1.5f * Jit(seed, 7);                     // +/-1.5 degrees pitch
                    float roll = _woodReady ? 8f * Jit(seed, 8)            // +/-8 degrees roll around the flat-up pose
                                            : 22.5f * (Jit(i, 8) * 0.5f + 0.5f) + 11f * i;
                    // 0.0.26: the bottom layer lies flat on the bed rails (no roll/pitch), so no corner dips into them.
                    if (layer == 0) { pitch = 0f; roll = 0f; }
                    p.Rot = Quaternion.Euler(roll, yaw, pitch);
                    list.Add(p);
                }
            }
            return list;
        }

        // ------------------------------------------------------------------ mesh building

        private sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T0 = new List<int>();
            public readonly List<int> T1 = new List<int>();

            public int Add(Vector3 p, Vector3 n, Vector2 uv) { V.Add(p); N.Add(n.normalized); UV.Add(uv); return V.Count - 1; }

            public void Tri(List<int> t, int a, int b, int c, Vector3 want)
            {
                Vector3 fn = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (Vector3.Dot(fn, want) < 0f) { int s = b; b = c; c = s; }
                t.Add(a); t.Add(b); t.Add(c);
            }

            public void Quad(List<int> t, int a, int b, int c, int d, Vector3 want)
            {
                Tri(t, a, b, c, want);
                Tri(t, a, c, d, want);
            }

            public Mesh Build(string name, bool two)
            {
                var m = new Mesh { name = name };
                m.SetVertices(V);
                m.SetNormals(N);
                m.SetUVs(0, UV);
                var cols = new Color[V.Count];
                for (int k = 0; k < cols.Length; k++) cols[k] = Color.white;
                m.colors = cols;
                if (two)
                {
                    m.subMeshCount = 2;
                    m.SetTriangles(T0, 0);
                    m.SetTriangles(T1, 1);
                }
                else m.SetTriangles(T0, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        private const float UvScale = 1.6f;

        /// <summary>Oriented box from a to b; uAxisHint sets the cross-section orientation.</summary>
        private static void AddBeam(MB mb, Vector3 a, Vector3 b, float w, float h, Vector3 uAxisHint, float extend = 0f)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-10f) return;
            d.Normalize();
            Vector3 u = uAxisHint - d * Vector3.Dot(uAxisHint, d);
            if (u.sqrMagnitude < 1e-8f) u = Vector3.Cross(d, Vector3.up);
            if (u.sqrMagnitude < 1e-8f) u = Vector3.Cross(d, Vector3.right);
            u.Normalize();
            Vector3 v = Vector3.Cross(d, u).normalized;
            Vector3 a2 = a - d * extend, b2 = b + d * extend;
            float hw = w * 0.5f, hh = h * 0.5f;
            Vector3[] c = new Vector3[8];
            // 0..3 at a2, 4..7 at b2; order (-u-v),(+u-v),(+u+v),(-u+v)
            Vector3[] off = { -u * hw - v * hh, u * hw - v * hh, u * hw + v * hh, -u * hw + v * hh };
            for (int k = 0; k < 4; k++) { c[k] = a2 + off[k]; c[k + 4] = b2 + off[k]; }
            Vector3[] nrm = { -v, u, v, -u };
            for (int k = 0; k < 4; k++)
            {
                int k2 = (k + 1) % 4;
                Vector3 n = nrm[k];
                int i0 = mb.Add(c[k], n, UVProj(c[k], n));
                int i1 = mb.Add(c[k2], n, UVProj(c[k2], n));
                int i2 = mb.Add(c[k2 + 4], n, UVProj(c[k2 + 4], n));
                int i3 = mb.Add(c[k + 4], n, UVProj(c[k + 4], n));
                mb.Quad(mb.T0, i0, i1, i2, i3, n);
            }
            // caps
            for (int e = 0; e < 2; e++)
            {
                Vector3 n = e == 0 ? -d : d;
                int o = e * 4;
                int i0 = mb.Add(c[o], n, UVProj(c[o], n));
                int i1 = mb.Add(c[o + 1], n, UVProj(c[o + 1], n));
                int i2 = mb.Add(c[o + 2], n, UVProj(c[o + 2], n));
                int i3 = mb.Add(c[o + 3], n, UVProj(c[o + 3], n));
                mb.Quad(mb.T0, i0, i1, i2, i3, n);
            }
        }

        private static Vector2 UVProj(Vector3 p, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az) return new Vector2(p.z, p.y) * UvScale;
            if (ay >= az) return new Vector2(p.x, p.z) * UvScale;
            return new Vector2(p.x, p.y) * UvScale;
        }

        private static void Polyline(MB mb, float x, Vector2[] pts, float w, float h, bool closeLoop = false)
        {
            for (int k = 0; k + 1 < pts.Length; k++)
                AddBeam(mb, new Vector3(x, pts[k].y, pts[k].x), new Vector3(x, pts[k + 1].y, pts[k + 1].x), w, h, Vector3.right, BarT * 0.45f);
            if (closeLoop && pts.Length > 2)
                AddBeam(mb, new Vector3(x, pts[pts.Length - 1].y, pts[pts.Length - 1].x), new Vector3(x, pts[0].y, pts[0].x), w, h, Vector3.right, BarT * 0.45f);
        }

        private static void AddRivet(MB mb, Vector3 center, Vector3 axis, float size)
        {
            AddBeam(mb, center - axis * size * 0.35f, center + axis * size * 0.35f, size, size, Vector3.up);
        }

        private static Mesh BuildFrameMesh()
        {
            PlanStack();
            return BuildCompactFrame(_woodReady ? VisualMul() : 1f);
        }

        /// <summary>
        /// 0.0.26 cradle. Two U-shaped side cradles with straight vertical posts, outward-flared finials, splayed feet,
        /// two lower crossbars (along X) under the bed, and front-to-back (Z) base cross-beams under each cradle and
        /// at the centre. The old side X-braces and upper tie rails (along X) are gone. Fixed architectural thickness
        /// (BarT = 0.05 m) and with the side cradles at the 20% / 80% marks of the log length, so the logs overhang
        /// the rack by ~20% of their length on each side. Crossbars and tie rails span only between the two cradles.
        /// </summary>
        private static Mesh BuildCompactFrame(float mul)
        {
            var mb = new MB();
            float L = (_woodReady ? _refLenUse : OldLogLen) * mul;
            float cx = SupportFrac * L;                       // cradle centre plane: 0.30 L from centre = 20% / 80%
            float logHalf = 0.5f * L;
            float zPost = _zPost;                             // 0.0.26: vertical posts, set from the log clearance
            float zOut = zPost + 0.03f;
            float railY = _bedTop - BarT * 0.5f;              // bottom rail centre
            float stackTop = _pileTop;
            float top = Mathf.Max(stackTop + 0.10f, (railY + 0.55f) * CradleGrow);
            _frameTop = top;
            _frameHalfD = zOut + BarT * 0.5f;
            _supportX = cx;
            _postInnerZ = zPost - PostHalfZ;

            // 0.0.26: U cradle with straight vertical posts. The finials flare outward only, so nothing curls
            // inward over the pile, and the posts' inner faces stay at one Z from the bed to the top.
            Vector2[] cradle =
            {
                new Vector2(-zOut,  top),              // flared finial (back), outward only
                new Vector2(-zPost, top - 0.12f),
                new Vector2(-zPost, railY),            // vertical back post
                new Vector2( zPost, railY),            // bottom rail
                new Vector2( zPost, top - 0.12f),      // vertical front post
                new Vector2( zOut,  top),              // flared finial (front), outward only
            };
            float footX = Mathf.Min(cx + 0.05f, logHalf - 0.03f);
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * cx;
                Polyline(mb, x, cradle, BarT, BarT * 1.15f);

                // Four short splayed feet (two per side), touching y = 0, kept inside the log ends and below the bed.
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 topP = new Vector3(x, railY + 0.015f, sz * zPost * 0.62f);
                    Vector3 foot = new Vector3(sx * footX, 0.022f, sz * (zPost * 0.62f + 0.065f));
                    AddBeam(mb, topP, foot, BarT * 0.9f, BarT * 0.9f, Vector3.right, 0.004f);
                    AddBeam(mb, foot + Vector3.down * 0.012f, foot + Vector3.up * 0.012f, BarT * 1.25f, BarT * 1.25f, Vector3.right);
                }

                // 0.0.26: side X-braces removed (they ran diagonally across the cradle opening, through the logs).
                // Replaced by a front-to-back (Z) base cross-beam under each cradle, below the bottom rail.
                float zbY = railY - BarT * 0.5f - 0.020f;
                AddBeam(mb, new Vector3(x, zbY, -zPost), new Vector3(x, zbY, zPost), 0.036f, 0.036f, Vector3.up);
                foreach (float sz in new[] { -1f, 1f })
                    AddRivet(mb, new Vector3(x + sx * 0.020f, zbY, sz * zPost * 0.86f), Vector3.right, 0.022f);
            }

            // Two lower crossbars between the cradles (along X), carrying the log bed. Top = bed top.
            float zBar = Mathf.Min(_pileHalfD * 0.5f, zPost * 0.5f);
            foreach (float sz in new[] { -1f, 1f })
                AddBeam(mb, new Vector3(-cx, railY, sz * zBar), new Vector3(cx, railY, sz * zBar), BarT, BarT, Vector3.forward);
            // 0.0.26: upper tie rails (along X, near the finials) removed.

            // Decorative centre straps, kept below the bed top so they never enter the logs.
            foreach (float sz in new[] { -1f, 1f })
            {
                float z = sz * (zBar + BarT * 0.5f + 0.006f);
                AddBeam(mb, new Vector3(0f, 0.030f, z), new Vector3(0f, _bedTop - 0.006f, z), 0.075f, 0.012f, Vector3.right);
                AddRivet(mb, new Vector3(0f, 0.065f, z + sz * 0.008f), Vector3.forward, 0.024f);
            }
            // Centre front-to-back (Z) base cross-beam under the bed, post to post.
            float zcY = railY - BarT * 0.5f - 0.020f;
            AddBeam(mb, new Vector3(0f, zcY, -zPost), new Vector3(0f, zcY, zPost), 0.06f, 0.030f, Vector3.up);

            return mb.Build("sb_bronze_wood_holder_frame", false);
        }

        

        /// <summary>Chunky faceted log along X: octagonal bark sides (submesh 0) and cut end grain (submesh 1).</summary>
        private static Mesh BuildLogMesh(float halfLen, float radius, int seed)
        {
            var mb = new MB();
            float phase = Mathf.PI / LogSides + 0.2f * Jit(seed, 9);
            float[] rr = new float[LogSides];
            for (int k = 0; k < LogSides; k++) rr[k] = radius * (1f + 0.06f * Jit(seed, 10 + k));
            for (int k = 0; k < LogSides; k++)
            {
                int k2 = (k + 1) % LogSides;
                float a0 = phase + k * Mathf.PI * 2f / LogSides;
                float a1 = phase + k2 * Mathf.PI * 2f / LogSides;
                Vector3 p0a = new Vector3(-halfLen, Mathf.Sin(a0) * rr[k], Mathf.Cos(a0) * rr[k]);
                Vector3 p1a = new Vector3(-halfLen, Mathf.Sin(a1) * rr[k2], Mathf.Cos(a1) * rr[k2]);
                Vector3 p0b = p0a + Vector3.right * (2f * halfLen);
                Vector3 p1b = p1a + Vector3.right * (2f * halfLen);
                Vector3 n = Vector3.Cross(p1a - p0a, p0b - p0a);
                Vector3 mid = (p0a + p1a) * 0.5f; mid.x = 0f;
                if (Vector3.Dot(n, mid) < 0f) n = -n;
                float u0 = (float)k / LogSides * 2f, u1 = (float)(k + 1) / LogSides * 2f;
                int i0 = mb.Add(p0a, n, new Vector2(u0, 0f));
                int i1 = mb.Add(p1a, n, new Vector2(u1, 0f));
                int i2 = mb.Add(p1b, n, new Vector2(u1, 1.6f));
                int i3 = mb.Add(p0b, n, new Vector2(u0, 1.6f));
                mb.Quad(mb.T0, i0, i1, i2, i3, n);
            }
            for (int e = 0; e < 2; e++)
            {
                float x = e == 0 ? -halfLen : halfLen;
                Vector3 n = e == 0 ? Vector3.left : Vector3.right;
                int c = mb.Add(new Vector3(x, 0f, 0f), n, new Vector2(0.5f, 0.5f));
                int first = mb.V.Count;
                for (int k = 0; k < LogSides; k++)
                {
                    float a = phase + k * Mathf.PI * 2f / LogSides;
                    float y = Mathf.Sin(a) * rr[k], z = Mathf.Cos(a) * rr[k];
                    mb.Add(new Vector3(x, y, z), n, new Vector2(0.5f + 0.48f * z / radius, 0.5f + 0.48f * y / radius));
                }
                for (int k = 0; k < LogSides; k++)
                    mb.Tri(mb.T1, c, first + k, first + (k + 1) % LogSides, n);
            }
            return mb.Build("sb_wood_holder_log_" + seed, true);
        }

        // ------------------------------------------------------------------ display helpers

        /// <summary>Shows the first 'count' logs (bottom rows first); kinds[i] picks that log's vanilla wood visual.</summary>
        internal static void SetLogCount(Transform logs, int count, Color[] tints)
        {
            SetLogCount(logs, count, tints, null, false);
        }

        internal static void SetLogCount(Transform logs, int count, Color[] tints, string[] kinds, bool icon)
        {
            if (logs == null) return;
            if (!icon && !ShowLogs()) count = 0;
            EnsureWoodVisuals();
            PlanStack();
            if (icon) count = Mathf.Min(count, Mathf.Max(1, VisibleLogs() / 2 + _depth / 2));
            count = Mathf.Min(count, VisibleLogs());
            PartsOf(logs);
            ApplyHolderScale(false);
            float mul = VisualMul();
            for (int i = 0; i < logs.childCount; i++)
            {
                var c = logs.GetChild(i);
                bool on = i < count;
                if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
                if (!on) continue;
                string type = kinds != null && i < kinds.Length && kinds[i] != null ? kinds[i] : "Wood";
                bool vanilla = false;
                if (_woodReady && _woodVisuals.TryGetValue(type, out var wv) && wv.Template != null)
                {
                    EnsureSlotVisual(c, type, null, mul);
                    vanilla = c.Find(VisPrefix + type) != null;
                }
                for (int k = 0; k < c.childCount; k++)
                {
                    var ch = c.GetChild(k);
                    if (!ch.name.StartsWith(VisPrefix, StringComparison.Ordinal)) continue;
                    bool want = vanilla && ch.name == VisPrefix + type;
                    if (ch.gameObject.activeSelf != want) ch.gameObject.SetActive(want);
                }
                var mr = c.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                mr.enabled = !vanilla;
                if (vanilla) continue;
                Color barkTint = tints != null && i < tints.Length ? tints[i] : WoodTint(type);
                ApplyTint(mr, 0, barkTint);
                ApplyTint(mr, 1, Color.Lerp(barkTint, Color.white, 0.35f));
            }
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

        /// <summary>Bark albedo is near white with grey-brown grain, so the tint sets the wood colour.</summary>
        internal static Color WoodTint(string prefab)
        {
            switch (prefab)
            {
                case "FineWood": return new Color(0.86f, 0.76f, 0.58f);       // pale birch
                case "RoundLog": return new Color(0.50f, 0.31f, 0.20f);       // dark reddish-brown pine (Core Wood)
                case "ElderBark": return new Color(0.40f, 0.37f, 0.24f);      // mossy dark brown (Ancient Bark)
                case "YggdrasilWood": return new Color(0.76f, 0.74f, 0.66f);  // pale silvery-tan
                case "Blackwood": return new Color(0.27f, 0.24f, 0.22f);      // charred dark grey-brown
                default: return new Color(0.64f, 0.45f, 0.27f);               // warm brown (Wood)
            }
        }

        private static string CanonicalWood(ItemDrop.ItemData item)
        {
            string n = BarrelLookup.ItemPrefabName(item) ?? "";
            foreach (var w in new[] { "YggdrasilWood", "FineWood", "RoundLog", "ElderBark", "Blackwood" })
                if (n.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return w;
            return "Wood";
        }

        /// <summary>Computes visible log count and per-log tints from the container inventory.</summary>
        internal static int Compute(Inventory inv, out Color[] tints, out float ratio, out int total)
        {
            return Compute(inv, out tints, out ratio, out total, out _);
        }

        internal static int Compute(Inventory inv, out Color[] tints, out float ratio, out int total, out string[] kinds)
        {
            tints = null; kinds = null; ratio = 0f; total = 0;
            if (inv == null) return 0;
            int slots = Mathf.Max(1, inv.GetWidth() * inv.GetHeight());
            var items = inv.GetAllItems();
            var typeCount = new Dictionary<string, int>(StringComparer.Ordinal);
            var order = new List<string>();
            float capacity = 0f;
            int occupied = 0;
            foreach (var it in items)
            {
                if (it == null) continue;
                occupied++;
                total += Mathf.Max(0, it.m_stack);
                int ms = it.m_shared != null ? it.m_shared.m_maxStackSize : 50;
                capacity += ms > 0 ? ms : 50;
                string w = CanonicalWood(it);
                if (!typeCount.ContainsKey(w)) { typeCount[w] = 0; order.Add(w); }
                typeCount[w] += Mathf.Max(0, it.m_stack);
            }
            capacity += Mathf.Max(0, slots - occupied) * 50f;
            if (total <= 0 || capacity <= 0f) return 0;
            ratio = Mathf.Clamp01(total / capacity);
            int vis = VisibleLogs();
            int count = Mathf.Clamp(Mathf.CeilToInt(ratio * vis), 1, vis);

            // Proportional wood-type mix across the visible logs (largest remainder), spread evenly through the stack.
            var alloc = new int[order.Count];
            var rem = new float[order.Count];
            int used = 0;
            for (int k = 0; k < order.Count; k++)
            {
                float exact = count * (float)typeCount[order[k]] / total;
                alloc[k] = Mathf.FloorToInt(exact);
                rem[k] = exact - alloc[k];
                used += alloc[k];
            }
            while (used < count)
            {
                int best = 0;
                for (int k = 1; k < order.Count; k++) if (rem[k] > rem[best]) best = k;
                alloc[best]++; rem[best] = -1f; used++;
            }
            tints = new Color[count];
            kinds = new string[count];
            var left = (int[])alloc.Clone();
            var acc = new float[order.Count];
            for (int i = 0; i < count; i++)
            {
                int pick = -1; float bestScore = -1f;
                for (int k = 0; k < order.Count; k++)
                {
                    if (left[k] <= 0) continue;
                    acc[k] += alloc[k];
                    if (acc[k] > bestScore) { bestScore = acc[k]; pick = k; }
                }
                if (pick < 0) pick = 0;
                if (order.Count > 0) { left[pick]--; acc[pick] -= count; }
                string kind = order.Count > 0 ? order[pick] : "Wood";
                tints[i] = WoodTint(kind);
                kinds[i] = kind;
            }
            return count;
        }

        // ------------------------------------------------------------------ materials & textures

        private static bool Is2DShaderProperty(Material m, string slot)
        {
            try
            {
                var sh = m.shader;
                if (sh == null) return true;
                int n = sh.GetPropertyCount();
                for (int i = 0; i < n; i++)
                {
                    if (sh.GetPropertyName(i) != slot) continue;
                    if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture) return false;
                    return sh.GetPropertyTextureDimension(i) == UnityEngine.Rendering.TextureDimension.Tex2D;
                }
                return true;
            }
            catch (Exception) { return true; }
        }

        private static void SetIf2D(Material m, string slot, Texture tex)
        {
            if (!m.HasProperty(slot)) return;
            if (!Is2DShaderProperty(m, slot)) return;
            m.SetTexture(slot, tex);
            m.SetTextureScale(slot, Vector2.one);
            m.SetTextureOffset(slot, Vector2.zero);
        }

        private static void FinishOpaque(Material m)
        {
            foreach (var p in new[] { "_Cutoff", "_Moss", "_MossAmount", "_Wear", "_Snow", "_SnowAmount" })
                if (m.HasProperty(p)) m.SetFloat(p, 0f);
            foreach (var k in new[] { "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON", "_METALLICGLOSSMAP", "_SPECGLOSSMAP" }) m.DisableKeyword(k);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
        }

        private static Material BaseMaterial(Material src, string name)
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

        private static readonly Dictionary<string, Material> _frameMats = new Dictionary<string, Material>(StringComparer.Ordinal);

        /// <summary>Frame material for one tier, all on Custom/Piece (or the chest's own non-snow material).</summary>
        private static Material MakeFrameMaterial(Material src, WoodHolderTier tier)
        {
            if (_frameMats.TryGetValue(tier.Style, out var cached) && cached != null) return cached;
            var m = BaseMaterial(src, "sb_wood_holder_" + tier.Style + "_frame");
            GetFrameTextures(tier.Style, out var alb, out var nrm);
            SetIf2D(m, "_MainTex", alb);
            SetIf2D(m, "_BumpMap", nrm);
            foreach (var s in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex" }) SetIf2D(m, s, null);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            float metallic, gloss, bump = 0.6f;
            switch (tier.Style)
            {
                case "wood":        metallic = 0f;    gloss = 0.18f; bump = 0.7f; break;
                case "copper":      metallic = 0.60f; gloss = 0.45f; break;
                case "iron":        metallic = 0.55f; gloss = 0.30f; break;
                case "blackmetal":  metallic = 0.70f; gloss = 0.50f; break;
                case "blackmarble": metallic = 0.05f; gloss = 0.42f; bump = 0.35f; break;
                case "crystal":     metallic = 0.10f; gloss = 0.80f; bump = 0.8f; break;
                default:            metallic = 0.55f; gloss = 0.38f; break; // bronze
            }
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bump);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            // Crystal stays opaque (alpha 1) on Custom/Piece: no transparency/queue tricks, so it renders safely on DX11.
            FinishOpaque(m);
            _frameMats[tier.Style] = m;
            return m;
        }

        private static Material MakeWoodMaterial(Material src, Texture2D albedo, Texture2D normal, string name, float gloss)
        {
            var m = BaseMaterial(src, name);
            SetIf2D(m, "_MainTex", albedo);
            SetIf2D(m, "_BumpMap", normal);
            foreach (var s in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex" }) SetIf2D(m, s, null);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.7f);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            FinishOpaque(m);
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

        /// <summary>Height-derived tangent-space normal map encoded (nx, ny, nz, nx) for DXT5nm and RGB unpacking.</summary>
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
                    byte r = (byte)Mathf.RoundToInt((nv.x * 0.5f + 0.5f) * 255f);
                    byte g = (byte)Mathf.RoundToInt((nv.y * 0.5f + 0.5f) * 255f);
                    byte b = (byte)Mathf.RoundToInt((nv.z * 0.5f + 0.5f) * 255f);
                    o[y * n + x] = new Color32(r, g, b, r);
                }
            return o;
        }

        private static Texture2D _bark, _barkN, _end, _endN;
        private static readonly Dictionary<string, Texture2D> _frameAlbedo = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Texture2D> _frameNormal = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private static void GetFrameTextures(string style, out Texture2D albedo, out Texture2D normal)
        {
            if (!_frameAlbedo.TryGetValue(style, out albedo) || albedo == null)
            {
                BuildFramePixels(style, out var alb, out var nrm, out float nstr);
                albedo = MakeTex("sb_wood_holder_" + style, alb, false);
                normal = MakeTex("sb_wood_holder_" + style + "_normal", NormalFromHeight(nrm, nstr), true);
                _frameAlbedo[style] = albedo;
                _frameNormal[style] = normal;
            }
            normal = _frameNormal[style];
        }

        /// <summary>Tileable hammer dents on a jittered 8x8 grid; returns 0..1 (1 = deepest).</summary>
        private static float Dent(int x, int y, int seed)
        {
            int n = TexSize;
            const int cells = 8;
            float cell = (float)n / cells;
            float dent = 0f;
            for (int j = -1; j <= cells; j++)
                for (int i = -1; i <= cells; i++)
                {
                    int ii = Mod(i, cells), jj = Mod(j, cells);
                    float cx = (ii + 0.2f + 0.6f * Hash01(ii, jj, 11 + seed)) * cell + (i - ii) * cell;
                    float cy = (jj + 0.2f + 0.6f * Hash01(ii, jj, 23 + seed)) * cell + (j - jj) * cell;
                    float cr = cell * (0.42f + 0.16f * Hash01(ii, jj, 37 + seed));
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / cr;
                    if (d < 1f) dent = Mathf.Max(dent, 1f - d * d);
                }
            return dent;
        }

        private static Color32 C(float r, float g, float b) =>
            new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255), 255);

        /// <summary>
        /// 64x64 procedural frame textures per tier:
        ///  wood: warm weathered timber with long grain and a few darker knots/cracks;
        ///  copper/bronze/iron/blackmetal: hammered metal, tinted per metal, with patina / forge scale / green sheen;
        ///  blackmarble: dark carved marble with thin pale and gold veins;
        ///  crystal: icy pale-blue faceted crystal (Voronoi facets with bright edges).
        /// </summary>
        private static void BuildFramePixels(string style, out Color32[] albedo, out float[] height, out float normalStrength)
        {
            int n = TexSize;
            albedo = new Color32[n * n];
            height = new float[n * n];
            normalStrength = 2.2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float grain = Hash01(x, y, 77);
                    float broad = VNoise(u, v, 4, 4, 5) * 0.6f + VNoise(u, v, 8, 8, 9) * 0.4f;
                    float r, g, b, h;
                    switch (style)
                    {
                        case "wood":
                        {
                            float warp = (VNoise(u, v, 3, 2, 31) - 0.5f) * 0.15f;
                            float lines = 0.5f + 0.5f * Mathf.Sin((v + warp) * 2f * Mathf.PI * 9f + VNoise(u, v, 6, 3, 33) * 3f);
                            float streak = VNoise(u, v, 2, 12, 35);
                            float crack = Mathf.Clamp01(1f - Mathf.Abs(VNoise(u + warp, v, 3, 10, 37) - 0.5f) * 12f);
                            float shade = 0.95f - Mathf.Pow(lines, 4f) * 0.22f + (streak - 0.5f) * 0.18f + (grain - 0.5f) * 0.08f - crack * 0.25f;
                            // weathered grey patches
                            float weather = Mathf.Clamp01((broad - 0.55f) * 2.5f) * 0.45f;
                            r = 150f * shade; g = 108f * shade; b = 66f * shade;
                            r = Mathf.Lerp(r, 128f * shade, weather); g = Mathf.Lerp(g, 118f * shade, weather); b = Mathf.Lerp(b, 100f * shade, weather);
                            h = 0.7f - Mathf.Pow(lines, 4f) * 0.2f - crack * 0.35f + (grain - 0.5f) * 0.06f;
                            normalStrength = 1.8f;
                            break;
                        }
                        case "blackmarble":
                        {
                            float w1 = VNoise(u, v, 3, 3, 41), w2 = VNoise(u, v, 6, 6, 43);
                            float vein = Mathf.Abs(Mathf.Sin((u * 2f + v * 1f + (w1 - 0.5f) * 1.6f) * Mathf.PI * 2f));
                            float vein2 = Mathf.Abs(Mathf.Sin((u * 1f - v * 3f + (w2 - 0.5f) * 2.0f) * Mathf.PI * 2f + 1.3f));
                            float pale = Mathf.Clamp01(1f - vein * 9f);
                            float gold = Mathf.Clamp01(1f - vein2 * 14f) * Mathf.Clamp01((w1 - 0.35f) * 3f);
                            float shade = 0.9f + (broad - 0.5f) * 0.25f + (grain - 0.5f) * 0.06f;
                            r = 34f * shade; g = 33f * shade; b = 36f * shade;
                            r = Mathf.Lerp(r, 175f, pale * 0.75f); g = Mathf.Lerp(g, 172f, pale * 0.75f); b = Mathf.Lerp(b, 168f, pale * 0.75f);
                            r = Mathf.Lerp(r, 176f, gold * 0.7f); g = Mathf.Lerp(g, 140f, gold * 0.7f); b = Mathf.Lerp(b, 70f, gold * 0.7f);
                            h = 0.6f + (broad - 0.5f) * 0.08f - pale * 0.05f;
                            normalStrength = 0.8f;
                            break;
                        }
                        case "crystal":
                        {
                            // Voronoi facets on a jittered 4x4 lattice (tileable)
                            const int cells = 4;
                            float cell = (float)n / cells;
                            float best = 1e9f, second = 1e9f; int bid = 0;
                            for (int j = -1; j <= cells; j++)
                                for (int i = -1; i <= cells; i++)
                                {
                                    int ii = Mod(i, cells), jj = Mod(j, cells);
                                    float cx = (ii + 0.15f + 0.7f * Hash01(ii, jj, 51)) * cell + (i - ii) * cell;
                                    float cy = (jj + 0.15f + 0.7f * Hash01(ii, jj, 53)) * cell + (j - jj) * cell;
                                    float d = (x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy);
                                    if (d < best) { second = best; best = d; bid = jj * cells + ii; }
                                    else if (d < second) second = d;
                                }
                            float edge = Mathf.Clamp01(1f - (Mathf.Sqrt(second) - Mathf.Sqrt(best)) / 2.2f);
                            float facet = Hash01(bid, 7, 59);
                            float shade = 0.82f + facet * 0.28f + (grain - 0.5f) * 0.04f;
                            r = 150f * shade; g = 205f * shade; b = 235f * shade;
                            r = Mathf.Lerp(r, 235f, edge * 0.8f); g = Mathf.Lerp(g, 248f, edge * 0.8f); b = Mathf.Lerp(b, 255f, edge * 0.8f);
                            // inner frost streaks
                            float frost = Mathf.Clamp01(1f - Mathf.Abs(VNoise(u, v, 5, 5, 61) - 0.5f) * 10f) * 0.35f;
                            r = Mathf.Lerp(r, 225f, frost); g = Mathf.Lerp(g, 240f, frost); b = Mathf.Lerp(b, 250f, frost);
                            h = 0.5f + facet * 0.3f + edge * 0.25f;
                            normalStrength = 2.6f;
                            break;
                        }
                        default:
                        {
                            float dent = Dent(x, y, 0);
                            float shade = 0.92f - dent * 0.10f + (broad - 0.5f) * 0.22f + (grain - 0.5f) * 0.08f;
                            if (dent > 0.02f && dent < 0.18f) shade -= 0.10f;
                            h = 0.75f - dent * 0.45f + (grain - 0.5f) * 0.06f;
                            if (style == "copper")
                            {
                                r = 184f * shade; g = 104f * shade; b = 70f * shade;
                                float pat = Mathf.Clamp01((broad - 0.62f) * 3.5f) * (0.3f + 0.4f * dent);
                                r = Mathf.Lerp(r, 70f, pat); g = Mathf.Lerp(g, 130f, pat); b = Mathf.Lerp(b, 110f, pat);
                            }
                            else if (style == "iron")
                            {
                                shade *= 0.92f;
                                r = 92f * shade; g = 92f * shade; b = 96f * shade;
                                float scale = Mathf.Clamp01((broad - 0.5f) * 2f) * 0.35f;
                                r = Mathf.Lerp(r, 58f, scale); g = Mathf.Lerp(g, 54f, scale); b = Mathf.Lerp(b, 52f, scale);
                            }
                            else if (style == "blackmetal")
                            {
                                r = 46f * shade; g = 50f * shade; b = 48f * shade;
                                float sheen = Mathf.Clamp01((broad - 0.45f) * 2.2f) * (0.35f + 0.45f * (1f - dent));
                                r = Mathf.Lerp(r, 34f, sheen); g = Mathf.Lerp(g, 78f, sheen); b = Mathf.Lerp(b, 62f, sheen);
                                if (grain > 0.965f) { r = 70f; g = 110f; b = 92f; }
                            }
                            else // bronze
                            {
                                r = 138f * shade; g = 94f * shade; b = 48f * shade;
                                float gp = Mathf.Clamp01((broad - 0.58f) * 3f) * (0.35f + 0.4f * dent);
                                r = Mathf.Lerp(r, 78f, gp); g = Mathf.Lerp(g, 104f, gp); b = Mathf.Lerp(b, 80f, gp);
                            }
                            break;
                        }
                    }
                    albedo[idx] = C(r, g, b);
                    height[idx] = h;
                }
        }

        /// <summary>Rough bark: vertical grey-brown ridges and furrows on a near-white base (tinted per wood type).</summary>
        private static void BuildBark()
        {
            if (_bark != null && _barkN != null) return;
            int n = TexSize;
            var h = new float[n * n];
            var alb = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float warp = (VNoise(u, v, 4, 2, 3) - 0.5f) * 0.25f;
                    float ridge = VNoise(u + warp, v, 8, 2, 13);
                    float fine = VNoise(u, v, 16, 6, 21);
                    float g = Hash01(x, y, 5);
                    float furrow = Mathf.Clamp01(1f - Mathf.Abs(ridge - 0.5f) * 4f); // 1 in the grooves
                    float hh = 0.7f - furrow * 0.45f + (fine - 0.5f) * 0.15f + (g - 0.5f) * 0.08f;
                    h[y * n + x] = hh;
                    float shade = 0.98f - furrow * 0.38f + (fine - 0.5f) * 0.10f + (g - 0.5f) * 0.07f;
                    float lum = 235f * shade;
                    alb[y * n + x] = new Color32((byte)Mathf.Clamp(lum * 1.0f, 40, 255), (byte)Mathf.Clamp(lum * 0.95f, 40, 255), (byte)Mathf.Clamp(lum * 0.88f, 40, 255), 255);
                }
            _bark = MakeTex("sb_log_bark", alb, false);
            _barkN = MakeTex("sb_log_bark_normal", NormalFromHeight(h, 2.0f), true);
        }

        private static Texture2D GetBarkTexture() { BuildBark(); return _bark; }
        private static Texture2D GetBarkNormal() { BuildBark(); return _barkN; }

        /// <summary>Cut end grain: pale rings around an off-centre pith, with a darker bark rim.</summary>
        private static void BuildEnd()
        {
            if (_end != null && _endN != null) return;
            int n = TexSize;
            var h = new float[n * n];
            var alb = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n - 0.53f, v = (y + 0.5f) / n - 0.48f;
                    float ang = Mathf.Atan2(v, u);
                    float r = Mathf.Sqrt(u * u + v * v) * (1f + 0.06f * Mathf.Sin(ang * 3f + 1f) + 0.03f * Mathf.Sin(ang * 7f));
                    float rings = 0.5f + 0.5f * Mathf.Sin(r * 2f * Mathf.PI * 7.5f);
                    float ringLine = Mathf.Pow(rings, 6f);
                    float g = Hash01(x, y, 41);
                    float rim = Mathf.Clamp01((r - 0.40f) / 0.05f);
                    float shade = 1.0f - ringLine * 0.22f + (g - 0.5f) * 0.04f;
                    shade = Mathf.Lerp(shade, 0.55f, rim);
                    h[y * n + x] = 0.6f - ringLine * 0.2f - rim * 0.2f;
                    float lum = 245f * shade;
                    alb[y * n + x] = new Color32((byte)Mathf.Clamp(lum, 40, 255), (byte)Mathf.Clamp(lum * 0.96f, 40, 255), (byte)Mathf.Clamp(lum * 0.88f, 40, 255), 255);
                }
            _end = MakeTex("sb_log_endgrain", alb, false);
            _endN = MakeTex("sb_log_endgrain_normal", NormalFromHeight(h, 1.0f), true);
        }

        private static Texture2D GetEndTexture() { BuildEnd(); return _end; }
        private static Texture2D GetEndNormal() { BuildEnd(); return _endN; }

        // ------------------------------------------------------------------ 0.0.20: 1:1 vanilla wood visuals

        private static readonly string[] WoodTypes = { "Wood", "FineWood", "RoundLog", "ElderBark", "YggdrasilWood", "Blackwood" };
        private const float OldLogLen = 0.77f;     // 2 * old LogHalfLen
        private const float OldLogDia = 0.10f;     // 2 * old LogRadius
        private const string VisPrefix = "sb_vis_";

        private sealed class WoodVisual
        {
            public string Name;
            public GameObject Template;   // aligned (long axis on X), centred, stripped vanilla visual; null = fallback
            public Vector3 BasePos;
            public Quaternion BaseRot;
            public Vector3 BaseScale;
            public Vector3 Size;          // x = length, y = height, z = depth, at 1:1
            public Vector3 Body;          // middle-section size (ends excluded), at 1:1
            public float FlatRoll;        // roll applied so the flat split face points up
        }

        private sealed class HolderParts
        {
            public GameObject Root;
            public MeshFilter Frame;
            public Transform Logs;
            public readonly List<BoxCollider> Cols = new List<BoxCollider>();
            public readonly List<Vector3> ColCenters = new List<Vector3>();
            public readonly List<Vector3> ColSizes = new List<Vector3>();
            public Material Bark, End;
            public int Layer;
        }

        private static readonly Dictionary<string, WoodVisual> _woodVisuals = new Dictionary<string, WoodVisual>(StringComparer.Ordinal);
        private static readonly List<HolderParts> _holders = new List<HolderParts>();
        private static GameObject _templateRoot;
        private static Mesh _baseFrameMesh;
        private static bool _woodReady;
        private static float _nextWoodTry;
        private static float _refLen = OldLogLen, _refH = OldLogDia, _refD = OldLogDia;
        private static float _appliedMul = -1f;
        private static bool _appliedReady;
        private static int _layoutVersion;

        // 0.0.21 compact rack plan (recomputed from the measured tight wood size and Visual Item Scale).
        private const float SupportFrac = 0.30f;    // cradles at +/-30% of log length from centre = 20% / 80% marks
        private const float PackFactor = 0.98f;     // centre spacing as a fraction of the log size: neighbours touch
        private const float BedTop = 0.125f;        // top of the lower crossbars (fixed, not scaled)
        private const float MaxStackTop = 1.08f;    // keep the full stack at about chest height
        private static float _refLenUse = OldLogLen; // length used for support placement (median of the wood types)
        private static float _packH = OldLogDia, _packD = OldLogDia;
        private static int _depth = 3, _layers = 4;
        private static float _bedTop = BedTop;
        private static float _frameTop = 0.85f, _frameHalfD = 0.25f, _supportX = 0.405f;
        // 0.0.22: the frame keeps the 0.0.21 plan (_depth/_layers/_packH/_packD); the quarters themselves are nested
        // tighter (split quarters are thin in the middle and curl at the ends, so their AABB overstates the spacing).
        private static float _nestH = OldLogDia, _nestD = OldLogDia;
        private static int _nestDepth = 3, _nestLayers = 4;
        private const float NestMinFrac = 0.60f;    // never closer than 60% of the AABB (avoid heavy interpenetration)
        private const float NestMaxFrac = 0.92f;    // always at least a little tighter than the AABB
        private const int MaxSlots = 80;            // full cradle: enough columns and layers to fill the posts
        // 0.0.24: the cradle is ~50% larger in height and depth than the 0.0.21-0.0.23 plan (length, supports at
        // 20%/80% and the 0.05 m beams unchanged). The pile inside is packed at the tight nest pitch.
        private const float CradleGrow = 1.5f;
        private const int MinDenseLogs = 18;        // full pile should show at least this many logs
        private static float _pileHalfD = 0.3f;     // half depth of the enlarged log pile area
        private static float _pileTop = 0.9f;       // top of the enlarged log pile area
        private static float _pitchZ = OldLogDia, _pitchY = OldLogDia;   // actual spacing used by LogLayout
        // 0.0.26: clearance so logs never intersect the cradle beams.
        private const float YawJitDeg = 3f;         // +/- yaw jitter (also swings the log ends into Z)
        private const float ZJitterFrac = 0.06f;    // depth jitter as a fraction of the depth pitch
        private const float PostClearance = 0.018f; // gap between the outermost log surface and the post inner face
        private const float PostHalfZ = BarT * 1.15f * 0.5f;   // half thickness of a vertical post across Z
        private const float MaxPostWiden = 0.12f;   // posts may move out at most this far past the 0.0.25 position
        private static float _maxWoodLen = OldLogLen, _maxWoodH = OldLogDia, _maxWoodD = OldLogDia;
        private static float _zPost = 0.6f;         // post centre plane (Z)
        private static float _postInnerZ = 0.57f;   // inner face of the vertical posts
        private static float _logOuterZ = 0f;       // outermost log surface incl. jitter, yaw, roll and pitch
        private static float _basePostZ = 0.6f;     // 0.0.25 post position, for the widening limit
        private static float _plannedMul = -1f;
        private static bool _plannedReady;

        internal static float VisualMul()
        {
            try { return Plugin.VisualScale != null ? Mathf.Clamp(Plugin.VisualScale.Value, 0.2f, 3f) : 1f; }
            catch (Exception) { return 1f; }
        }

        internal static bool ShowLogs()
        {
            try { return Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value; }
            catch (Exception) { return true; }
        }

        private static float SX(float mul) => _refLen / OldLogLen * mul;
        private static float SY(float mul) => _refH / OldLogDia * mul;
        private static float SZ(float mul) => _refD / OldLogDia * mul;

        /// <summary>Builds stripped, aligned templates of each vanilla wood item's dropped visual. Retries until ObjectDB has them.</summary>
        internal static bool EnsureWoodVisuals()
        {
            if (_woodReady) return true;
            if (Time.realtimeSinceStartup < _nextWoodTry) return false;
            _nextWoodTry = Time.realtimeSinceStartup + 1f;
            try
            {
                if (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab("Wood") == null) return false;
                if (_templateRoot == null)
                {
                    _templateRoot = new GameObject("sb_wood_visual_templates");
                    _templateRoot.transform.position = new Vector3(0f, -5000f, 0f);
                    UnityEngine.Object.DontDestroyOnLoad(_templateRoot);
                }
                float maxLen = 0f, maxH = 0f, maxD = 0f;
                var report = new System.Text.StringBuilder();
                foreach (var name in WoodTypes)
                {
                    var wv = new WoodVisual { Name = name };
                    GameObject prefab = null;
                    try { prefab = ObjectDB.instance.GetItemPrefab(name); } catch (Exception) { }
                    if (prefab != null)
                    {
                        try
                        {
                            wv.Template = BuildWoodTemplate(prefab, name, out wv.Size);
                            if (wv.Template != null) FinishWoodTemplate(wv);
                        }
                        catch (Exception e) { Plugin.Log?.LogWarning($"Wood Holder: could not prepare {name} visual: {e.Message}"); wv.Template = null; }
                    }
                    if (wv.Template != null)
                    {
                        wv.BasePos = wv.Template.transform.localPosition;
                        wv.BaseRot = wv.Template.transform.localRotation;
                        wv.BaseScale = wv.Template.transform.localScale;
                        maxLen = Mathf.Max(maxLen, wv.Size.x);
                        maxH = Mathf.Max(maxH, wv.Size.y);
                        maxD = Mathf.Max(maxD, wv.Size.z);
                        report.Append($" {name}={wv.Size.x:0.###}x{wv.Size.y:0.###}x{wv.Size.z:0.###} (body {wv.Body.y:0.###}h x {wv.Body.z:0.###}d, roll {wv.FlatRoll:0})");
                    }
                    else report.Append($" {name}=fallback");
                    _woodVisuals[name] = wv;
                }
                if (maxLen <= 0.01f) return false;
                _refLen = maxLen; _refH = Mathf.Max(0.02f, maxH); _refD = Mathf.Max(0.02f, maxD);
                _maxWoodLen = maxLen; _maxWoodH = Mathf.Max(0.02f, maxH); _maxWoodD = Mathf.Max(0.02f, maxD);
                ChoosePackSize();
                // Types without a vanilla visual use a procedural log at the reference size.
                foreach (var wv in _woodVisuals.Values)
                    if (wv.Template == null) wv.Size = new Vector3(_refLen, _refH, _refD);
                _woodReady = true;
                RefreshIcons();
                Plugin.Log?.LogInfo($"Wood Holder: 1:1 vanilla wood visuals (length x height x depth):{report}; rack reference {_refLen:0.###} x {_refH:0.###} x {_refD:0.###}.");
                ApplyHolderScale(true);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"Wood Holder: vanilla wood visual setup failed: {e.Message}");
                return false;
            }
        }

        private static GameObject BuildWoodTemplate(GameObject prefab, string name, out Vector3 size)
        {
            size = Vector3.zero;
            var vis = Visuals.MakeVisual(prefab, _templateRoot.transform);
            if (vis == null) return null;
            vis.name = "sb_wood_template_" + name;
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;
            var toRoot = _templateRoot.transform.worldToLocalMatrix;
            var pts = new List<Vector3>();
            bool havePts = CollectWoodPoints(vis, toRoot, pts);
            Bounds b0;
            if (havePts) b0 = PointBounds(pts);
            else if (!Visuals.TryGetLocalBounds(vis, toRoot, out b0)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            PrincipalAxes(havePts ? pts : null, b0, out var a0, out var a1, out var a2);
            // Long axis along the rack (X); the wider cross axis across the rack depth (Z), so logs lie flat.
            float e1 = ExtentAlong(havePts ? pts : null, b0, a1), e2 = ExtentAlong(havePts ? pts : null, b0, a2);
            Vector3 wide = e1 >= e2 ? a1 : a2;
            vis.transform.localRotation = FrameRotation(a0, wide, Vector3.right, Vector3.forward) * vis.transform.localRotation;
            toRoot = _templateRoot.transform.worldToLocalMatrix;
            Bounds b;
            if (!MeasureWood(vis, toRoot, pts, out b, out havePts)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            if (b.size.y > b.size.z * 1.15f)
            {
                vis.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * vis.transform.localRotation;
                if (!MeasureWood(vis, toRoot, pts, out b, out havePts)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            }
            vis.transform.localPosition -= b.center;
            if (!MeasureWood(vis, toRoot, pts, out b, out havePts)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            size = b.size;
            if (!havePts) Plugin.Log?.LogDebug($"Wood Holder: {name} mesh is not readable; size uses renderer bounds and may be loose.");
            if (size.x < 0.05f) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            return vis;
        }

        /// <summary>Tight bounds from mesh vertices when readable; otherwise the (looser) renderer bounds.</summary>
        private static bool MeasureWood(GameObject vis, Matrix4x4 toRoot, List<Vector3> pts, out Bounds b, out bool tight)
        {
            tight = CollectWoodPoints(vis, toRoot, pts);
            if (tight) { b = PointBounds(pts); return true; }
            return Visuals.TryGetLocalBounds(vis, toRoot, out b);
        }

        private static Bounds PointBounds(List<Vector3> pts)
        {
            var b = new Bounds(pts[0], Vector3.zero);
            for (int i = 1; i < pts.Count; i++) b.Encapsulate(pts[i]);
            return b;
        }

        private static float ExtentAlong(List<Vector3> pts, Bounds b, Vector3 axis)
        {
            if (pts == null || pts.Count < 8)
            {
                var e = b.extents;
                return 2f * (Mathf.Abs(axis.x) * e.x + Mathf.Abs(axis.y) * e.y + Mathf.Abs(axis.z) * e.z);
            }
            float mn = float.MaxValue, mx = float.MinValue;
            foreach (var p in pts) { float d = Vector3.Dot(p, axis); if (d < mn) mn = d; if (d > mx) mx = d; }
            return mx - mn;
        }

        private static bool CollectWoodPoints(GameObject vis, Matrix4x4 toRoot, List<Vector3> pts)
        {
            pts.Clear();
            try
            {
                foreach (var mf in vis.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null && !mr.enabled) continue;
                    if (!mf.gameObject.activeInHierarchy && mf.gameObject.activeSelf == false) continue;
                    var mesh = mf.sharedMesh;
                    if (!mesh.isReadable) return false;
                    var m = toRoot * mf.transform.localToWorldMatrix;
                    foreach (var v in mesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
                }
                return pts.Count >= 8;
            }
            catch (Exception) { return false; }
        }

        private static void PrincipalAxes(List<Vector3> pts, Bounds b, out Vector3 a0, out Vector3 a1, out Vector3 a2)
        {
            a0 = Vector3.right; a1 = Vector3.forward; a2 = Vector3.up;
            if (pts == null || pts.Count < 8)
            {
                var s = b.size;
                int l = s.x >= s.y && s.x >= s.z ? 0 : (s.y >= s.z ? 1 : 2);
                a0 = l == 0 ? Vector3.right : (l == 1 ? Vector3.up : Vector3.forward);
                a1 = l == 0 ? Vector3.forward : Vector3.right;
                a2 = Vector3.Cross(a0, a1);
                return;
            }
            Vector3 mean = Vector3.zero;
            foreach (var p in pts) mean += p;
            mean /= pts.Count;
            double[,] c = new double[3, 3];
            foreach (var p in pts)
            {
                Vector3 d = p - mean;
                c[0, 0] += d.x * d.x; c[0, 1] += d.x * d.y; c[0, 2] += d.x * d.z;
                c[1, 1] += d.y * d.y; c[1, 2] += d.y * d.z; c[2, 2] += d.z * d.z;
            }
            c[1, 0] = c[0, 1]; c[2, 0] = c[0, 2]; c[2, 1] = c[1, 2];
            double[,] v = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int iter = 0; iter < 32; iter++)
            {
                int p = 0, q = 1;
                double mx = Math.Abs(c[0, 1]);
                if (Math.Abs(c[0, 2]) > mx) { mx = Math.Abs(c[0, 2]); p = 0; q = 2; }
                if (Math.Abs(c[1, 2]) > mx) { mx = Math.Abs(c[1, 2]); p = 1; q = 2; }
                if (mx < 1e-12) break;
                double theta = 0.5 * Math.Atan2(2 * c[p, q], c[q, q] - c[p, p]);
                double cs = Math.Cos(theta), sn = Math.Sin(theta);
                for (int k = 0; k < 3; k++)
                {
                    double ckp = c[k, p], ckq = c[k, q];
                    c[k, p] = cs * ckp - sn * ckq;
                    c[k, q] = sn * ckp + cs * ckq;
                }
                for (int k = 0; k < 3; k++)
                {
                    double cpk = c[p, k], cqk = c[q, k];
                    c[p, k] = cs * cpk - sn * cqk;
                    c[q, k] = sn * cpk + cs * cqk;
                    double vkp = v[k, p], vkq = v[k, q];
                    v[k, p] = cs * vkp - sn * vkq;
                    v[k, q] = sn * vkp + cs * vkq;
                }
            }
            var order = new[] { 0, 1, 2 };
            Array.Sort(order, (x, y) => c[y, y].CompareTo(c[x, x]));
            Vector3 Col(int j) => new Vector3((float)v[0, j], (float)v[1, j], (float)v[2, j]).normalized;
            a0 = Col(order[0]); a1 = Col(order[1]); a2 = Col(order[2]);
        }

        private static Quaternion FrameRotation(Vector3 srcLong, Vector3 srcWide, Vector3 dstLong, Vector3 dstWide)
        {
            Vector3 sL = srcLong.normalized;
            Vector3 sW = (srcWide - sL * Vector3.Dot(srcWide, sL)).normalized;
            Quaternion src = Quaternion.LookRotation(sL, sW);
            Vector3 dL = dstLong.normalized;
            Vector3 dW = (dstWide - dL * Vector3.Dot(dstWide, dL)).normalized;
            Quaternion dst = Quaternion.LookRotation(dL, dW);
            return dst * Quaternion.Inverse(src);
        }

        /// <summary>
        /// Packing size: the median tight height/depth of the wood types (a single bulky type should not spread the
        /// others apart), and the median length for placing the supports.
        /// </summary>
        private static void ChoosePackSize()
        {
            var hs = new List<float>(); var ds = new List<float>(); var ls = new List<float>();
            foreach (var wv in _woodVisuals.Values)
            {
                if (wv.Template == null) continue;
                ls.Add(wv.Size.x); hs.Add(wv.Size.y); ds.Add(wv.Size.z);
            }
            if (hs.Count == 0) { _packH = _refH; _packD = _refD; _refLenUse = _refLen; return; }
            hs.Sort(); ds.Sort(); ls.Sort();
            _packH = Mathf.Max(0.02f, Median(hs));
            _packD = Mathf.Max(0.02f, Median(ds));
            _refLenUse = Mathf.Max(0.05f, Median(ls));
            var nh = new List<float>(); var nd = new List<float>();
            foreach (var wv in _woodVisuals.Values)
            {
                if (wv.Template == null) continue;
                nh.Add(wv.Body.y > 0.005f ? wv.Body.y : wv.Size.y);
                nd.Add(wv.Body.z > 0.005f ? wv.Body.z : wv.Size.z);
            }
            nh.Sort(); nd.Sort();
            _nestH = Mathf.Clamp(Median(nh) * 0.97f, _packH * NestMinFrac, _packH * NestMaxFrac);
            _nestD = Mathf.Clamp(Median(nd) * 0.97f, _packD * NestMinFrac, _packD * NestMaxFrac);
        }

        private static float Median(List<float> v)
        {
            int n = v.Count;
            return n % 2 == 1 ? v[n / 2] : 0.5f * (v[n / 2 - 1] + v[n / 2]);
        }

        /// <summary>
        /// 0.0.24: the 0.0.21-0.0.23 plan (depth 2-3, layers 2-4) is kept only as the baseline cradle size. The cradle
        /// is then grown by CradleGrow (1.5x) in depth and in stack height, and the pile is filled with as many
        /// tightly nested quarters as fit across that enlarged depth and up that enlarged height.
        /// </summary>
        private static void PlanStack()
        {
            float mul = _woodReady ? VisualMul() : 1f;
            if (Mathf.Abs(mul - _plannedMul) < 1e-4f && _plannedReady == _woodReady) return;
            _plannedMul = mul; _plannedReady = _woodReady;
            if (!_woodReady) { _packH = OldLogDia; _packD = OldLogDia; }
            _bedTop = BedTop;
            float pitchY = _packH * PackFactor * mul;
            float pitchZ = _packD * PackFactor * mul;
            _layers = 4;
            while (_layers > 2 && _bedTop + _layers * pitchY > MaxStackTop) _layers--;
            _depth = 3 * pitchZ <= 1.0f ? 3 : 2;
            if (!_woodReady) { _nestH = _packH * PackFactor; _nestD = _packD * PackFactor; }

            // Baseline (0.0.23) pile size, then enlarged by ~50% in depth and height.
            float baseHalfD = _depth * 0.5f * _packD * PackFactor * mul;
            float baseH = _layers * pitchY;
            _pileHalfD = baseHalfD * CradleGrow;
            _pileTop = _bedTop + baseH * CradleGrow;

            float bodyD = Mathf.Max(0.01f, _nestD * mul);
            float bodyH = Mathf.Max(0.01f, _nestH * mul);
            _pitchZ = bodyD;
            _pitchY = bodyH;
            FitPile(mul);

            // Keep the full pile dense: if the tight body pitch still leaves fewer than MinDenseLogs, close the
            // spacing a little (never below 60% of the body size, so quarters stay flush rather than merged).
            for (int step = 0; step < 20 && _nestDepth * _nestLayers < MinDenseLogs; step++)
            {
                _pitchZ = Mathf.Max(bodyD * 0.60f, _pitchZ * 0.95f);
                _pitchY = Mathf.Max(bodyH * 0.60f, _pitchY * 0.95f);
                FitPile(mul);
            }
            // 0.0.32: fill the cradle interior out to the posts and up toward the post tops.
            PlanPostClearance(mul);
            // Slot cap: drop the top layer(s) first so the pile still spans the full interior width.
            while (_nestDepth * _nestLayers > MaxSlots && _nestLayers > 1) _nestLayers--;
            while (_nestDepth * _nestLayers > MaxSlots && _nestDepth > 1) _nestDepth--;
        }

        /// <summary>Counts how many logs at the current pitch fit across the enlarged pile depth and up its height.</summary>
        private static void FitPile(float mul)
        {
            // Across: start from the 0.0.25 depth; PlanPostClearance then drops outer columns that would reach the posts.
            float spanD = 2f * (_pileHalfD + 0.045f * mul) + 0.10f * _nestD * mul;
            _nestDepth = Mathf.Max(1, Mathf.FloorToInt((spanD - _nestD * mul) / _pitchZ + 1.001f));
            // Up: fill to the inside of the cradle top (the frame top sits a little above the pile), so the
            // enlarged cradle is filled rather than leaving an empty band under the tie rails.
            float railY = _bedTop - BarT * 0.5f;
            float frameTop = Mathf.Max(_pileTop + 0.10f, (railY + 0.55f) * CradleGrow);
            float fillTop = Mathf.Max(_pileTop, frameTop - 0.04f);
            float spanH = (fillTop - _bedTop) + 0.10f * _nestH * mul;
            _nestLayers = Mathf.Max(1, Mathf.FloorToInt((spanH - _nestH * mul) / _pitchY + 1.001f));
        }

        /// <summary>
        /// 0.0.26: worst-case half extent of any wood piece around its slot origin, after the slot rotation
        /// (roll around X, then pitch around Z, then yaw around Y, as Quaternion.Euler applies them) and after the
        /// bottom-alignment shift that PlaceVisual applies. Uses every wood type's full AABB, so curled ends count.
        /// bottomLayer: roll and pitch are zero there.
        /// </summary>
        private static void WorstLogExtent(float mul, bool bottomLayer, out float halfZ, out float down)
        {
            halfZ = 0f; down = 0f;
            float rollMax = bottomLayer ? 0f : (_woodReady ? 8f : 40f);
            float pitchMax = bottomLayer ? 0f : 1.5f;
            var sizes = new List<Vector3>();
            var dys = new List<float>();
            if (_woodReady)
            {
                foreach (var wv in _woodVisuals.Values)
                {
                    if (wv.Template == null) continue;
                    sizes.Add(wv.Size * mul);
                    dys.Add((wv.Size.y - _nestH) * 0.5f * mul);
                }
            }
            if (sizes.Count == 0)
            {
                float r = Mathf.Max(_packH, _packD) * mul;
                sizes.Add(new Vector3(_refLenUse * mul, r, r));
                dys.Add(0f);
            }
            for (int t = 0; t < sizes.Count; t++)
            {
                Vector3 sz = sizes[t];
                float dy = dys[t];
                for (int a = 0; a < 2; a++)
                for (int b = 0; b < 2; b++)
                for (int c = 0; c < 2; c++)
                {
                    Quaternion q = Quaternion.Euler(a == 0 ? -rollMax : rollMax, b == 0 ? -YawJitDeg : YawJitDeg, c == 0 ? -pitchMax : pitchMax);
                    for (int k = 0; k < 8; k++)
                    {
                        var p = new Vector3(((k & 1) == 0 ? -0.5f : 0.5f) * sz.x,
                                            ((k & 2) == 0 ? -0.5f : 0.5f) * sz.y + dy,
                                            ((k & 4) == 0 ? -0.5f : 0.5f) * sz.z);
                        Vector3 w = q * p;
                        halfZ = Mathf.Max(halfZ, Mathf.Abs(w.z));
                        down = Mathf.Max(down, -w.y - _nestH * 0.5f * mul);
                    }
                }
            }
        }

        /// <summary>Outermost Z reached by any log surface in a pile 'depth' logs across, including Z jitter.</summary>
        private static float OuterLogZ(int depth, float mul, float halfZ)
        {
            float outerCenter = (depth - 1) * 0.5f * _pitchZ;
            return outerCenter + ZJitterFrac * _pitchZ + halfZ;
        }

        /// <summary>
        /// Fill the cradle across its full interior: keep the grown post span, add columns until the next
        /// log would reach the post inner faces, and leave PostClearance so the outer logs rest snug
        /// without clipping. Also records how far logs could dip below the bed.
        /// </summary>
        private static void PlanPostClearance(float mul)
        {
            _basePostZ = _pileHalfD + 0.035f;
            WorstLogExtent(mul, false, out float halfZUp, out float downUp);
            WorstLogExtent(mul, true, out float halfZBot, out float downBot);
            _logDownBot = downBot;
            _logDownUp = downUp;
            float halfZ = Mathf.Max(halfZUp, halfZBot);
            float bodyHalf = 0.5f * Mathf.Max(0.01f, _nestD * mul);
            float postZ = _basePostZ;
            float inner = postZ - PostHalfZ - PostClearance;
            int depth = 1;
            while (depth < 12)
            {
                // Fit the visible nested body across the cradle; worst-case AABB only widens the posts.
                float nextOuter = OuterLogZ(depth + 1, mul, bodyHalf);
                if (nextOuter > inner) break;
                depth++;
            }
            _nestDepth = depth;
            float outerBody = OuterLogZ(depth, mul, bodyHalf);
            if (depth > 1 && outerBody < inner - 0.004f)
            {
                float targetCenter = inner - bodyHalf - ZJitterFrac * _pitchZ;
                float span = (depth - 1) * 0.5f;
                if (span > 0.001f && targetCenter > 0f)
                    _pitchZ = Mathf.Max(_pitchZ, targetCenter / span);
            }
            float outer = OuterLogZ(depth, mul, halfZ);
            float needZ = outer + PostClearance + PostHalfZ;
            _zPost = Mathf.Max(postZ, needZ);
            _postInnerZ = _zPost - PostHalfZ;
            _logOuterZ = outer;
        }
        private static float _logDownBot, _logDownUp;

        /// <summary>
        /// 0.0.22: roll the aligned quarter around its long axis so the broad flat split face points up (as dropped
        /// Wood lies), then measure the middle-section body size used for nesting.
        /// </summary>
        private static void FinishWoodTemplate(WoodVisual wv)
        {
            var vis = wv.Template;
            var pts = new List<Vector3>();
            var toRoot = _templateRoot.transform.worldToLocalMatrix;
            bool have = CollectWoodPoints(vis, toRoot, pts);
            wv.Body = wv.Size;
            if (!have) return;
            Quaternion start = vis.transform.localRotation;
            float bestScore = float.NegativeInfinity, bestAng = 0f;
            for (int step = 0; step < 72; step++)
            {
                float ang = step * 5f;
                vis.transform.localRotation = Quaternion.Euler(ang, 0f, 0f) * start;
                if (!MeasureWood(vis, _templateRoot.transform.worldToLocalMatrix, pts, out var b, out have) || !have) continue;
                if (b.size.y > b.size.z * 1.08f) continue;   // keep it lying flat
                float score = TopFlatness(pts, b);
                if (score > bestScore + 1e-4f) { bestScore = score; bestAng = ang; }
            }
            vis.transform.localRotation = Quaternion.Euler(bestAng, 0f, 0f) * start;
            wv.FlatRoll = bestAng;
            if (!MeasureWood(vis, _templateRoot.transform.worldToLocalMatrix, pts, out var bb, out have)) return;
            vis.transform.localPosition -= bb.center;
            if (!MeasureWood(vis, _templateRoot.transform.worldToLocalMatrix, pts, out bb, out have)) return;
            wv.Size = bb.size;
            wv.Body = have ? MeasureBody(pts, bb) : bb.size;
        }

        /// <summary>How flat and wide the upward-facing surface is: share of depth bins whose top is near the highest point.</summary>
        private static float TopFlatness(List<Vector3> pts, Bounds b)
        {
            const int bins = 16;
            var top = new float[bins];
            var hit = new bool[bins];
            for (int i = 0; i < bins; i++) top[i] = float.NegativeInfinity;
            float x0 = b.center.x - b.extents.x * 0.45f, x1 = b.center.x + b.extents.x * 0.45f;
            float zmin = b.min.z, zspan = Mathf.Max(1e-4f, b.size.z);
            foreach (var p in pts)
            {
                if (p.x < x0 || p.x > x1) continue;
                int k = Mathf.Clamp((int)((p.z - zmin) / zspan * bins), 0, bins - 1);
                if (p.y > top[k]) top[k] = p.y;
                hit[k] = true;
            }
            float tol = Mathf.Max(0.004f, b.size.y * 0.10f);
            int near = 0, used = 0, first = -1, last = -1;
            for (int k = 0; k < bins; k++)
            {
                if (!hit[k]) continue;
                used++;
                if (b.max.y - top[k] <= tol) { near++; if (first < 0) first = k; last = k; }
            }
            if (used == 0) return 0f;
            float frac = near / (float)used;
            float width = first < 0 ? 0f : (last - first + 1) / (float)bins;
            return frac * 0.65f + width * 0.35f;
        }

        /// <summary>Cross-section size of the middle half of the piece (the curled ends are excluded).</summary>
        private static Vector3 MeasureBody(List<Vector3> pts, Bounds b)
        {
            float x0 = b.center.x - b.size.x * 0.25f, x1 = b.center.x + b.size.x * 0.25f;
            float minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            int n = 0;
            foreach (var p in pts)
            {
                if (p.x < x0 || p.x > x1) continue;
                n++;
                if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
                if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
            }
            if (n < 8) return b.size;
            return new Vector3(b.size.x, Mathf.Max(0.005f, maxY - minY), Mathf.Max(0.005f, maxZ - minZ));
        }

        internal static int VisibleLogs()
        {
            PlanStack();
            return Mathf.Min(MaxSlots, _nestDepth * _nestLayers);
        }

        private static Mesh ScaledFrame(float sx, float sy, float sz)
        {
            if (_baseFrameMesh == null) return null;
            if (Mathf.Abs(sx - 1f) < 1e-4f && Mathf.Abs(sy - 1f) < 1e-4f && Mathf.Abs(sz - 1f) < 1e-4f) return _baseFrameMesh;
            var m = UnityEngine.Object.Instantiate(_baseFrameMesh);
            m.name = "sb_bronze_wood_holder_frame_scaled";
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(v[i].x * sx, v[i].y * sy, v[i].z * sz);
            var n = m.normals;
            m.vertices = v;
            if (n != null && n.Length == v.Length)
            {
                for (int i = 0; i < n.Length; i++)
                {
                    var nn = new Vector3(n[i].x / sx, n[i].y / sy, n[i].z / sz);
                    n[i] = nn.sqrMagnitude > 1e-12f ? nn.normalized : n[i];
                }
                m.normals = n;
            }
            else m.RecalculateNormals();
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        /// <summary>Re-renders tier icons if the vanilla wood visuals only became available after registration.</summary>
        private static void RefreshIcons()
        {
            foreach (var hp in _holders.ToArray())
            {
                if (hp.Root == null || hp.Logs == null) continue;
                var tier = TierOf(hp.Root.name.Replace("(Clone)", "").Trim());
                if (tier == null || hp.Root.name.Contains("(Clone)")) continue;
                try
                {
                    ApplyHolderScale(true);
                    SetLogCount(hp.Logs, IconLogs, null, null, true);
                    var icon = BarrelIcons.Render(hp.Root, tier.DisplayName);
                    SetLogCount(hp.Logs, 0, null);
                    var piece = hp.Root.GetComponent<Piece>();
                    if (icon != null && piece != null) piece.m_icon = icon;
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"{tier.DisplayName}: icon refresh failed: {e.Message}"); }
            }
        }

        /// <summary>Rebuilds every tier's compact frame, colliders and tight log layout for the current Visual Item Scale.</summary>
        internal static void ApplyHolderScale(bool force)
        {
            float mul = VisualMul();
            if (!force && Mathf.Abs(mul - _appliedMul) < 1e-4f && _appliedReady == _woodReady) return;
            _appliedMul = mul;
            _appliedReady = _woodReady;
            PlanStack();
            var frame = BuildCompactFrame(mul);
            _frameMesh = frame;
            var layout = LogLayout();
            float L = (_woodReady ? Mathf.Max(_refLen, _refLenUse) : OldLogLen) * mul;
            float stackTop = _pileTop;
            float top = Mathf.Max(_frameTop, stackTop);
            float halfD = Mathf.Max(_frameHalfD, _pileHalfD + 0.5f * _packD * mul);
            for (int h = _holders.Count - 1; h >= 0; h--)
            {
                var hp = _holders[h];
                if (hp.Root == null) { _holders.RemoveAt(h); continue; }
                try
                {
                    if (hp.Frame != null && frame != null) hp.Frame.sharedMesh = frame;
                    // Colliders: body spans the logs (which overhang the rack) and the frame; one thin box per cradle.
                    for (int k = 0; k < hp.Cols.Count; k++)
                    {
                        var bc = hp.Cols[k];
                        if (bc == null) continue;
                        if (k == 0)
                        {
                            bc.center = new Vector3(0f, top * 0.5f, 0f);
                            bc.size = new Vector3(L, top, 2f * halfD);
                        }
                        else
                        {
                            float sx = k == 1 ? -1f : 1f;
                            bc.center = new Vector3(sx * _supportX, _frameTop * 0.5f, 0f);
                            bc.size = new Vector3(BarT + 0.03f, _frameTop, 2f * _frameHalfD);
                        }
                    }
                    if (hp.Logs != null) ApplyLayout(hp, layout, mul);
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"Wood Holder: rescale failed: {e.Message}"); }
            }
            _layoutVersion++;
            Plugin.Log?.LogInfo($"Wood Holder: cradle ~{CradleGrow:0.##}x larger in height/depth (baseline plan {_depth} deep x {_layers} layers), pile area {2f * _pileHalfD:0.###} deep x {_pileTop - _bedTop:0.###} high, " +
                                $"pack size {_packD:0.###} deep x {_packH:0.###} high, log length {_refLenUse:0.###}, supports at x=+/-{_supportX:0.###} " +
                                $"(20%/80% of length), frame top {_frameTop:0.###}, scale {mul:0.##}; nested quarters {_nestDepth} deep x {_nestLayers} layers, " +
                                $"nest pitch {_pitchZ:0.###} deep x {_pitchY:0.###} high, {VisibleLogs()} shown when full; " +
                                $"posts at z=+/-{_zPost:0.###} (inner face +/-{_postInnerZ:0.###}), outermost log surface +/-{_logOuterZ:0.###}, " +
                                $"side clearance {_postInnerZ - _logOuterZ:0.###}, bottom-layer dip below bed {_logDownBot:0.###}, upper-layer dip {_logDownUp:0.###}.");
        }

        private static void ApplyLayout(HolderParts hp, List<LogPlacement> layout, float mul)
        {
            var logs = hp.Logs;
            // 0.0.24: grow the slot list if the dense layout needs more slots than were created.
            while (logs.childCount < layout.Count && logs.childCount > 0)
            {
                int n = logs.childCount;
                var extra = UnityEngine.Object.Instantiate(logs.GetChild(0).gameObject, logs, false);
                extra.name = "sb_log_" + n.ToString("00");
                extra.SetActive(false);
            }
            for (int i = 0; i < logs.childCount; i++)
            {
                var slot = logs.GetChild(i);
                if (i >= layout.Count)
                {
                    if (slot.gameObject.activeSelf) slot.gameObject.SetActive(false);
                    continue;
                }
                var L = layout[i];
                slot.localPosition = L.Pos;
                slot.localRotation = L.Rot;
                var mf = slot.GetComponent<MeshFilter>();
                if (mf != null)
                {
                    float halfLen = _woodReady ? _refLenUse * 0.5f * mul : L.HalfLen;
                    float radius = _woodReady ? Mathf.Max(_packH, _packD) * 0.5f * mul : L.Radius;
                    mf.sharedMesh = BuildLogMesh(halfLen, radius, L.Seed);
                }
                for (int k = 0; k < slot.childCount; k++)
                {
                    var ch = slot.GetChild(k);
                    if (!ch.name.StartsWith(VisPrefix, StringComparison.Ordinal)) continue;
                    string type = ch.name.Substring(VisPrefix.Length);
                    if (_woodVisuals.TryGetValue(type, out var wv) && wv.Template != null)
                        PlaceVisual(ch, wv, mul);
                }
            }
        }

        /// <summary>Centres the vanilla wood in its slot, then drops it so its bottom rests on the bottom of the packing cell.</summary>
        private static void PlaceVisual(Transform ch, WoodVisual wv, float mul)
        {
            float cellH = _woodReady ? _nestH : _packH;
            float dy = _woodReady ? (wv.Size.y - cellH) * 0.5f * mul : 0f;
            ch.localPosition = wv.BasePos * mul + Vector3.up * dy;
            ch.localRotation = wv.BaseRot;
            ch.localScale = wv.BaseScale * mul;
        }

        private static void EnsureSlotVisual(Transform slot, string type, HolderParts hp, float mul)
        {
            if (!_woodReady || !_woodVisuals.TryGetValue(type, out var wv) || wv.Template == null) return;
            if (slot.Find(VisPrefix + type) != null) return;
            var vis = UnityEngine.Object.Instantiate(wv.Template, slot, false);
            vis.name = VisPrefix + type;
            PlaceVisual(vis.transform, wv, mul);
            SetLayerRecursive(vis.transform, slot.gameObject.layer);
            vis.SetActive(false);
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
        }

        private static HolderParts PartsOf(Transform logs)
        {
            foreach (var hp in _holders) if (hp.Logs == logs) return hp;
            // Live instance cloned from a tier prefab: copy the prefab's collider records.
            var root = logs.parent;
            if (root == null) return null;
            string pn = root.name.Replace("(Clone)", "").Trim();
            HolderParts src = null;
            foreach (var hp in _holders) if (hp.Root != null && hp.Root.name == pn) { src = hp; break; }
            var np = new HolderParts { Root = root.gameObject, Logs = logs };
            var ft = root.Find(FrameName);
            np.Frame = ft != null ? ft.GetComponent<MeshFilter>() : null;
            var ct = root.Find(ColliderName);
            if (ct != null)
            {
                var cols = ct.GetComponents<BoxCollider>();
                for (int k = 0; k < cols.Length; k++)
                {
                    np.Cols.Add(cols[k]);
                    if (src != null && k < src.ColCenters.Count) { np.ColCenters.Add(src.ColCenters[k]); np.ColSizes.Add(src.ColSizes[k]); }
                    else { np.ColCenters.Add(cols[k].center); np.ColSizes.Add(cols[k].size); }
                }
            }
            _holders.Add(np);
            // Bring an instance up to the current scale if it was cloned before a rescale.
            return np;
        }

    }

    /// <summary>Per placed Bronze Wood Holder: updates the visible log stack when the inventory changes or loads.</summary>
    public class BronzeWoodHolderDisplay : MonoBehaviour
    {
        private static readonly List<BronzeWoodHolderDisplay> Live = new List<BronzeWoodHolderDisplay>();
        private Container _container;
        private Inventory _inventory;
        private Action _handler;
        private Transform _logs;
        private string _signature;
        private float _pollTimer;
        private bool _ghost;
        private ZNetView _nview;

        /// <summary>Preview copies (placement ghost, icon proxies) have a ZNetView without a ZDO.</summary>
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
                _logs = transform.Find(BronzeWoodHolder.LogsName);
                _nview = GetComponent<ZNetView>();
                // Placement ghost / preview copies have no ZDO: keep the empty cradle (re-checked in Start/Update,
                // in case a real piece's ZDO is assigned after Awake).
                _ghost = IsPreview();
                if (_ghost)
                {
                    BronzeWoodHolder.SetLogCount(_logs, 0, null);
                    return;
                }
                Live.Add(this);
                Hook();
                Refresh();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Bronze Wood Holder display Awake failed (ignored): {e}"); }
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

        /// <summary>Turns a provisional preview into a live display once its ZDO exists.</summary>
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

        internal static void RefreshAll()
        {
            foreach (var d in Live.ToArray())
            {
                if (d == null) continue;
                d._signature = null;
                d.OnChanged();
            }
        }

        private void OnChanged()
        {
            try { Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Bronze Wood Holder display refresh failed: {e.Message}"); }
        }

        internal void RefreshFromLoad()
        {
            if (_ghost && !Recheck()) return;
            try { Hook(); _signature = null; Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Bronze Wood Holder load refresh failed: {e.Message}"); }
        }

        private void Refresh()
        {
            if (_ghost) return;
            if (_logs == null) _logs = transform.Find(BronzeWoodHolder.LogsName);
            if (_logs == null) return;
            if (_inventory == null) Hook();
            int count = BronzeWoodHolder.Compute(_inventory, out var tints, out _, out _, out var kinds);
            var sb = new System.Text.StringBuilder();
            sb.Append(count);
            sb.Append('|').Append(BronzeWoodHolder.ShowLogs() ? '1' : '0');
            sb.Append('|').Append(BronzeWoodHolder.VisualMul().ToString("0.###"));
            if (kinds != null) foreach (var t in kinds) sb.Append('|').Append(t);
            string sig = sb.ToString();
            if (sig == _signature) return;
            _signature = sig;
            BronzeWoodHolder.SetLogCount(_logs, count, tints, kinds, false);
            WearGuard.Sync(gameObject);
        }
    }

}
