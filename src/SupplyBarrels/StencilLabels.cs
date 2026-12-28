using System;
using System.Collections.Generic;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// Dark charcoal stencil-spray-paint label (item icon silhouette + localized item name)
    /// on all four cardinal sides of the uniform 1x1 barrel (0°, 90°, 180°, 270°), in the wood band
    /// between the middle and top hoops. The icon and the name are baked into one cached Texture2D
    /// per item, drawn on a curved mesh that follows the staves.
    /// </summary>
    internal static class StencilLabels
    {
        public const string FrontName = "sb_stencil_front";
        public const string BackName = "sb_stencil_back";
        public const string RightName = "sb_stencil_right";
        public const string LeftName = "sb_stencil_left";

        // Cardinal sides around the barrel's vertical axis: +Z, +X, -Z, -X.
        private static readonly string[] DecalNames = { FrontName, RightName, BackName, LeftName };
        private static readonly float[] DecalCentres = { Mathf.PI * 0.5f, 0f, -Mathf.PI * 0.5f, Mathf.PI };

        // Hoops on the uniform barrel: bottom 0.07-0.15, middle 0.455-0.545, top 0.85-0.93.
        // The label sits in the clean band between the middle hoop (top 0.545) and the top hoop (bottom 0.85).
        private const float LabelBottom = 0.565f;
        private const float LabelTop = 0.830f;
        private const float HalfArcDeg = 31f;          // 62 degree arc
        private const float SurfaceOffset = 0.010f;    // outside the stave surface, no z-fighting (>= 0.008 m)
        private const int ArcSteps = 16;
        private const int Rows = 4;

        private const int TexW = 512;
        private const int TexH = 320;

        private static readonly Color32 Ink = new Color32(18, 16, 14, 255);
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        private static Material _material;
        private static string _shaderName;

        // ------------------------------------------------------------ public

        /// <summary>Shows the label for this item on all four cardinal sides (creates the decals if missing).</summary>
        public static void Show(GameObject barrel, string key, ItemDrop.ItemData item, GameObject itemPrefab)
        {
            if (barrel == null || string.IsNullOrEmpty(key)) return;
            var tex = GetTexture(key, item, itemPrefab);
            if (tex == null) { Hide(barrel); return; }
            for (int side = 0; side < DecalNames.Length; side++)
            {
                var go = EnsureDecal(barrel, side);
                if (go == null) continue;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    try
                    {
                        var m = mr.sharedMaterial;
                        if (m != null)
                        {
                            if (m.mainTexture != tex) m.mainTexture = tex;
                            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                        }
                    }
                    catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: stencil material update failed for '{key}': {e.Message}"); }
                    mr.enabled = true;
                    mr.forceRenderingOff = false;
                }
                if (!go.activeSelf) go.SetActive(true);
            }
        }

        public static void Hide(GameObject barrel)
        {
            if (barrel == null) return;
            foreach (var n in DecalNames)
            {
                var t = barrel.transform.Find(n);
                if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);
            }
        }

        public static string ShaderUsed => _shaderName ?? "(not created yet)";

        // ------------------------------------------------------------ decal objects

        private static GameObject EnsureDecal(GameObject barrel, int side)
        {
            string name = DecalNames[side];
            var t = barrel.transform.Find(name);
            if (t != null) return t.gameObject;
            var mat = GetMaterial();
            if (mat == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(barrel.transform, false);
            // Same layer as the visible barrel body (the root can sit on a different layer).
            var body = barrel.transform.Find(UniformBarrel.BodyName);
            go.layer = body != null ? body.gameObject.layer : barrel.layer;
            go.AddComponent<MeshFilter>().sharedMesh = GetMesh(side);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(mat) { name = "sb_stencil_decal" };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = true;
            mr.forceRenderingOff = false;
            go.SetActive(false);
            return go;
        }

        private static Material GetMaterial()
        {
            if (_material != null) return _material;
            // Sprites/Default: alpha blended, unlit, multiplies by vertex colour, present in Unity builds that use UI sprites.
            // Fallbacks: Unlit/Transparent, then Standard set to Fade.
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Transparent");
            bool standard = false;
            if (sh == null) { sh = Shader.Find("Standard"); standard = true; }
            if (sh == null) { Plugin.Log?.LogWarning("SupplyBarrels: no transparent shader found for stencil labels."); return null; }
            var m = new Material(sh) { name = "sb_stencil_label" };
            if (standard)
            {
                if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 2f);
                if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
            }
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_RendererColor")) m.SetColor("_RendererColor", Color.white);
            if (m.HasProperty("_Cull")) m.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.renderQueue = 3000;
            _shaderName = sh.name;
            _material = m;
            Plugin.Log?.LogInfo($"SupplyBarrels: stencil labels use shader '{sh.name}'.");
            return m;
        }

        /// <summary>Same outer stave radius profile as UniformBarrel.</summary>
        private static float OuterR(float y)
        {
            float t = Mathf.Clamp01(y / UniformBarrel.Height);
            float bulge = Mathf.Sin(t * Mathf.PI);
            float end = Mathf.Lerp(UniformBarrel.BaseRadius, UniformBarrel.RimRadius, t);
            return end + (UniformBarrel.BellyRadius - (UniformBarrel.BaseRadius + UniformBarrel.RimRadius) * 0.5f) * bulge;
        }

        private static Mesh GetMesh(int side)
        {
            string key = DecalNames[side];
            if (Meshes.TryGetValue(key, out var cached) && cached != null) return cached;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            float half = HalfArcDeg * Mathf.Deg2Rad;
            float centre = DecalCentres[side];
            for (int j = 0; j <= Rows; j++)
            {
                float fy = j / (float)Rows;
                float y = Mathf.Lerp(LabelBottom, LabelTop, fy);
                float r = OuterR(y) + SurfaceOffset;
                for (int i = 0; i <= ArcSteps; i++)
                {
                    float fx = i / (float)ArcSteps;
                    // Looking inward at any cardinal face, screen right follows increasing angle around Y.
                    // fx = 0 (texture left) starts at the smaller angle so the icon and name stay unmirrored.
                    float a = centre - half + fx * 2f * half;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(d * r + Vector3.up * y);
                    n.Add(d);
                    uv.Add(new Vector2(fx, fy));
                }
            }
            int stride = ArcSteps + 1;
            for (int j = 0; j < Rows; j++)
                for (int i = 0; i < ArcSteps; i++)
                {
                    int a = j * stride + i, b = a + 1, c = a + stride, d = c + 1;
                    // outward facing
                    Vector3 fn = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                    bool flip = Vector3.Dot(fn, n[a]) < 0f;
                    if (!flip) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                    else { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
                }
            // Double-sided: repeat every triangle reversed so the decal shows even if a shader culls one side
            // or the barrel root has a mirrored (negative) scale.
            int frontTris = tris.Count;
            for (int k = 0; k < frontTris; k += 3)
            {
                tris.Add(tris[k]); tris.Add(tris[k + 2]); tris.Add(tris[k + 1]);
            }
            var cols = new Color[v.Count];
            for (int k = 0; k < cols.Length; k++) cols[k] = Color.white; // Sprites/Default multiplies by vertex colour
            var mesh = new Mesh { name = "sb_stencil_" + key };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            Meshes[key] = mesh;
            return mesh;
        }

        // ------------------------------------------------------------ texture

        private static Texture2D GetTexture(string key, ItemDrop.ItemData item, GameObject itemPrefab)
        {
            if (Cache.TryGetValue(key, out var t) && t != null) return t;
            try
            {
                Sprite icon = null;
                try { icon = item?.GetIcon(); } catch (Exception) { }
                if (icon == null)
                {
                    var drop = itemPrefab != null ? itemPrefab.GetComponent<ItemDrop>() : null;
                    var icons = drop?.m_itemData?.m_shared?.m_icons;
                    if (icons != null && icons.Length > 0) icon = icons[0];
                }
                string name = LocalizedName(item, itemPrefab, key);
                var tex = Build(icon, name, key);
                if (tex != null) Cache[key] = tex;
                return tex;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"SupplyBarrels: stencil label for '{key}' failed: {e.Message}");
                return null;
            }
        }

        internal static string LocalizedName(ItemDrop.ItemData item, GameObject itemPrefab, string fallback)
        {
            string raw = item?.m_shared?.m_name;
            if (string.IsNullOrEmpty(raw) && itemPrefab != null) raw = itemPrefab.GetComponent<ItemDrop>()?.m_itemData?.m_shared?.m_name;
            if (string.IsNullOrEmpty(raw)) raw = fallback ?? "";
            string loc = raw;
            try { if (Localization.instance != null) loc = Localization.instance.Localize(raw); } catch (Exception) { }
            if (string.IsNullOrEmpty(loc) || loc.StartsWith("[")) loc = raw.TrimStart('$');
            return loc;
        }

        private static Texture2D Build(Sprite icon, string name, string key)
        {
            var alpha = new float[TexW * TexH];

            // ---- icon: stencil silhouette with internal cutouts, top ~64% of the label
            const int iconTop = 8, iconBottom = 196;   // rows from top
            int iconH = iconBottom - iconTop;
            int iconW = iconH;                          // square icon area
            var src = ReadIcon(icon);
            if (src != null)
            {
                int sw = src.GetLength(0), sh = src.GetLength(1);
                // fit preserving aspect
                float s = Mathf.Min(iconW / (float)sw, iconH / (float)sh);
                int dw = Mathf.Max(1, Mathf.RoundToInt(sw * s)), dh = Mathf.Max(1, Mathf.RoundToInt(sh * s));
                int ox = (TexW - dw) / 2, oy = iconTop + (iconH - dh) / 2;
                // luminance range of opaque pixels for contrast cutouts
                float lmin = 1f, lmax = 0f;
                for (int y = 0; y < sh; y++) for (int x = 0; x < sw; x++)
                {
                    var c = src[x, y];
                    if (c.a < 0.35f) continue;
                    float l = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                    lmin = Mathf.Min(lmin, l); lmax = Mathf.Max(lmax, l);
                }
                float range = Mathf.Max(0.001f, lmax - lmin);
                for (int y = 0; y < dh; y++) for (int x = 0; x < dw; x++)
                {
                    float u = (x + 0.5f) / dw * sw - 0.5f, vv = (y + 0.5f) / dh * sh - 0.5f;
                    var c = Sample(src, u, vv);
                    float cover = Mathf.Clamp01((c.a - 0.25f) / 0.4f);
                    if (cover <= 0f) continue;
                    float l = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b - lmin) / range;
                    // bright internal highlights become cutouts
                    float cut = 1f - Mathf.Clamp01((l - 0.62f) / 0.2f);
                    float a = cover * Mathf.Lerp(0.35f, 1f, cut);
                    int px = ox + x, py = TexH - 1 - (oy + (dh - 1 - y));
                    if (px < 0 || px >= TexW || py < 0 || py >= TexH) continue;
                    alpha[py * TexW + px] = Mathf.Max(alpha[py * TexW + px], a);
                }
            }

            // ---- name underneath, uppercase, up to 2 lines, auto-scaled
            DrawName(alpha, (name ?? "").ToUpperInvariant());

            // ---- spray-paint weathering: deterministic speckle and edge breakup
            int seed = StableHash(key);
            var px32 = new Color32[TexW * TexH];
            for (int y = 0; y < TexH; y++) for (int x = 0; x < TexW; x++)
            {
                int i = y * TexW + x;
                float a = alpha[i];
                if (a <= 0.01f) { px32[i] = new Color32(Ink.r, Ink.g, Ink.b, 0); continue; }
                float n1 = Hash01(x, y, seed);
                float n2 = Hash01(x / 3, y / 3, seed + 77);
                // edge pixels break up more than the interior
                bool edge = IsEdge(alpha, x, y);
                float keep = edge ? (n1 < 0.30f ? 0.25f : 1f) : (n1 < 0.06f ? 0.45f : 1f);
                float grain = 0.88f + 0.12f * n2;
                float fa = Mathf.Clamp01(a * keep * grain) * 0.97f;
                px32[i] = new Color32(Ink.r, Ink.g, Ink.b, (byte)Mathf.RoundToInt(fa * 255f));
            }
            // light overspray specks just outside the painted shapes
            for (int y = 1; y < TexH - 1; y++) for (int x = 1; x < TexW - 1; x++)
            {
                int i = y * TexW + x;
                if (px32[i].a > 0 || !NearPaint(alpha, x, y)) continue;
                if (Hash01(x, y, seed + 991) < 0.05f) px32[i] = new Color32(Ink.r, Ink.g, Ink.b, 70);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true) { name = "sb_stencil_" + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            tex.SetPixels32(px32);
            tex.Apply(true, true);
            return tex;
        }

        private static bool IsEdge(float[] a, int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= TexW || yy >= TexH) return true;
                if (a[yy * TexW + xx] < 0.2f) return true;
            }
            return false;
        }

        private static bool NearPaint(float[] a, int x, int y)
        {
            for (int dy = -3; dy <= 3; dy++) for (int dx = -3; dx <= 3; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= TexW || yy >= TexH) continue;
                if (a[yy * TexW + xx] > 0.3f) return true;
            }
            return false;
        }

        private static int StableHash(string s)
        {
            unchecked { int h = 17; foreach (char c in s ?? "") h = h * 31 + c; return h; }
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1274126177;
                h = (h ^ (h >> 13)) * 1103515245;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        /// <summary>Reads the sprite's pixels (cropped to its textureRect) through a temporary RenderTexture.</summary>
        private static Color[,] ReadIcon(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return null;
            RenderTexture rt = null;
            Texture2D tmp = null;
            var prev = RenderTexture.active;
            try
            {
                var src = sprite.texture;
                Rect r;
                try { r = sprite.textureRect; } catch (Exception) { r = sprite.rect; }
                int w = Mathf.Clamp(Mathf.RoundToInt(r.width), 1, 512), h = Mathf.Clamp(Mathf.RoundToInt(r.height), 1, 512);
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var scale = new Vector2(r.width / src.width, r.height / src.height);
                var offset = new Vector2(r.x / src.width, r.y / src.height);
                Graphics.Blit(src, rt, scale, offset);
                RenderTexture.active = rt;
                tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tmp.Apply(false, false);
                var cols = tmp.GetPixels();
                var res = new Color[w, h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) res[x, y] = cols[y * w + x];
                return res;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"SupplyBarrels: could not read item icon for stencil: {e.Message}");
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tmp != null) UnityEngine.Object.Destroy(tmp);
            }
        }

        private static Color Sample(Color[,] s, float x, float y)
        {
            int w = s.GetLength(0), h = s.GetLength(1);
            int x0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, w - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(y), 0, h - 1);
            int x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
            float fx = Mathf.Clamp01(x - x0), fy = Mathf.Clamp01(y - y0);
            return Color.Lerp(Color.Lerp(s[x0, y0], s[x1, y0], fx), Color.Lerp(s[x0, y1], s[x1, y1], fx), fy);
        }

        // ------------------------------------------------------------ text

        private static void DrawName(float[] alpha, string text)
        {
            text = Fold(text).Trim();
            if (text.Length == 0) return;
            const int areaTop = 206, areaBottom = 312;  // rows from top
            const int pad = 36;
            int maxW = TexW - pad * 2;
            int areaH = areaBottom - areaTop;

            var lines = new List<string> { text };
            int scale = FitScale(text, maxW);
            if (scale < 6 && text.Contains(" "))
            {
                lines = WrapTwo(text);
                int s2 = 99;
                foreach (var l in lines) s2 = Mathf.Min(s2, FitScale(l, maxW));
                scale = s2;
            }
            // vertical fit
            int lineH = 7 * scale, gap = scale * 2;
            while (scale > 2 && lines.Count * lineH + (lines.Count - 1) * gap > areaH) { scale--; lineH = 7 * scale; gap = scale * 2; }
            int totalH = lines.Count * lineH + (lines.Count - 1) * gap;
            int top = areaTop + (areaH - totalH) / 2;
            for (int li = 0; li < lines.Count; li++)
            {
                string l = lines[li];
                int wpx = TextWidth(l, scale);
                int left = (TexW - wpx) / 2;
                int yTop = top + li * (lineH + gap);
                DrawLine(alpha, l, left, yTop, scale);
            }
        }

        private static int FitScale(string s, int maxW)
        {
            int units = TextUnits(s);
            if (units <= 0) return 2;
            return Mathf.Clamp(maxW / units, 2, 13);
        }

        private static int TextUnits(string s)
        {
            int u = 0;
            for (int i = 0; i < s.Length; i++) u += (i > 0 ? 1 : 0) + GlyphWidth(s[i]);
            return u;
        }

        private static int TextWidth(string s, int scale) => TextUnits(s) * scale;

        private static List<string> WrapTwo(string text)
        {
            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2) return new List<string> { text };
            int best = 0, bestDiff = int.MaxValue;
            for (int k = 1; k < words.Length; k++)
            {
                int a = TextUnits(string.Join(" ", words, 0, k));
                int b = TextUnits(string.Join(" ", words, k, words.Length - k));
                int d = Mathf.Abs(a - b) + Mathf.Max(a, b);
                if (d < bestDiff) { bestDiff = d; best = k; }
            }
            return new List<string> { string.Join(" ", words, 0, best), string.Join(" ", words, best, words.Length - best) };
        }

        private static void DrawLine(float[] alpha, string s, int left, int top, int scale)
        {
            int x = left;
            int stroke = Mathf.Max(1, Mathf.RoundToInt(scale * 0.0f)); // glyphs are already bold block strokes
            foreach (char ch in s)
            {
                var g = Glyph(ch);
                int gw = GlyphWidth(ch);
                if (g != null)
                {
                    for (int row = 0; row < 7; row++)
                    {
                        string bits = g[row];
                        for (int col = 0; col < bits.Length; col++)
                        {
                            if (bits[col] != '#') continue;
                            for (int sy = 0; sy < scale; sy++) for (int sx = 0; sx < scale; sx++)
                            {
                                int px = x + col * scale + sx, pyTop = top + row * scale + sy;
                                int py = TexH - 1 - pyTop;
                                if (px < 0 || px >= TexW || py < 0 || py >= TexH) continue;
                                alpha[py * TexW + px] = 1f;
                            }
                        }
                    }
                }
                x += (gw + 1) * scale;
            }
            _ = stroke;
        }

        /// <summary>Maps accented Latin letters to plain ASCII so the bitmap font can draw them.</summary>
        private static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string d;
            try { d = s.Normalize(System.Text.NormalizationForm.FormD); } catch (Exception) { d = s; }
            var sb = new System.Text.StringBuilder();
            foreach (char c in d)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c);
            }
            return sb.ToString().Replace("Ø", "O").Replace("Æ", "AE").Replace("ß", "SS");
        }

        private static int GlyphWidth(char c)
        {
            var g = Glyph(c);
            return g != null ? g[0].Length : 4;
        }

        private static string[] Glyph(char c)
        {
            switch (c)
            {
                case ' ': return null;
                case 'A': return new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'B': return new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." };
                case 'C': return new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" };
                case 'D': return new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." };
                case 'E': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" };
                case 'F': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." };
                case 'G': return new[] { ".####", "#....", "#....", "#..##", "#...#", "#...#", ".###." };
                case 'H': return new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'I': return new[] { "###", ".#.", ".#.", ".#.", ".#.", ".#.", "###" };
                case 'J': return new[] { "..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.." };
                case 'K': return new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" };
                case 'L': return new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" };
                case 'M': return new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" };
                case 'N': return new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" };
                case 'O': return new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
                case 'P': return new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." };
                case 'Q': return new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" };
                case 'R': return new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" };
                case 'S': return new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." };
                case 'T': return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." };
                case 'U': return new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
                case 'V': return new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." };
                case 'W': return new[] { "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#" };
                case 'X': return new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" };
                case 'Y': return new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." };
                case 'Z': return new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" };
                case '0': return new[] { ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###." };
                case '1': return new[] { ".#.", "##.", ".#.", ".#.", ".#.", ".#.", "###" };
                case '2': return new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####" };
                case '3': return new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." };
                case '4': return new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." };
                case '5': return new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." };
                case '6': return new[] { ".###.", "#....", "#....", "####.", "#...#", "#...#", ".###." };
                case '7': return new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." };
                case '8': return new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." };
                case '9': return new[] { ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###." };
                case '-': return new[] { "....", "....", "....", "####", "....", "....", "...." };
                case '\'': return new[] { "#", "#", ".", ".", ".", ".", "." };
                case '.': return new[] { ".", ".", ".", ".", ".", ".", "#" };
                case ',': return new[] { ".", ".", ".", ".", ".", "#", "#" };
                case ':': return new[] { ".", "#", ".", ".", ".", "#", "." };
                case '/': return new[] { "...#", "...#", "..#.", "..#.", ".#..", "#...", "#..." };
                case '&': return new[] { ".##..", "#..#.", "#.#..", ".#...", "#.#.#", "#..#.", ".##.#" };
                case '+': return new[] { ".....", "..#..", "..#..", "#####", "..#..", "..#..", "....." };
                case '(': return new[] { ".#", "#.", "#.", "#.", "#.", "#.", ".#" };
                case ')': return new[] { "#.", ".#", ".#", ".#", ".#", ".#", "#." };
                default: return new[] { "####", "#..#", "...#", "..#.", "..#.", "....", "..#." }; // unknown -> '?'
            }
        }
    }
}
