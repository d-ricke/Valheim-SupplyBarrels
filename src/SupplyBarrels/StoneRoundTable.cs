using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// Stone Round Table (sb_stone_round_table): a piece_table_round clone scaled to 1.30x radius (X/Z only, normal
    /// height), re-skinned with a generated procedural carved-stone texture (single continuous slab) on clones of its own materials, weapons only, 4x3 container (12 slots). Its display (see
    /// BanquetTableVisuals.RefreshStone) expands every stored stack by m_stack and lays up to 12 weapons out radially on
    /// 12 fixed clock-face positions (every 30 degrees, 12 o'clock first, clockwise, in container slot order), handles
    /// toward the rim, tips toward the centre.
    /// </summary>
    internal static class StoneRoundTable
    {
        public const string Prefab = "sb_stone_round_table";
        public const float RadiusScale = 1.30f;
        public const int MaxWeapons = 12;


        public static bool IsStone(BarrelRuntime rt) => rt?.Def != null && rt.Def.Prefab == Prefab;

        public static bool IsWeapon(ItemDrop.ItemData item)
        {
            if (item?.m_shared == null) return false;
            var t = item.m_shared.m_itemType;
            return t == ItemDrop.ItemData.ItemType.OneHandedWeapon
                || t == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                || t == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft
                || t == ItemDrop.ItemData.ItemType.Bow
                || IsDisplayTool(item);
        }

        private static readonly string[] DisplayToolNames = { "hammer", "hoe", "pitchfork", "cultivator" };

        /// <summary>
        /// Hammers, hoes, cultivators and pitchforks (vanilla Hammer, Hoe, Cultivator, plus modded ones) may also be
        /// laid on the Stone Round Table. Matched by the prefab name or m_shared.m_name, case-insensitive, whatever the item type.
        /// </summary>
        private static bool IsDisplayTool(ItemDrop.ItemData item)
        {
            string prefab = BarrelLookup.ItemPrefabName(item) ?? "";
            string shared = item.m_shared?.m_name ?? "";
            foreach (var k in DisplayToolNames)
                if (prefab.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0
                    || shared.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        private static GameObject FindPrefabAsset(string name)
        {
            var go = PrefabManager.Instance.GetPrefab(name);
            if (go != null) return go;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<GameObject>())
                    if (c != null && c.name == name && !c.scene.IsValid()) return c;
            }
            catch (Exception) { }
            return null;
        }

        public const string GeometryName = "TableGeometry";

        /// <summary>
        /// Scales the cloned table 1.30x in world X and Z (radius), leaving world Y (height) alone, by moving every
        /// original child of the cloned piece_table_round under a new identity-rotation wrapper "TableGeometry" and
        /// scaling that wrapper (1.30, 1, 1.30).
        ///
        /// Why a wrapper: Valheim's table meshes are exported from Blender with a -90 degree X rotation on the mesh
        /// objects, so a mesh child's local Y/Z are not world Y/Z. The previous version multiplied each direct child's
        /// localScale by (1.30, 1, 1.30); on a -90 deg X child that scaled world X and world Y (height) and left world Z
        /// (depth) alone, which turned the circle into an oval and stretched the X-legs straight up through the tabletop.
        /// The wrapper has no rotation, so its local axes are the root's axes and the scale is correct in world space
        /// whatever rotation the children have. Children keep their exact original localPosition/localRotation/localScale
        /// (SetParent with worldPositionStays: false), and Unity object references (WearNTear m_new/m_worn/m_broken,
        /// LODGroup renderers, etc.) are unaffected by reparenting.
        /// Called before BanquetTableVisuals.PreparePrefab adds the display holder, so the holder stays a direct child of
        /// the root at unit scale and displayed weapons keep their 1.0x size.
        /// </summary>
        public static void ScaleRadius(GameObject clone)
        {
            float s = RadiusScale;
            var root = clone.transform;
            // Root-level colliders/meshes (rare): scale those components directly instead of the root transform, so the
            // display holder added under the root keeps unit scale and weapons stay at 1.0x.
            foreach (var bc in clone.GetComponents<BoxCollider>())
            {
                bc.center = new Vector3(bc.center.x * s, bc.center.y, bc.center.z * s);
                bc.size = new Vector3(bc.size.x * s, bc.size.y, bc.size.z * s);
            }
            foreach (var cc in clone.GetComponents<CapsuleCollider>())
            {
                cc.center = new Vector3(cc.center.x * s, cc.center.y, cc.center.z * s);
                if (cc.direction != 1) cc.height *= s;
                cc.radius *= s;
            }
            if (clone.GetComponent<MeshFilter>() != null || clone.GetComponent<MeshRenderer>() != null)
                Plugin.Log?.LogWarning("Stone Round Table: the base table has a mesh on its root; that part is not scaled.");

            if (root.Find(GeometryName) != null)
            {
                Plugin.Log?.LogWarning("Stone Round Table: geometry wrapper already present; not scaling again.");
                return;
            }

            var wrapper = new GameObject(GeometryName);
            wrapper.layer = clone.layer;
            var wt = wrapper.transform;
            wt.SetParent(root, false);
            wt.localPosition = Vector3.zero;
            wt.localRotation = Quaternion.identity;
            wt.localScale = Vector3.one;

            // Snapshot first: reparenting changes root.childCount while iterating.
            var kids = new List<Transform>();
            var rotInfo = new List<string>();
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c == wt || c.name == BanquetTableVisuals.HolderName) continue;
                kids.Add(c);
                var e = c.localEulerAngles;
                rotInfo.Add($"{c.name} rot({e.x:0.#},{e.y:0.#},{e.z:0.#}) scale({c.localScale.x:0.##},{c.localScale.y:0.##},{c.localScale.z:0.##})");
            }
            foreach (var c in kids) c.SetParent(wt, false);

            wt.localScale = new Vector3(s, 1f, s);
            Plugin.Log?.LogInfo($"Stone Round Table: moved {kids.Count} children under {GeometryName} scaled ({s:0.##}, 1, {s:0.##}); " +
                                $"original children: {string.Join("; ", rotInfo)}");
        }

        /// <summary>Logs the clone's WearNTear state references and whether they are active (diagnostics only).</summary>
        private static void LogWearStates(GameObject clone, string when)
        {
            try
            {
                var wnt = clone.GetComponent<WearNTear>();
                if (wnt == null) { Plugin.Log?.LogInfo($"Stone Round Table: no WearNTear on clone ({when})."); return; }
                string D(GameObject g) => g == null ? "null" : $"{g.name} activeSelf={g.activeSelf}";
                Plugin.Log?.LogInfo($"Stone Round Table wear states ({when}): new={D(wnt.m_new)} worn={D(wnt.m_worn)} broken={D(wnt.m_broken)}");
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Stone Round Table: wear state log failed: {e.Message}"); }
        }

        private static string DescribeMaterial(Material m)
        {
            try
            {
                string kw = string.Join(",", m.shaderKeywords ?? new string[0]);
                string extra = "";
                if (m.HasProperty("_Mode")) extra += $" mode={m.GetFloat("_Mode")}";
                if (m.HasProperty("_Cutoff")) extra += $" cutoff={m.GetFloat("_Cutoff"):0.###}";
                if (m.HasProperty("_Cull")) extra += $" cull={m.GetFloat("_Cull")}";
                if (m.HasProperty("_Color")) extra += $" colorA={m.GetColor("_Color").a:0.##}";
                return $"'{m.name}' shader={(m.shader != null ? m.shader.name : "null")} queue={m.renderQueue} keywords=[{kw}]{extra}";
            }
            catch (Exception e) { return $"'{m?.name}' (describe failed: {e.Message})"; }
        }

        // Private stone-textured copies of the table's OWN materials, keyed by the original material.
        private static readonly Dictionary<Material, Material> _stoneClones = new Dictionary<Material, Material>();
        private static bool _textureLogged;

        private static void ZeroIfPresent(Material m, params string[] props)
        {
            foreach (var p in props) if (m.HasProperty(p)) m.SetFloat(p, 0f);
        }

        // =====================================================================================
        // Procedural granite (64x64, bilinear filtered) + matching height-derived normal map
        // =====================================================================================
        // The previous 256x256 bilinear blue-slate texture is gone. This is a 64x64 tileable Valheim-style pixel-art
        // granite in slightly darkened warm-neutral greys, bilinear filtered for a soft painterly stone look.
        // The UVs on the new stone meshes are world scaled (UvScale tiles per metre), so one tile covers 1/0.55 = 1.82 m
        // and the pixels are the same size as the stone floor tiles under the table. No mortar lines or block grid.

        private const int StoneTexSize = 64;
        public const float UvScale = 0.55f;
        private static Texture2D _carvedStoneTex;
        private static Texture2D _stoneNormalTex;

        private static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }

        private static float Hash01i(int x, int y, int seed)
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

        /// <summary>Tileable value noise; u,v in texture turns (0..1), lattice of period x period cells.</summary>
        private static float VNoise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Fade(x - x0), fy = Fade(y - y0);
            int xa = Mod(x0, period), xb = Mod(x0 + 1, period);
            int ya = Mod(y0, period), yb = Mod(y0 + 1, period);
            float a = Mathf.Lerp(Hash01i(xa, ya, seed), Hash01i(xb, ya, seed), fx);
            float b = Mathf.Lerp(Hash01i(xa, yb, seed), Hash01i(xb, yb, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        /// <summary>Low-frequency tileable blobs (2-3 octaves), roughly 0..1.</summary>
        private static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += VNoise(u, v, period, seed + o * 17) * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / norm;
        }

        // Same warm-neutral granite hues as before, darkened by about 19% (polish pass).
        private static readonly float[][] Palette =
        {
            new[] {  70f,  71f,  70f },   // 0 cool pitted pockets
            new[] {  84f,  84f,  81f },   // 1 dark stone
            new[] {  96f,  95f,  91f },   // 2
            new[] { 105f, 103f,  98f },   // 3 base mid-stone
            new[] { 115f, 112f, 106f },   // 4
            new[] { 125f, 121f, 113f },   // 5 warm weathered
            new[] { 136f, 131f, 121f },   // 6 warm mineral highlight
        };

        private static void BuildStonePixels(out Color32[] albedo, out Color32[] normal, out string stats)
        {
            int n = StoneTexSize;
            var tone = new float[n * n];
            var warm = new float[n * n];
            var h = new float[n * n];
            for (int y = 0; y < n; y++)
            {
                float v = (y + 0.5f) / n;
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n;
                    // broad weathered patches (tileable, slightly warped)
                    float wu = u + (VNoise(u, v, 2, 11) - 0.5f) * 0.12f;
                    float wv = v + (VNoise(u, v, 2, 29) - 0.5f) * 0.12f;
                    float broad = Fbm(wu, wv, 3, 3, 3);
                    float mid = VNoise(u, v, 8, 7);
                    float warmPatch = Fbm(u, v, 4, 2, 21);
                    float g1 = Hash01i(x, y, 101);      // per-pixel grit
                    float g2 = Hash01i(x, y, 202);
                    float pit = Hash01i(x / 2, y / 2, 303); // 2x2 pits / clusters

                    float t = 3.0f + (broad - 0.5f) * 3.4f + (mid - 0.5f) * 1.4f + (g1 - 0.5f) * 0.7f;
                    // softened 1-pixel mineral grit (about 45% gentler)
                    if (g2 > 0.93f) t += 0.7f;
                    else if (g2 < 0.06f) t -= 0.65f;
                    // shallow stone pits (gentler)
                    bool isPit = pit < 0.07f && g1 < 0.6f;
                    if (isPit) t -= 0.85f;
                    tone[y * n + x] = t;
                    warm[y * n + x] = warmPatch;

                    float hh = 0.55f + (broad - 0.5f) * 0.25f + (mid - 0.5f) * 0.15f + (g1 - 0.5f) * 0.16f;
                    if (g2 > 0.93f) hh += 0.13f; else if (g2 < 0.06f) hh -= 0.11f;
                    if (isPit) hh -= 0.24f;
                    h[y * n + x] = hh;
                }
            }

            albedo = new Color32[n * n];
            int minC = 255, maxC = 0; long sumR = 0, sumG = 0, sumB = 0;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    int q = Mathf.Clamp(Mathf.RoundToInt(tone[idx]), 0, 6);
                    var p = Palette[q];
                    float r = p[0], g = p[1], b = p[2];
                    // subtle warm ochre/taupe variation in some patches
                    float w = Mathf.Clamp01((warm[idx] - 0.5f) * 2.2f) * 0.35f;
                    r = Mathf.Lerp(r, r + 8f, w); g = Mathf.Lerp(g, g + 2f, w); b = Mathf.Lerp(b, b - 8f, w);
                    // a few light mineral flecks and dark feldspar flecks
                    float f = Hash01i(x, y, 404);
                    if (f > 0.975f) { r = 136f; g = 131f; b = 121f; }
                    else if (f < 0.02f) { r = 73f; g = 74f; b = 71f; }
                    byte rb = (byte)Mathf.Clamp(Mathf.RoundToInt(r), 64, 140);
                    byte gb = (byte)Mathf.Clamp(Mathf.RoundToInt(g), 66, 136);
                    byte bb = (byte)Mathf.Clamp(Mathf.RoundToInt(b), 64, 130);
                    albedo[idx] = new Color32(rb, gb, bb, 255);
                    minC = Mathf.Min(minC, Mathf.Min(rb, Mathf.Min(gb, bb)));
                    maxC = Mathf.Max(maxC, Mathf.Max(rb, gb, bb));
                    sumR += rb; sumG += gb; sumB += bb;
                }

            // Height-derived tangent-space normal map (central differences, wrapping).
            normal = new Color32[n * n];
            const float strength = 1.0f;
            float maxTilt = 0f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float hl = h[y * n + Mod(x - 1, n)], hr = h[y * n + Mod(x + 1, n)];
                    float hd = h[Mod(y - 1, n) * n + x], hu = h[Mod(y + 1, n) * n + x];
                    float dx = (hr - hl) * 0.5f * strength;
                    float dy = (hu - hd) * 0.5f * strength;
                    var nv = new Vector3(-dx, -dy, 1f).normalized;
                    byte rr = (byte)Mathf.RoundToInt((nv.x * 0.5f + 0.5f) * 255f);
                    byte gg = (byte)Mathf.RoundToInt((nv.y * 0.5f + 0.5f) * 255f);
                    byte bbb = (byte)Mathf.RoundToInt((nv.z * 0.5f + 0.5f) * 255f);
                    // r = a = nx : correct for both DXT5nm (reads a,g) and RGB (reads r,g,b) unpacking.
                    normal[y * n + x] = new Color32(rr, gg, bbb, rr);
                    maxTilt = Mathf.Max(maxTilt, Mathf.Acos(Mathf.Clamp01(nv.z)) * Mathf.Rad2Deg);
                }
            int cnt = n * n;
            stats = $"{n}x{n} bilinear-filtered granite, channel range {minC}..{maxC}, mean RGB ({sumR / cnt},{sumG / cnt},{sumB / cnt}), normal max tilt {maxTilt:0.#} deg";
        }

        private static void GetStoneTextures()
        {
            if (_carvedStoneTex != null && _stoneNormalTex != null) return;
            BuildStonePixels(out var alb, out var nrm, out var stats);
            int n = StoneTexSize;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, false)
            {
                name = "sb_pixel_granite",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 1,
            };
            tex.SetPixels32(alb);
            tex.Apply(true, false);
            _carvedStoneTex = tex;

            var ntex = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
            {
                name = "sb_pixel_granite_normal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 1,
            };
            ntex.SetPixels32(nrm);
            ntex.Apply(true, false);
            _stoneNormalTex = ntex;
            if (!_textureLogged)
            {
                _textureLogged = true;
                Plugin.Log?.LogInfo($"Stone Round Table: generated {stats}; normal map encoded r=a=nx, g=ny, b=nz.");
            }
        }

        /// <summary>True if the material's shader declares this texture property as 2D (or the shader can't tell us).</summary>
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

        private static string TexName(Material m, string p)
        {
            try { var t = m.GetTexture(p); return t == null ? "null" : t.name; } catch (Exception) { return "?"; }
        }

        /// <summary>
        /// Makes a stone-textured copy of one of piece_table_round's own materials (keeps its shader and keywords).
        /// Colour slots get the pixel-art granite, normal/bump slots the matching height-derived normal map,
        /// metallic/gloss maps are cleared.
        /// </summary>
        private static Material MakeStoneClone(Material orig)
        {
            if (_stoneClones.TryGetValue(orig, out var cached) && cached != null) return cached;
            var m = new Material(orig) { name = (orig.name ?? "table") + "_sb_stone" };
            GetStoneTextures();

            // Only touch known 2D slots. Never iterate GetTexturePropertyNames(): Valheim/Snow Mesh (snow cover on
            // pieces) has a 3D texture property _OffsetNoise, and assigning a 2D texture to it logs
            // "Error assigning 2D texture to 3D texture property '_OffsetNoise': Dimensions must match".
            var report = new List<string>();
            void SetIf2D(string slot, Texture tex, string label)
            {
                if (!m.HasProperty(slot)) return;
                if (!Is2DShaderProperty(m, slot)) { report.Add(slot + ":skipped(not 2D)"); return; }
                string before = TexName(m, slot);
                m.SetTexture(slot, tex);
                m.SetTextureScale(slot, Vector2.one);
                m.SetTextureOffset(slot, Vector2.zero);
                report.Add(slot + ":" + before + "->" + label);
            }
            SetIf2D("_MainTex", _carvedStoneTex, "pixelGranite");
            SetIf2D("_BumpMap", _stoneNormalTex, "graniteNormal");
            foreach (var slot in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex" })
                SetIf2D(slot, null, "null");

            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.35f);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            m.DisableKeyword("_METALLICGLOSSMAP");
            m.DisableKeyword("_SPECGLOSSMAP");

            // Opaque, no cutout/blend, no moss/wear/snow overlays.
            ZeroIfPresent(m, "_Cutoff", "_Moss", "_MossAmount", "_Wear", "_Snow", "_SnowAmount");
            foreach (var k in new[] { "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON" }) m.DisableKeyword(k);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;

            _stoneClones[orig] = m;
            Plugin.Log?.LogInfo($"Stone Round Table: original {DescribeMaterial(orig)} -> stone clone {DescribeMaterial(m)} " +
                                $"textures=[{string.Join(", ", report)}] color={(m.HasProperty("_Color") ? m.GetColor("_Color").ToString() : "n/a")}");
            return m;
        }


        // =====================================================================================
        // Single-slab beveled stone disc + carved octagonal stone pedestal
        // =====================================================================================

        public const string SlabName = "StoneSlabTop";
        public const string PedestalName = "StonePedestal";
        private const int SlabSides = 32;
        private const float BevelInset = 0.025f;
        private const float BevelDrop = 0.025f;
        private const float EdgeHeight = 0.09f;
        private static bool _geometryBuilt;
        private static Mesh _slabMesh;     // kept alive so no unused-asset cleanup can drop the procedural meshes
        private static Mesh _pedestalMesh;

        private sealed class MeshBuilder
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            public int Add(Vector3 p, Vector3 n, Vector2 uv) { V.Add(p); N.Add(n.normalized); UV.Add(uv); return V.Count - 1; }

            /// <summary>Adds triangle a,b,c, flipped if needed so its geometric normal points along 'want'.</summary>
            public void Tri(int a, int b, int c, Vector3 want)
            {
                Vector3 fn = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (Vector3.Dot(fn, want) < 0f) { int t = b; b = c; c = t; }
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
                for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
                m.colors = cols;
                m.SetTriangles(T, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        private static Vector3 Ring(float radius, float ang, float y) => new Vector3(Mathf.Cos(ang) * radius, y, Mathf.Sin(ang) * radius);
        private static Vector2 PlanarUV(Vector3 p) => new Vector2(p.x * UvScale, p.z * UvScale);

        /// <summary>Flat cap (fan) at height y, radius r, facing up or down, planar UVs.</summary>
        private static void AddCap(MeshBuilder mb, int sides, float r, float y, bool up, float phase)
        {
            Vector3 n = up ? Vector3.up : Vector3.down;
            int c = mb.Add(new Vector3(0f, y, 0f), n, new Vector2(0f, 0f));
            int first = mb.V.Count;
            for (int i = 0; i < sides; i++)
            {
                var p = Ring(r, phase + i * Mathf.PI * 2f / sides, y);
                mb.Add(p, n, PlanarUV(p));
            }
            for (int i = 0; i < sides; i++)
                mb.Tri(c, first + i, first + (i + 1) % sides, n);
        }

        /// <summary>
        /// Band between ring (r0,y0) and ring (r1,y1) with outward normals. Cylindrical UVs: u along arc length at the
        /// outer radius, v by height, both times UvScale. Flat shaded per segment when faceted (octagon), smooth otherwise.
        /// </summary>
        private static void AddBand(MeshBuilder mb, int sides, float r0, float y0, float r1, float y1, float phase, bool faceted)
        {
            float uOuter = Mathf.Max(r0, r1);
            float perim = 2f * Mathf.PI * uOuter;
            for (int i = 0; i < sides; i++)
            {
                float a0 = phase + i * Mathf.PI * 2f / sides;
                float a1 = phase + (i + 1) * Mathf.PI * 2f / sides;
                Vector3 p00 = Ring(r0, a0, y0), p01 = Ring(r0, a1, y0);
                Vector3 p10 = Ring(r1, a0, y1), p11 = Ring(r1, a1, y1);
                // face normal from geometry
                Vector3 fn = Vector3.Cross(p01 - p00, p10 - p00);
                Vector3 mid = (p00 + p01 + p10 + p11) * 0.25f;
                Vector3 outward = new Vector3(mid.x, 0f, mid.z);
                if (Vector3.Dot(fn, outward) < 0f && Mathf.Abs(Vector3.Dot(fn, outward)) > 1e-9f) fn = -fn;
                if (outward.sqrMagnitude < 1e-10f || fn.sqrMagnitude < 1e-12f) fn = outward.sqrMagnitude > 1e-10f ? outward : Vector3.up;
                // smooth: per-vertex radial direction tilted by the profile slope
                float dy = y0 - y1;           // positive when ring0 is above ring1
                float dr = r1 - r0;           // positive when lower ring is wider
                float nlen = Mathf.Sqrt(dy * dy + dr * dr);
                float nyv = nlen > 1e-6f ? dr / nlen : 0f;
                float nrv = nlen > 1e-6f ? dy / nlen : 1f;
                if (y1 > y0) { nyv = -nyv; }  // band going upward: tilt normal accordingly (not used, but safe)
                Vector3 n0 = new Vector3(Mathf.Cos(a0) * nrv, nyv, Mathf.Sin(a0) * nrv);
                Vector3 n1 = new Vector3(Mathf.Cos(a1) * nrv, nyv, Mathf.Sin(a1) * nrv);
                if (faceted) { n0 = fn; n1 = fn; }
                float u0 = (i / (float)sides) * perim * UvScale;
                float u1 = ((i + 1) / (float)sides) * perim * UvScale;
                // v measured along the profile so bevels keep texel density
                float prof = Mathf.Sqrt((r1 - r0) * (r1 - r0) + (y1 - y0) * (y1 - y0));
                float v0 = y0 * UvScale, v1 = (y0 - Mathf.Sign(y0 - y1) * prof) * UvScale;
                int i00 = mb.Add(p00, n0, new Vector2(u0, v0));
                int i01 = mb.Add(p01, n1, new Vector2(u1, v0));
                int i11 = mb.Add(p11, n1, new Vector2(u1, v1));
                int i10 = mb.Add(p10, n0, new Vector2(u0, v1));
                mb.Quad(i00, i01, i11, i10, fn);
            }
        }

        private static Mesh BuildSlabMesh(float R, float topY, out float underside)
        {
            var mb = new MeshBuilder();
            float yTopBevel = topY - BevelDrop;
            float yBotBevel = yTopBevel - EdgeHeight;
            underside = yBotBevel - BevelDrop;
            float rIn = R - BevelInset;
            int s = SlabSides;
            AddCap(mb, s, rIn, topY, true, 0f);                               // flat top
            AddBand(mb, s, rIn, topY, R, yTopBevel, 0f, false);               // top bevel
            AddBand(mb, s, R, yTopBevel, R, yBotBevel, 0f, false);            // vertical edge
            AddBand(mb, s, R, yBotBevel, rIn, underside, 0f, false);          // bottom bevel
            AddCap(mb, s, rIn, underside, false, 0f);                         // underside
            return mb.Build("sb_stone_slab_top");
        }

        private static Mesh BuildPedestalMesh(float R, float underside)
        {
            var mb = new MeshBuilder();
            const int s = 8;
            float phase = Mathf.PI / 8f; // flat faces toward the axes
            // octagon "radius" values are circumradii; convert so the flat-to-flat look stays chunky (use given values as circumradius)
            float rFoot = 0.52f * R, rShaft = 0.36f * R, rCap = 0.56f * R;
            float y1 = Mathf.Min(0.13f, underside * 0.25f);
            float yFootBevel = y1 - 0.025f;
            float y2 = Mathf.Max(y1 + 0.05f, underside - 0.116f);
            AddBand(mb, s, rFoot, 0f, rFoot, yFootBevel, phase, true);            // plinth sides
            AddBand(mb, s, rFoot, yFootBevel, rFoot - 0.03f, y1, phase, true);    // plinth bevelled top edge
            // plinth top ledge (ring from bevel top to shaft)
            AddRingFace(mb, s, rFoot - 0.03f, rShaft, y1, phase);
            AddBand(mb, s, rShaft, y1, rShaft, y2, phase, true);                  // shaft
            AddBand(mb, s, rShaft, y2, rCap, underside, phase, true);             // flared capital
            AddCap(mb, s, rCap, underside, true, phase);                          // capital top (hidden under slab)
            AddCap(mb, s, rFoot, 0f, false, phase);                               // bottom
            return mb.Build("sb_stone_pedestal");
        }

        /// <summary>Flat upward-facing ring between inner and outer octagon at height y.</summary>
        private static void AddRingFace(MeshBuilder mb, int sides, float rOuter, float rInner, float y, float phase)
        {
            if (rOuter <= rInner) return;
            for (int i = 0; i < sides; i++)
            {
                float a0 = phase + i * Mathf.PI * 2f / sides;
                float a1 = phase + (i + 1) * Mathf.PI * 2f / sides;
                Vector3 o0 = Ring(rOuter, a0, y), o1 = Ring(rOuter, a1, y);
                Vector3 i0 = Ring(rInner, a0, y), i1 = Ring(rInner, a1, y);
                int a = mb.Add(o0, Vector3.up, PlanarUV(o0));
                int b = mb.Add(o1, Vector3.up, PlanarUV(o1));
                int c = mb.Add(i1, Vector3.up, PlanarUV(i1));
                int d = mb.Add(i0, Vector3.up, PlanarUV(i0));
                mb.Quad(a, b, c, d, Vector3.up);
            }
        }

        private static bool IsOurs(Transform t, Transform root)
        {
            while (t != null && t != root)
            {
                if (t.name == SlabName || t.name == PedestalName || t.name == BanquetTableVisuals.HolderName) return true;
                t = t.parent;
            }
            return false;
        }

        /// <summary>Measures the (already 1.30x scaled) original table meshes in root local space.</summary>
        private static bool MeasureOriginal(GameObject clone, out Bounds b)
        {
            b = new Bounds();
            bool any = false;
            var toLocal = clone.transform.worldToLocalMatrix;
            foreach (var mf in clone.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null || IsOurs(mf.transform, clone.transform)) continue;
                var lb = mf.sharedMesh.bounds;
                var m = toLocal * mf.transform.localToWorldMatrix;
                Vector3 c = lb.center, e = lb.extents;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return any;
        }

        /// <summary>Dominant upward-facing mesh height near the top (the flat tabletop), root local space.</summary>
        private static bool MeasureTopSurface(GameObject clone, float top, out float y)
        {
            y = top;
            var toLocal = clone.transform.worldToLocalMatrix;
            var bins = new Dictionary<int, float>();
            float band = top - 0.2f;
            foreach (var mf in clone.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null || IsOurs(mf.transform, clone.transform)) continue;
                var mesh = mf.sharedMesh;
                if (!mesh.isReadable) continue;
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
                        Vector3 nn = Vector3.Cross(b - a, c - a);
                        float len = nn.magnitude;
                        if (len < 1e-9f || nn.y / len < 0.85f) continue;
                        float cy = (a.y + b.y + c.y) / 3f;
                        if (cy < band) continue;
                        int bin = Mathf.RoundToInt(cy / 0.002f);
                        bins.TryGetValue(bin, out float area);
                        bins[bin] = area + 0.5f * Mathf.Abs(nn.y);
                    }
                }
            }
            if (bins.Count == 0) return false;
            int best = 0; float bestArea = -1f;
            foreach (var kv in bins) if (kv.Value > bestArea) { bestArea = kv.Value; best = kv.Key; }
            y = best * 0.002f;
            return true;
        }

        /// <summary>Largest horizontal distance from the root axis of any original vertex near the tabletop (the tabletop radius).</summary>
        private static float MeasureTopRadius(GameObject clone, float top)
        {
            float best = 0f;
            var toLocal = clone.transform.worldToLocalMatrix;
            foreach (var mf in clone.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null || IsOurs(mf.transform, clone.transform)) continue;
                var mesh = mf.sharedMesh;
                if (!mesh.isReadable) continue;
                var m = toLocal * mf.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    if (p.y < top - 0.16f) continue;
                    best = Mathf.Max(best, Mathf.Sqrt(p.x * p.x + p.z * p.z));
                }
            }
            return best;
        }

        private static GameObject AddMeshChild(GameObject clone, string name, Mesh mesh, Material mat, bool collider)
        {
            var go = new GameObject(name);
            go.layer = clone.layer;
            go.transform.SetParent(clone.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
            return go;
        }

        /// <summary>
        /// Replaces the wooden-plank piece_table_round visuals with a single beveled stone slab and an octagonal stone
        /// pedestal of the same radius and tabletop height. The original renderers are hidden (forceRenderingOff, which
        /// LODGroups/WearNTear cannot undo) but kept, and the original colliders are kept only if adding new ones fails.
        /// </summary>
        public static void BuildStoneGeometry(GameObject clone)
        {
            if (_geometryBuilt && clone.transform.Find(SlabName) != null) return;
            try
            {
                if (!MeasureOriginal(clone, out var ob))
                {
                    Plugin.Log?.LogWarning("Stone Round Table: could not measure the base table; keeping original visuals.");
                    return;
                }
                float R = Mathf.Max(ob.size.x, ob.size.z) * 0.5f;
                float topR = MeasureTopRadius(clone, ob.max.y);
                if (topR > 0.2f) R = topR;
                float topY = ob.max.y;
                bool surf = MeasureTopSurface(clone, ob.max.y, out float sy);
                if (surf) topY = sy;
                Plugin.Log?.LogInfo($"Stone Round Table: measured base table bounds size ({ob.size.x:0.###}, {ob.size.y:0.###}, {ob.size.z:0.###}), " +
                                    $"min y {ob.min.y:0.###}, max y {ob.max.y:0.###}; tabletop surface {(surf ? "from upward faces" : "from bounds top")} y {topY:0.###}; slab radius {R:0.###}.");

                // Source material for the stone meshes: prefer the table's Custom/Piece material. The first renderer
                // in hierarchy order can be the snow cover (shader Valheim/Snow Mesh), which is not a suitable base.
                Material src = null, fallback = null;
                int srcLayer = clone.layer;
                string srcTag = clone.tag;
                bool haveLayer = false;
                var origInfo = new List<string>();
                foreach (var r in clone.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r == null || IsOurs(r.transform, clone.transform)) continue;
                    origInfo.Add($"{r.name} layer={r.gameObject.layer}({LayerMask.LayerToName(r.gameObject.layer)}) mats=[{string.Join("|", Array.ConvertAll(r.sharedMaterials ?? new Material[0], mm => mm == null ? "null" : mm.name + "/" + (mm.shader != null ? mm.shader.name : "null")))}]");
                    foreach (var mm in r.sharedMaterials ?? new Material[0])
                    {
                        if (mm == null || mm.shader == null) continue;
                        if (fallback == null && !mm.shader.name.Contains("Snow")) fallback = mm;
                        if (src == null && mm.shader.name == "Custom/Piece") { src = mm; srcLayer = r.gameObject.layer; haveLayer = true; }
                    }
                }
                if (src == null) src = fallback;
                if (src == null || src.shader == null || src.shader.name != "Custom/Piece")
                {
                    var pieceShader = Shader.Find("Custom/Piece");
                    if (pieceShader != null)
                    {
                        var pm = new Material(pieceShader) { name = "sb_stone_piece_base" };
                        if (src != null && src.HasProperty("_MainTex") && pm.HasProperty("_MainTex")) pm.SetTexture("_MainTex", src.GetTexture("_MainTex"));
                        src = pm;
                    }
                }
                // Layer/tag: copy from an original non-trigger collider so hover/interaction raycasts hit the new colliders.
                foreach (var c in clone.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || c.isTrigger || IsOurs(c.transform, clone.transform)) continue;
                    srcLayer = c.gameObject.layer;
                    srcTag = c.gameObject.tag;
                    haveLayer = true;
                    break;
                }
                if (!haveLayer)
                {
                    int pieceLayer = LayerMask.NameToLayer("piece");
                    if (pieceLayer >= 0) srcLayer = pieceLayer;
                }
                Plugin.Log?.LogInfo($"Stone Round Table: original renderers: {string.Join("; ", origInfo)}; stone base material {(src == null ? "none" : src.name + "/" + src.shader.name)}; collider layer {srcLayer}({LayerMask.LayerToName(srcLayer)}) tag {srcTag}.");

                var slab = BuildSlabMesh(R, topY, out float underside);
                var ped = BuildPedestalMesh(R, underside);
                _slabMesh = slab;
                _pedestalMesh = ped;

                // Hide original visuals; keep GameObjects (WearNTear state refs) and colliders.
                int hidden = 0;
                var lods = clone.GetComponentsInChildren<LODGroup>(true);
                foreach (var lg in lods) if (lg != null) lg.enabled = false;
                foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || IsOurs(r.transform, clone.transform)) continue;
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    r.forceRenderingOff = true;
                    r.enabled = false;
                    hidden++;
                }

                var slabGo = AddMeshChild(clone, SlabName, slab, src, false);
                var pedGo = AddMeshChild(clone, PedestalName, ped, src, false);
                foreach (var go in new[] { slabGo, pedGo })
                {
                    go.layer = srcLayer;
                    try { go.tag = srcTag; } catch (Exception) { }
                    go.SetActive(true);
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.enabled = true;
                    mr.forceRenderingOff = false;
                }

                foreach (var go in new[] { slabGo, pedGo })
                {
                    var mr = go.GetComponent<MeshRenderer>();
                    var mf = go.GetComponent<MeshFilter>();
                    var mat = mr.sharedMaterial;
                    Plugin.Log?.LogInfo($"Stone Round Table diag: {go.name} activeSelf={go.activeSelf} parent={(go.transform.parent != null ? go.transform.parent.name : "null")} " +
                                        $"localScale={go.transform.localScale} layer={go.layer}({LayerMask.LayerToName(go.layer)}) rendererEnabled={mr.enabled} forceOff={mr.forceRenderingOff} " +
                                        $"mesh={(mf.sharedMesh == null ? "null" : mf.sharedMesh.name + " verts=" + mf.sharedMesh.vertexCount + " tris=" + mf.sharedMesh.triangles.Length / 3 + " bounds=" + mf.sharedMesh.bounds)} " +
                                        $"material={(mat == null ? "null" : mat.name + "/" + (mat.shader != null ? mat.shader.name : "null"))}");
                }

                // Keep the original piece_table_round colliders enabled (they already have the right piece layer/tag and
                // are what hover, interaction and placement expect). Also add matching colliders on the stone meshes,
                // on the same layer/tag as the original colliders.
                int origCols = 0;
                foreach (var c in clone.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || c.isTrigger || IsOurs(c.transform, clone.transform)) continue;
                    c.enabled = true;
                    origCols++;
                }
                try
                {
                    var slabCol = slabGo.AddComponent<MeshCollider>();
                    slabCol.sharedMesh = slab;
                    slabCol.convex = false;
                    slabCol.isTrigger = false;
                    var pedCol = pedGo.AddComponent<MeshCollider>();
                    pedCol.sharedMesh = ped;
                    pedCol.convex = false;
                    pedCol.isTrigger = false;
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"Stone Round Table: extra stone colliders failed (originals kept): {e.Message}"); }


                _geometryBuilt = true;
                Plugin.Log?.LogInfo($"Stone Round Table: built {SlabName} ({SlabSides}-gon, radius {R:0.###}, top y {topY:0.###}, underside y {underside:0.###}, " +
                                    $"{slab.vertexCount} verts) and {PedestalName} (octagonal, {ped.vertexCount} verts); hid {hidden} original renderers, " +
                                    $"disabled {lods.Length} LODGroups; kept {origCols} original colliders enabled; uv scale {UvScale} tiles/m.");
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Stone Round Table: stone geometry build failed, keeping original visuals: {e.Message}\n{e.StackTrace}"); }
        }

        /// <summary>
        /// Gives every material on the cloned table (all wear states, LODs, submeshes) a stone-textured clone of that
        /// material itself, so each submesh (wood planks, iron bands, ...) keeps its own shader setup.
        /// </summary>
        public static void ApplyStoneMaterial(GameObject clone)
        {
            BuildStoneGeometry(clone);
            LogWearStates(clone, "before material swap");
            try
            {
                GetStoneTextures();
                int swapped = 0;
                var seen = new List<string>();
                foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    var mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;
                    var repl = new Material[mats.Length];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var om = mats[i];
                        if (om == null) { repl[i] = null; continue; }
                        seen.Add($"{r.name}[{i}]:{om.name}/{(om.shader != null ? om.shader.name : "null")}");
                        repl[i] = MakeStoneClone(om);
                    }
                    r.sharedMaterials = repl;
                    swapped++;
                }
                Plugin.Log?.LogInfo($"Stone Round Table: pixel-art granite stone material applied to {swapped} renderers (original materials: {string.Join(", ", seen)}).");
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Stone Round Table: stone material swap failed: {e.Message}"); }

            try
            {
                var wnt = clone.GetComponent<WearNTear>();
                if (wnt != null)
                {
                    wnt.m_materialType = WearNTear.MaterialType.Stone;
                    wnt.m_burnable = false;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Stone Round Table: could not set stone wear type: {e.Message}"); }
            LogWearStates(clone, "after material swap");
        }

        /// <summary>Shifts the rendered icon toward a warm-neutral granite grey so it reads as stone even at icon size.</summary>
        public static Sprite TintIcon(Sprite icon)
        {
            try
            {
                if (icon == null || icon.texture == null) return icon;
                var src = icon.texture;
                var px = src.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    if (c.a == 0) continue;
                    float lum = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                    // keep some of the original shading, desaturate toward a warm-neutral granite grey
                    float g = Mathf.Clamp01(lum * 0.85f + 0.08f);
                    px[i] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Lerp(c.r / 255f, Mathf.Min(1f, g * 1.02f), 0.75f) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(c.g / 255f, g * 1.00f, 0.75f) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(c.b / 255f, g * 0.95f, 0.75f) * 255f),
                        c.a);
                }
                var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                tex.Apply();
                tex.name = "sb_stone_round_table_icon";
                return Sprite.Create(tex, new Rect(0, 0, src.width, src.height), new Vector2(0.5f, 0.5f), icon.pixelsPerUnit);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"Stone Round Table: icon tint failed: {e.Message}");
                return icon;
            }
        }
    }
}
