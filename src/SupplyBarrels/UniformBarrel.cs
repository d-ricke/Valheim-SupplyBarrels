using System;
using System.Collections.Generic;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// 0.0.23 uniform barrel: every specialized storage barrel (the 23 sb_barrel_* produce/substance barrels) gets the
    /// same open-top circular wooden barrel that fills a 1x1 m footprint, with 4 bottom-corner snap points at
    /// (+/-0.5, 0, +/-0.5) so 4 barrels tile a 2x2 m floor tile. The cloned base model (OdinsFoodBarrels' OH_Carrots,
    /// or the vanilla fallback) is hidden and its colliders disabled; prefab names, recipes, filters and containers stay.
    /// </summary>
    internal static class UniformBarrel
    {
        public const string BodyName = "sb_uniform_barrel";
        private const string ColliderName = "sb_uniform_barrel_collider";

        public const float Height = 1.00f;          // rim top
        public const float BaseRadius = 0.450f;     // 0.90 m across at the base
        public const float BellyRadius = 0.470f;    // 0.94 m across at the belly staves
        public const float HoopRadius = 0.480f;     // 0.96 m across at the iron hoops (widest point)
        public const float RimRadius = 0.450f;      // 0.90 m across at the rim
        public const float WallThickness = 0.040f;
        public const float InnerRadius = RimRadius - WallThickness; // 0.41 m inner opening radius
        public const float InnerFloorY = 0.80f;     // visible inside bottom, just under the fill
        public const float ColliderWidth = 0.94f;   // box collider, inside the 1x1 footprint
        public const float SnapHalf = 0.50f;
        private const int Segments = 32;
        private const int Staves = 16;

        private static Mesh _mesh;
        private static Material _wood, _iron;

        public static bool IsUniform(GameObject barrel) => barrel != null && barrel.transform.Find(BodyName) != null;

        public static void Apply(GameObject clone)
        {
            var root = clone.transform;

            // Source material and collider layer/tag from the base model.
            Material src = null, fallback = null;
            foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.transform.IsChildOf(root.Find(BodyName) ?? root) && r.gameObject.name == BodyName) continue;
                foreach (var mm in r.sharedMaterials ?? new Material[0])
                {
                    if (mm == null || mm.shader == null) continue;
                    if (fallback == null) fallback = mm;
                    if (src == null && mm.shader.name == "Custom/Piece") src = mm;
                }
            }
            if (src == null) src = fallback;
            int layer = clone.layer;
            string tag = clone.tag;
            foreach (var c in clone.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || c.isTrigger) continue;
                layer = c.gameObject.layer;
                tag = c.gameObject.tag;
                break;
            }

            // Hide the base barrel model (keep it in place so Container open/close references stay valid).
            int hidden = 0;
            foreach (var lg in clone.GetComponentsInChildren<LODGroup>(true)) if (lg != null) lg.enabled = false;
            foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (r.gameObject.name == BodyName) continue;
                r.forceRenderingOff = true;
                r.enabled = false;
                hidden++;
            }
            int disabledCols = 0;
            foreach (var c in clone.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || c.isTrigger) continue;
                if (c.gameObject.name == ColliderName) continue;
                c.enabled = false;
                disabledCols++;
            }
            foreach (var bh in clone.GetComponentsInChildren<Behaviour>(true))
            {
                if (bh == null) continue;
                string tn = bh.GetType().Name;
                if (tn == "Animation" || tn == "Animator") bh.enabled = false;
            }

            // Remove inherited snap points (direct children only count for Piece.GetSnapPoints, but clear nested too).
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

            // Never reuse the base model's material: OdinsFoodBarrels' OH_Carrots maps a packed multi-object atlas
            // (crates, lids, berries) onto its barrel, which showed up as chopped pictures on the staves.
            if (_wood == null) _wood = MakeMaterial(src, false, "sb_uniform_barrel_wood");
            if (_iron == null) _iron = MakeMaterial(src, true, "sb_uniform_barrel_iron");
            if (_mesh == null) _mesh = BuildMesh();

            var old = root.Find(BodyName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var body = new GameObject(BodyName);
            body.transform.SetParent(root, false);
            body.layer = layer;
            try { body.tag = tag; } catch (Exception) { }
            body.AddComponent<MeshFilter>().sharedMesh = _mesh;
            body.AddComponent<MeshRenderer>().sharedMaterials = new[] { _wood, _iron };

            int pieceLayer = LayerMask.NameToLayer("piece");
            var oldCol = root.Find(ColliderName);
            if (oldCol != null) UnityEngine.Object.DestroyImmediate(oldCol.gameObject);
            var cols = new GameObject(ColliderName);
            cols.transform.SetParent(root, false);
            cols.layer = pieceLayer >= 0 ? pieceLayer : layer;
            try { cols.tag = tag; } catch (Exception) { }
            var bc = cols.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, Height * 0.5f, 0f);
            bc.size = new Vector3(ColliderWidth, Height, ColliderWidth);
            bc.isTrigger = false;

            AddSnapPoints(root);

            var piece = clone.GetComponent<Piece>();
            if (piece != null)
            {
                // Behave like a floor chest: rests on and snaps onto floor tiles.
                piece.m_notOnFloor = false;
                piece.m_inCeilingOnly = false;
                piece.m_groundPiece = false;
                piece.m_groundOnly = false;
                piece.m_notOnWood = false;
                piece.m_noClipping = false;
                piece.m_clipEverything = false;
                piece.m_clipGround = false;
            }

            int snaps = 0;
            foreach (Transform ch in root) { try { if (ch.CompareTag("snappoint")) snaps++; } catch (Exception) { } }
            Plugin.Log?.LogInfo($"SupplyBarrels: {clone.name} uniform 1x1 barrel: hid {hidden} base renderers, disabled {disabledCols} base colliders, " +
                                $"removed {removedSnaps} inherited snap points, snap points {snaps}, height {Height:0.##}, hoop diameter {HoopRadius * 2f:0.##}.");
            WearGuard.Sync(clone);
        }

        private static void AddSnapPoints(Transform root)
        {
            // Same convention as IngotPallet: 4 inactive bottom-corner children tagged "snappoint".
            var pts = new (string name, Vector3 pos)[]
            {
                ("snap_corner_fl", new Vector3(-SnapHalf, 0f, -SnapHalf)),
                ("snap_corner_fr", new Vector3(SnapHalf, 0f, -SnapHalf)),
                ("snap_corner_bl", new Vector3(-SnapHalf, 0f, SnapHalf)),
                ("snap_corner_br", new Vector3(SnapHalf, 0f, SnapHalf)),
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
                catch (Exception e) { Plugin.Log?.LogWarning($"Uniform barrel: could not tag {p.name} as snappoint: {e.Message}"); }
                go.SetActive(false);
            }
        }

        private const int TexSize = 128;

        /// <summary>
        /// Clean procedural materials in the same style as the Ingot Pallet / Weapon Racks (which look right in game):
        /// Custom/Piece shader copied from the base only for its shader, every texture slot replaced by our own
        /// tileable texture. Wood: weathered medium oak, darkened and desaturated from fresh-cut blonde so it sits
        /// with vanilla timber while the charcoal stencil still reads clearly.
        /// Iron: dark forged iron for the hoops.
        /// </summary>
        private static Material MakeMaterial(Material src, bool iron, string name)
        {
            Material m = null;
            if (src != null && src.shader != null && src.shader.name == "Custom/Piece") m = new Material(src);
            if (m == null)
            {
                var sh = Shader.Find("Custom/Piece");
                if (sh != null) m = new Material(sh);
                else if (src != null) m = new Material(src);
            }
            if (m == null) m = new Material(Shader.Find("Standard"));
            m.name = name;

            var alb = new Color32[TexSize * TexSize];
            var hgt = new float[TexSize * TexSize];
            for (int y = 0; y < TexSize; y++)
                for (int x = 0; x < TexSize; x++)
                {
                    int idx = y * TexSize + x;
                    float u = (x + 0.5f) / TexSize, v = (y + 0.5f) / TexSize;
                    float grain = Hash01(x, y, 77);
                    if (!iron)
                    {
                        // grain lines run along v (v = height on the staves)
                        float lines = Noise(u, v, 22, 3, 5);
                        float fine = Noise(u, v, 40, 6, 9);
                        float weather = Noise(u, v, 7, 5, 19);
                        float streak = Mathf.Abs(Mathf.Sin((u * 22f + lines * 1.6f) * Mathf.PI));
                        float t = 0.58f + 0.18f * lines + 0.08f * fine - 0.14f * Mathf.Pow(1f - streak, 6f);
                        t -= 0.08f * weather;
                        if (Hash01(x, y / 2, 31) > 0.975f) t -= 0.16f;
                        // Aged oak: lower, greyer values than the 0.0.23 blonde stave tint.
                        float r = 142f * t + 28f;
                        float g = 108f * t + 24f;
                        float b = 76f * t + 20f;
                        float grey = (r + g + b) / 3f;
                        r = Mathf.Lerp(r, grey, 0.16f);
                        g = Mathf.Lerp(g, grey, 0.16f);
                        b = Mathf.Lerp(b, grey, 0.10f);
                        alb[idx] = CB(r, g, b);
                        hgt[idx] = t + 0.05f * grain;
                    }
                    else
                    {
                        float d = Dent(u, v, 13);
                        float t = 0.7f + 0.2f * d + 0.08f * grain;
                        alb[idx] = CB(62f * t, 62f * t, 66f * t);
                        hgt[idx] = 0.5f + 0.4f * d;
                    }
                }
            SetTex(m, "_MainTex", MakeTex(name, alb, false));
            SetTex(m, "_BumpMap", MakeTex(name + "_normal", NormalFromHeight(hgt, iron ? 2.0f : 1.4f), true));
            foreach (var slot in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex", "_EmissionMap", "_MossTex", "_DetailAlbedoMap" })
                SetTex(m, slot, null);
            Color tint = iron ? Color.white : new Color(0.90f, 0.86f, 0.80f, 1f);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            float gloss = iron ? 0.32f : 0.12f;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", iron ? 0.55f : 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.7f);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            foreach (var p in new[] { "_Cutoff", "_Moss", "_MossAmount", "_Wear", "_Snow", "_SnowAmount" })
                if (m.HasProperty(p)) m.SetFloat(p, 0f);
            foreach (var k in new[] { "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON", "_METALLICGLOSSMAP", "_SPECGLOSSMAP", "_EMISSION" }) m.DisableKeyword(k);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            Plugin.Log?.LogInfo($"SupplyBarrels: uniform barrel {(iron ? "iron" : "wood")} material '{name}' built with its own tileable texture (shader {m.shader?.name}, base material {src?.name ?? "none"} not reused).");
            return m;
        }

        private static void SetTex(Material m, string slot, Texture tex)
        {
            try { if (m.HasProperty(slot)) m.SetTexture(slot, tex); } catch (Exception) { }
        }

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

        /// <summary>Tileable value noise with px/py lattice cells across the texture.</summary>
        private static float Noise(float u, float v, int px, int py, int seed)
        {
            float x = u * px, y = v * py;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Fade(x - x0), fy = Fade(y - y0);
            float a = Mathf.Lerp(Hash01(Mod(x0, px), Mod(y0, py), seed), Hash01(Mod(x0 + 1, px), Mod(y0, py), seed), fx);
            float b = Mathf.Lerp(Hash01(Mod(x0, px), Mod(y0 + 1, py), seed), Hash01(Mod(x0 + 1, px), Mod(y0 + 1, py), seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        private static float Dent(float u, float v, int seed)
        {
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

        private static Color32 CB(float r, float g, float b) =>
            new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255), 255);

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

        // ------------------------------------------------------------------ mesh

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
            public void Quad(int sub, int a, int b, int c, int d, Vector3 want) { Tri(sub, a, b, c, want); Tri(sub, a, c, d, want); }
            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, UV);
                var cols = new Color[V.Count];
                for (int k = 0; k < cols.Length; k++) cols[k] = Color.white;
                m.colors = cols;
                m.subMeshCount = 2;
                m.SetTriangles(T[0], 0); m.SetTriangles(T[1], 1);
                m.RecalculateBounds(); m.RecalculateTangents();
                return m;
            }
        }

        /// <summary>Outer stave radius at height y (belly bulge).</summary>
        private static float OuterR(float y)
        {
            float t = Mathf.Clamp01(y / Height);
            float bulge = Mathf.Sin(t * Mathf.PI);           // 0 at base and rim, 1 at mid
            float end = Mathf.Lerp(BaseRadius, RimRadius, t);
            return end + (BellyRadius - (BaseRadius + RimRadius) * 0.5f) * bulge;
        }

        private static Vector3 Dir(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));

        /// <summary>Flat-shaded quad between two angles at (y0, r0) and (y1, r1); radial sign +1 outward, -1 inward.</summary>
        private static void Side(MB mb, int sub, float a0, float a1, float y0, float r0, float y1, float r1, float sign, float uScale)
        {
            Vector3 d0 = Dir(a0), d1 = Dir(a1);
            Vector3 p00 = d0 * r0 + Vector3.up * y0, p10 = d1 * r0 + Vector3.up * y0;
            Vector3 p11 = d1 * r1 + Vector3.up * y1, p01 = d0 * r1 + Vector3.up * y1;
            Vector3 n = Vector3.Cross(p10 - p00, p01 - p00);
            Vector3 radial = (d0 + d1) * sign;
            if (Vector3.Dot(n, radial) < 0f) n = -n;
            // slope correction: face normal tilted by the profile slope
            n = n.normalized;
            float u0 = a0 / (2f * Mathf.PI) * uScale, u1 = a1 / (2f * Mathf.PI) * uScale;
            int i0 = mb.Add(p00, n, new Vector2(u0, y0 * 1.5f));
            int i1 = mb.Add(p10, n, new Vector2(u1, y0 * 1.5f));
            int i2 = mb.Add(p11, n, new Vector2(u1, y1 * 1.5f));
            int i3 = mb.Add(p01, n, new Vector2(u0, y1 * 1.5f));
            mb.Quad(sub, i0, i1, i2, i3, n);
        }

        private static void Ring(MB mb, int sub, float a0, float a1, float y, float rIn, float rOut, bool up)
        {
            Vector3 d0 = Dir(a0), d1 = Dir(a1);
            Vector3 n = up ? Vector3.up : Vector3.down;
            Vector3 p0 = d0 * rIn + Vector3.up * y, p1 = d1 * rIn + Vector3.up * y;
            Vector3 p2 = d1 * rOut + Vector3.up * y, p3 = d0 * rOut + Vector3.up * y;
            int i0 = mb.Add(p0, n, new Vector2(p0.x, p0.z) * 1.5f);
            int i1 = mb.Add(p1, n, new Vector2(p1.x, p1.z) * 1.5f);
            int i2 = mb.Add(p2, n, new Vector2(p2.x, p2.z) * 1.5f);
            int i3 = mb.Add(p3, n, new Vector2(p3.x, p3.z) * 1.5f);
            mb.Quad(sub, i0, i1, i2, i3, n);
        }

        private static void Disc(MB mb, int sub, float y, float r, bool up)
        {
            Vector3 n = up ? Vector3.up : Vector3.down;
            int c = mb.Add(Vector3.up * y, n, Vector2.zero);
            for (int k = 0; k < Segments; k++)
            {
                float a0 = 2f * Mathf.PI * k / Segments, a1 = 2f * Mathf.PI * (k + 1) / Segments;
                Vector3 p0 = Dir(a0) * r + Vector3.up * y, p1 = Dir(a1) * r + Vector3.up * y;
                int i0 = mb.Add(p0, n, new Vector2(p0.x, p0.z) * 1.5f);
                int i1 = mb.Add(p1, n, new Vector2(p1.x, p1.z) * 1.5f);
                mb.Tri(sub, c, i0, i1, n);
            }
        }

        private static Mesh BuildMesh()
        {
            var mb = new MB();
            const float uvScale = 3f;
            // Vertical profile samples for the staves.
            float[] ys = { 0f, 0.12f, 0.30f, 0.50f, 0.70f, 0.88f, Height };
            float groove = 0.004f; // stave seam inset

            for (int s = 0; s < Staves; s++)
            {
                float a0 = 2f * Mathf.PI * s / Staves, a1 = 2f * Mathf.PI * (s + 1) / Staves;
                float seam = 0.012f; // angular half-width of the seam strip
                // main stave face, slightly proud of the seams
                for (int j = 0; j < ys.Length - 1; j++)
                {
                    float y0 = ys[j], y1 = ys[j + 1];
                    Side(mb, 0, a0 + seam, a1 - seam, y0, OuterR(y0), y1, OuterR(y1), +1f, uvScale);
                    // seam strips on both sides
                    Side(mb, 0, a0, a0 + seam, y0, OuterR(y0) - groove, y1, OuterR(y1) - groove, +1f, uvScale);
                    Side(mb, 0, a1 - seam, a1, y0, OuterR(y0) - groove, y1, OuterR(y1) - groove, +1f, uvScale);
                    // inner wall (from inner floor up to rim)
                    if (y1 > InnerFloorY)
                    {
                        float iy0 = Mathf.Max(y0, InnerFloorY);
                        Side(mb, 0, a0, a1, iy0, OuterR(iy0) - WallThickness, y1, OuterR(y1) - WallThickness, -1f, uvScale);
                    }
                }
                // top rim annulus
                Ring(mb, 0, a0, a1, Height, OuterR(Height) - WallThickness, OuterR(Height), true);
                // underside
            }
            Disc(mb, 0, 0f, BaseRadius, false);
            Disc(mb, 0, InnerFloorY, OuterR(InnerFloorY) - WallThickness + 0.002f, true);

            // Three iron hoops: bottom, belly, top. Each is a band standing proud of the staves.
            float[][] hoops = { new[] { 0.07f, 0.15f }, new[] { 0.455f, 0.545f }, new[] { 0.85f, 0.93f } };
            const float hoopT = 0.010f;
            foreach (var h in hoops)
            {
                float yb = h[0], yt = h[1];
                float rb = Mathf.Max(OuterR(yb), OuterR(yt)) + hoopT;
                rb = Mathf.Min(rb + 0.004f, HoopRadius);
                for (int k = 0; k < Segments; k++)
                {
                    float a0 = 2f * Mathf.PI * k / Segments, a1 = 2f * Mathf.PI * (k + 1) / Segments;
                    Side(mb, 1, a0, a1, yb, rb, yt, rb, +1f, uvScale);
                    Ring(mb, 1, a0, a1, yt, OuterR(yt) - 0.002f, rb, true);
                    Ring(mb, 1, a0, a1, yb, OuterR(yb) - 0.002f, rb, false);
                }
            }
            return mb.Build(BodyName);
        }
    }
}
