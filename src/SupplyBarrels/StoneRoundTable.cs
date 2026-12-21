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
                || t == ItemDrop.ItemData.ItemType.Bow;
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

        // ---- Procedural carved-stone texture: one continuous weathered granite slab ----
        // No vanilla stone texture is used any more: stone_floor_2x2's _MainTex itself contains a large pitch-black
        // pixelated region, which showed up as the black blotch on the tabletop. Instead a seamless 256x256 texture is
        // generated once: domain-warped multi-octave tileable value noise (broad weathering + fine grain), faint
        // flowing mineral veins and fine mineral speckle, in cool granite grey. There are no mortar lines, block/brick
        // seams or tile boundaries; it is one continuous slab, and it tiles seamlessly so UV repeats show no edge.
        // Every pixel is fully opaque and no pixel is darker than the #5C666C granite base.

        private const int StoneTexSize = 256;
        private static Texture2D _carvedStoneTex;
        private static Texture2D _neutralNormalTex;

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

        /// <summary>Multi-octave tileable value noise, normalised to roughly 0..1.</summary>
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

        private static Texture2D GetCarvedStoneTexture()
        {
            if (_carvedStoneTex != null) return _carvedStoneTex;
            int n = StoneTexSize;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = "sb_carved_stone_slab",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
            };
            // granite base #5C666C and light #8C979E
            const float dR = 0x5C / 255f, dG = 0x66 / 255f, dB = 0x6C / 255f;
            const float lR = 0x8C / 255f, lG = 0x97 / 255f, lB = 0x9E / 255f;
            var px = new Color32[n * n];
            int minChan = 255, maxChan = 0;
            for (int y = 0; y < n; y++)
            {
                float v = (y + 0.5f) / n;
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n;
                    // domain warp (tileable) so nothing lines up into a grid or streaks
                    float wu = u + (Fbm(u, v, 2, 3, 11) - 0.5f) * 0.22f;
                    float wv = v + (Fbm(u, v, 2, 3, 29) - 0.5f) * 0.22f;

                    float broad = Fbm(wu, wv, 3, 4, 3);     // large soft weathering patches
                    float grain = Fbm(wu, wv, 12, 3, 7);    // fine stone grain
                    float micro = VNoise(wu, wv, 64, 53);   // very fine grain

                    // faint flowing mineral veins: thin ridges of warped noise, low contrast
                    float vf = Fbm(wu + 0.37f, wv - 0.21f, 4, 3, 41);
                    float ridge = 1f - Mathf.Abs(vf * 2f - 1f);
                    float vein = Mathf.Pow(Mathf.Clamp01(ridge), 10f);
                    float vf2 = Fbm(wu - 0.13f, wv + 0.29f, 6, 2, 67);
                    float vein2 = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(vf2 * 2f - 1f)), 14f);

                    // tone 0..1 around the middle
                    float t = 0.5f + (broad - 0.5f) * 1.25f + (grain - 0.5f) * 0.55f + (micro - 0.5f) * 0.18f;
                    t -= vein * 0.16f;          // slightly darker veins
                    t += vein2 * 0.10f;         // slightly lighter hairline veins

                    // mineral speckle: sparse light and dark flecks
                    float sp = Hash01i(x, y, 99);
                    if (sp > 0.975f) t += 0.10f + (sp - 0.975f) * 2f;
                    else if (sp < 0.025f) t -= 0.08f;
                    t += (Hash01i(x, y, 123) - 0.5f) * 0.05f;

                    t = Mathf.Clamp01(t);
                    // keep the contrast gentle so the slab reads as one even stone surface
                    t = Mathf.Lerp(0.12f, 0.92f, t);

                    float r = Mathf.Lerp(dR, lR, t);
                    float g = Mathf.Lerp(dG, lG, t);
                    float b = Mathf.Lerp(dB, lB, t);
                    byte rb = (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f);
                    byte gb = (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f);
                    byte bb = (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f);
                    // safety: never below the granite base (no dark/black pixels)
                    rb = (byte)Mathf.Max(rb, 0x5C); gb = (byte)Mathf.Max(gb, 0x66); bb = (byte)Mathf.Max(bb, 0x6C);
                    px[y * n + x] = new Color32(rb, gb, bb, 255);
                    minChan = Mathf.Min(minChan, Mathf.Min(rb, Mathf.Min(gb, bb)));
                    maxChan = Mathf.Max(maxChan, Mathf.Max(rb, gb, bb));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            _carvedStoneTex = tex;
            if (!_textureLogged)
            {
                _textureLogged = true;
                Plugin.Log?.LogInfo($"Stone Round Table: generated procedural carved-stone slab texture {n}x{n} (channel range {minChan}..{maxChan}, all alpha 255).");
            }
            return tex;
        }

        /// <summary>Flat tangent-space normal (128,128,255), so no vanilla bump map can add dark artifacts.</summary>
        private static Texture2D GetNeutralNormalTexture()
        {
            if (_neutralNormalTex != null) return _neutralNormalTex;
            const int n = 4;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "sb_neutral_normal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(128, 128, 255, 255);
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _neutralNormalTex = tex;
            return tex;
        }

        private static string TexName(Material m, string p)
        {
            try { var t = m.GetTexture(p); return t == null ? "null" : t.name; } catch (Exception) { return "?"; }
        }

        /// <summary>
        /// Makes a stone-textured copy of one of piece_table_round's own materials. The clone keeps the table material's
        /// shader, keywords and other non-texture properties, so vertex-colour / UV / lighting handling matches the table
        /// mesh. Every colour texture (_MainTex and any other non-normal texture slot) gets the generated carved-stone
        /// slab texture, and every normal/bump slot gets a flat neutral normal, so no vanilla stone or wood texture
        /// (or atlas region) can show through.
        /// </summary>
        private static Material MakeStoneClone(Material orig)
        {
            if (_stoneClones.TryGetValue(orig, out var cached) && cached != null) return cached;
            var m = new Material(orig) { name = (orig.name ?? "table") + "_sb_stone" };
            var stoneTex = GetCarvedStoneTexture();
            var flatNormal = GetNeutralNormalTexture();

            var slots = new List<string>();
            try { slots.AddRange(m.GetTexturePropertyNames() ?? new string[0]); } catch (Exception) { }
            if (!slots.Contains("_MainTex") && m.HasProperty("_MainTex")) slots.Add("_MainTex");
            var report = new List<string>();
            foreach (var slot in slots)
            {
                if (string.IsNullOrEmpty(slot) || !m.HasProperty(slot)) continue;
                string before = TexName(m, slot);
                string low = slot.ToLowerInvariant();
                bool isNormal = low.Contains("bump") || low.Contains("normal");
                m.SetTexture(slot, isNormal ? flatNormal : stoneTex);
                m.SetTextureScale(slot, Vector2.one);
                m.SetTextureOffset(slot, Vector2.zero);
                report.Add($"{slot}:{before}->{(isNormal ? "neutralNormal" : "carvedStone")}");
            }

            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);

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

        /// <summary>
        /// Gives every material on the cloned table (all wear states, LODs, submeshes) a stone-textured clone of that
        /// material itself, so each submesh (wood planks, iron bands, ...) keeps its own shader setup.
        /// </summary>
        public static void ApplyStoneMaterial(GameObject clone)
        {
            LogWearStates(clone, "before material swap");
            try
            {
                GetCarvedStoneTexture();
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
                Plugin.Log?.LogInfo($"Stone Round Table: procedural carved-stone texture applied to {swapped} renderers (original materials: {string.Join(", ", seen)}).");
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

        /// <summary>Shifts the rendered icon toward a cool grey stone tone so it reads as stone even at icon size.</summary>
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
                    // keep some of the original shading, desaturate toward grey with a slight blue cast
                    float g = Mathf.Clamp01(lum * 0.85f + 0.08f);
                    px[i] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Lerp(c.r / 255f, g * 0.96f, 0.75f) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(c.g / 255f, g * 0.98f, 0.75f) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(c.b / 255f, Mathf.Min(1f, g * 1.04f), 0.75f) * 255f),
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
