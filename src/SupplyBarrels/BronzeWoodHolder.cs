using System;
using System.Collections.Generic;
using HarmonyLib;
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
    /// up to 24 chunky faceted logs, bottom row first, in proportion to how full that tier's container is. Visible logs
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
                    IsWoodHolder = true,
                    DefaultCosts = t.Costs,
                    DefaultColumns = t.Columns,
                    DefaultRows = t.Rows,
                });
            return list;
        }

        public static bool IsHolder(BarrelRuntime rt) => TierOf(rt) != null;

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
                Category = Plugin.Category,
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
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.Category); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Late PieceTable registration note for {Prefab}: {e.Message}"); }
            }
            Plugin.Log?.LogInfo($"{DisplayName} registered (base: {baseName}, {container.m_width}x{container.m_height}, station {tier.StationPrefab}, cost {tier.Costs}, icon {(icon != null ? "rendered" : "missing")}).");
            return true;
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
            for (int i = 0; i < layout.Count; i++)
            {
                var L = layout[i];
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

        /// <summary>24 logs in 6 staggered rows, bottom row first, with small deterministic hand-stacked jitter.</summary>
        internal static List<LogPlacement> LogLayout()
        {
            var list = new List<LogPlacement>();
            float mul = _woodReady ? VisualMul() : 1f;
            float sy = _woodReady ? SY(mul) : 1f;
            float sz = _woodReady ? SZ(mul) : 1f;
            float sx = _woodReady ? SX(mul) : 1f;
            float radiusY = _woodReady ? _refH * 0.5f * mul : LogRadius;
            float pitchZ = RowPitchZ * sz;
            float pitchY = RowPitchY * sy;
            float bedTop = (0.115f + BarT * 0.5f) * sy; // top of the lower crossbars
            int i = 0;
            for (int row = 0; row < RowCounts.Length && i < LogCount; row++)
            {
                int count = RowCounts[row];
                float y = bedTop + radiusY + row * pitchY;
                for (int j = 0; j < count && i < LogCount; j++, i++)
                {
                    float z = (j - (count - 1) * 0.5f) * pitchZ;
                    float radius = LogRadius * (1f + 0.07f * Jit(i, 1));
                    var p = new LogPlacement
                    {
                        HalfLen = LogHalfLen * (1f + 0.035f * Jit(i, 2)),
                        Radius = radius,
                        Seed = i,
                    };
                    p.Pos = new Vector3(0.012f * sx * Jit(i, 3), y + 0.004f * sy * Jit(i, 4), z + 0.006f * sz * Jit(i, 5));
                    float yaw = 2.5f * Jit(i, 6);
                    float tilt = 1.5f * Jit(i, 7);
                    float roll = _woodReady ? 30f * Jit(i, 8) : 22.5f * (Jit(i, 8) * 0.5f + 0.5f) + 11f * i;
                    p.Rot = Quaternion.Euler(roll, yaw, tilt);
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
            var mb = new MB();
            // Side cradle profile in (z, y): flared scrolled top finials, slightly angled posts, rounded-ish bottom rail.
            Vector2[] cradle =
            {
                new Vector2(-0.150f, 0.735f), // curl tip (back)
                new Vector2(-0.205f, 0.775f),
                new Vector2(-0.245f, 0.850f), // flared finial top (back)
                new Vector2(-0.215f, 0.700f),
                new Vector2(-0.195f, 0.420f),
                new Vector2(-0.185f, 0.170f),
                new Vector2(-0.150f, 0.115f), // bottom rail
                new Vector2( 0.150f, 0.115f),
                new Vector2( 0.185f, 0.170f),
                new Vector2( 0.195f, 0.420f),
                new Vector2( 0.215f, 0.700f),
                new Vector2( 0.245f, 0.850f), // flared finial top (front)
                new Vector2( 0.205f, 0.775f),
                new Vector2( 0.150f, 0.735f), // curl tip (front)
            };
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * CradleX;
                Polyline(mb, x, cradle, BarT, BarT * 1.15f);

                // Four short splayed forged feet (two per side), touching y = 0.
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 top = new Vector3(x, 0.13f, sz * 0.15f);
                    Vector3 foot = new Vector3(sx * 0.455f, 0.022f, sz * 0.215f);
                    AddBeam(mb, top, foot, BarT * 0.9f, BarT * 0.9f, Vector3.right, 0.004f);
                    // little foot pad
                    AddBeam(mb, foot + Vector3.down * 0.012f, foot + Vector3.up * 0.012f, BarT * 1.25f, BarT * 1.25f, Vector3.right);
                }

                // Side X-brace between the posts, on the outside of the cradle.
                float xo = x + sx * (BarT * 0.5f + 0.008f);
                AddBeam(mb, new Vector3(xo, 0.21f, -0.18f), new Vector3(xo, 0.62f, 0.18f), 0.022f, 0.034f, Vector3.right, 0.0f);
                AddBeam(mb, new Vector3(xo, 0.62f, -0.18f), new Vector3(xo, 0.21f, 0.18f), 0.022f, 0.034f, Vector3.right, 0.0f);
                AddRivet(mb, new Vector3(xo + sx * 0.012f, 0.415f, 0f), Vector3.right, 0.03f);
                // rivets where the brace meets the posts
                foreach (var pz in new[] { new Vector2(0.21f, -0.18f), new Vector2(0.62f, 0.18f), new Vector2(0.62f, -0.18f), new Vector2(0.21f, 0.18f) })
                    AddRivet(mb, new Vector3(xo + sx * 0.012f, pz.x, pz.y), Vector3.right, 0.022f);
            }

            // Two horizontal lower support crossbars connecting the cradles under the log bed.
            foreach (float sz in new[] { -1f, 1f })
            {
                float z = sz * 0.105f;
                AddBeam(mb, new Vector3(-CradleX, 0.115f, z), new Vector3(CradleX, 0.115f, z), BarT, BarT, Vector3.forward);
            }
            // Upper tie rails near the finials keep the silhouette sturdy (forged, not wire).
            foreach (float sz in new[] { -1f, 1f })
            {
                float z = sz * 0.222f;
                AddBeam(mb, new Vector3(-CradleX, 0.735f, z), new Vector3(CradleX, 0.735f, z), 0.034f, 0.034f, Vector3.forward);
            }

            // Decorative forged centre strap across the front and back, with rivets.
            foreach (float sz in new[] { -1f, 1f })
            {
                float z = sz * (0.105f + BarT * 0.5f + 0.006f);
                AddBeam(mb, new Vector3(0f, 0.035f, z), new Vector3(0f, 0.20f, z), 0.075f, 0.012f, Vector3.right);
                AddRivet(mb, new Vector3(0f, 0.075f, z + sz * 0.008f), Vector3.forward, 0.024f);
                AddRivet(mb, new Vector3(0f, 0.16f, z + sz * 0.008f), Vector3.forward, 0.024f);
            }
            // Centre floor strap joining the two crossbars underneath.
            AddBeam(mb, new Vector3(0f, 0.10f, -0.105f), new Vector3(0f, 0.10f, 0.105f), 0.07f, 0.018f, Vector3.right);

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
            int count = Mathf.Clamp(Mathf.CeilToInt(ratio * LogCount), 1, LogCount);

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
                        try { wv.Template = BuildWoodTemplate(prefab, name, out wv.Size); }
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
                        report.Append($" {name}={wv.Size.x:0.###}x{wv.Size.y:0.###}x{wv.Size.z:0.###}");
                    }
                    else report.Append($" {name}=fallback");
                    _woodVisuals[name] = wv;
                }
                if (maxLen <= 0.01f) return false;
                _refLen = maxLen; _refH = Mathf.Max(0.02f, maxH); _refD = Mathf.Max(0.02f, maxD);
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
            if (!Visuals.TryGetLocalBounds(vis, toRoot, out var b0)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            var pts = new List<Vector3>();
            bool havePts = CollectWoodPoints(vis, toRoot, pts);
            PrincipalAxes(havePts ? pts : null, b0, out var a0, out var a1, out var a2);
            // Long axis along the rack (X); the wider cross axis across the rack depth (Z), so logs lie flat.
            float e1 = ExtentAlong(havePts ? pts : null, b0, a1), e2 = ExtentAlong(havePts ? pts : null, b0, a2);
            Vector3 wide = e1 >= e2 ? a1 : a2;
            vis.transform.localRotation = FrameRotation(a0, wide, Vector3.right, Vector3.forward) * vis.transform.localRotation;
            toRoot = _templateRoot.transform.worldToLocalMatrix;
            if (!Visuals.TryGetLocalBounds(vis, toRoot, out var b)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            if (b.size.y > b.size.z * 1.15f)
            {
                vis.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * vis.transform.localRotation;
                if (!Visuals.TryGetLocalBounds(vis, toRoot, out b)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            }
            vis.transform.localPosition -= b.center;
            if (!Visuals.TryGetLocalBounds(vis, toRoot, out b)) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            size = b.size;
            if (size.x < 0.05f) { UnityEngine.Object.DestroyImmediate(vis); return null; }
            return vis;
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

        /// <summary>Scales every tier's frame, colliders and log layout to the measured 1:1 wood size and Visual Item Scale.</summary>
        internal static void ApplyHolderScale(bool force)
        {
            float mul = VisualMul();
            if (!force && Mathf.Abs(mul - _appliedMul) < 1e-4f && _appliedReady == _woodReady) return;
            _appliedMul = mul;
            _appliedReady = _woodReady;
            float sx = SX(mul), sy = SY(mul), sz = SZ(mul);
            var frame = _woodReady ? ScaledFrame(sx, sy, sz) : _baseFrameMesh;
            var layout = LogLayout();
            for (int h = _holders.Count - 1; h >= 0; h--)
            {
                var hp = _holders[h];
                if (hp.Root == null) { _holders.RemoveAt(h); continue; }
                try
                {
                    if (hp.Frame != null && frame != null) hp.Frame.sharedMesh = frame;
                    for (int k = 0; k < hp.Cols.Count; k++)
                    {
                        var bc = hp.Cols[k];
                        if (bc == null) continue;
                        var c = hp.ColCenters[k]; var s = hp.ColSizes[k];
                        if (_woodReady)
                        {
                            bc.center = new Vector3(c.x * sx, c.y * sy, c.z * sz);
                            bc.size = new Vector3(s.x * sx, s.y * sy, s.z * sz);
                        }
                        else { bc.center = c; bc.size = s; }
                    }
                    if (hp.Logs != null) ApplyLayout(hp, layout, mul);
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"Wood Holder: rescale failed: {e.Message}"); }
            }
            _layoutVersion++;
        }

        private static void ApplyLayout(HolderParts hp, List<LogPlacement> layout, float mul)
        {
            var logs = hp.Logs;
            for (int i = 0; i < logs.childCount && i < layout.Count; i++)
            {
                var slot = logs.GetChild(i);
                var L = layout[i];
                slot.localPosition = L.Pos;
                slot.localRotation = L.Rot;
                // Procedural fallback log, sized to the reference wood when vanilla sizes are known.
                var mf = slot.GetComponent<MeshFilter>();
                if (mf != null)
                {
                    float halfLen = _woodReady ? _refLen * 0.5f * mul : L.HalfLen;
                    float radius = _woodReady ? Mathf.Max(_refH, _refD) * 0.5f * mul : L.Radius;
                    mf.sharedMesh = BuildLogMesh(halfLen, radius, L.Seed);
                }
                for (int k = 0; k < slot.childCount; k++)
                {
                    var ch = slot.GetChild(k);
                    if (!ch.name.StartsWith(VisPrefix, StringComparison.Ordinal)) continue;
                    string type = ch.name.Substring(VisPrefix.Length);
                    if (_woodVisuals.TryGetValue(type, out var wv) && wv.Template != null)
                    {
                        ch.localPosition = wv.BasePos * mul;
                        ch.localRotation = wv.BaseRot;
                        ch.localScale = wv.BaseScale * mul;
                    }
                }
            }
        }

        private static void EnsureSlotVisual(Transform slot, string type, HolderParts hp, float mul)
        {
            if (!_woodReady || !_woodVisuals.TryGetValue(type, out var wv) || wv.Template == null) return;
            if (slot.Find(VisPrefix + type) != null) return;
            var vis = UnityEngine.Object.Instantiate(wv.Template, slot, false);
            vis.name = VisPrefix + type;
            vis.transform.localPosition = wv.BasePos * mul;
            vis.transform.localRotation = wv.BaseRot;
            vis.transform.localScale = wv.BaseScale * mul;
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
        }
    }

    [HarmonyPatch(typeof(Container), "Awake")]
    internal static class BronzeWoodHolder_Container_Awake
    {
        private static void Postfix(Container __instance)
        {
            try { __instance?.GetComponent<BronzeWoodHolderDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Bronze Wood Holder Container.Awake postfix failed (ignored): {e}"); }
        }
    }

    [HarmonyPatch(typeof(Container), "Load")]
    internal static class BronzeWoodHolder_Container_Load
    {
        private static void Postfix(Container __instance)
        {
            try { __instance?.GetComponent<BronzeWoodHolderDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Bronze Wood Holder Container.Load postfix failed (ignored): {e}"); }
        }
    }
}
