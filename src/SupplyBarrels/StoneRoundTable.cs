using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// Stone Round Table (sb_stone_round_table): a piece_table_round clone scaled to 1.30x radius (X/Z only, normal
    /// height), re-skinned with a vanilla stone material, weapons only, 4x3 container (12 slots). Its display (see
    /// BanquetTableVisuals.RefreshStone) expands every stored stack by m_stack and lays up to 12 weapons out radially on
    /// a single evenly spaced outer ring, handles toward the rim, tips toward the centre.
    /// </summary>
    internal static class StoneRoundTable
    {
        public const string Prefab = "sb_stone_round_table";
        public const float RadiusScale = 1.30f;
        public const int MaxWeapons = 12;

        // Vanilla stone pieces to borrow a material from, in order of preference.
        private static readonly string[] StoneSources =
        {
            "stone_floor_2x2", "stone_wall_4x2", "stone_wall_2x1", "stone_wall_1x1", "stone_stair", "stone_pillar", "piece_stonecutter",
        };

        private static Material _stoneMaterial;
        private static string _stoneSource;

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

        private static Material PickStoneMaterial(GameObject source, out string info)
        {
            info = null;
            Material best = null;
            int bestScore = int.MinValue;
            foreach (var r in source.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    string n = (m.name ?? "").ToLowerInvariant();
                    string rn = (r.name ?? "").ToLowerInvariant();
                    int score = 0;
                    if (n.Contains("stone")) score += 4;
                    if (m.HasProperty("_MainTex") && m.mainTexture != null) score += 2;
                    if (n.Contains("moss") || n.Contains("damage") || n.Contains("crack")) score -= 3;
                    if (rn.Contains("worn") || rn.Contains("broken") || rn.Contains("snow")) score -= 2;
                    if (n.Contains("transparent") || n.Contains("glass")) score -= 6;
                    if (IsCutoutOrTransparent(m)) score -= 4;
                    if (!r.gameObject.activeInHierarchy && r.transform.parent != null && !r.gameObject.activeSelf) score -= 1;
                    if (score > bestScore) { bestScore = score; best = m; info = $"{m.name} on {source.name}/{r.name}"; }
                }
            }
            return best;
        }

        private static Material FindStoneMaterial()
        {
            if (_stoneMaterial != null) return _stoneMaterial;
            foreach (var name in StoneSources)
            {
                var src = FindPrefabAsset(name);
                if (src == null) continue;
                var m = PickStoneMaterial(src, out var info);
                if (m == null) continue;
                _stoneMaterial = m;
                _stoneSource = info;
                return m;
            }
            return null;
        }

        private static bool IsCutoutOrTransparent(Material m)
        {
            try
            {
                if (m.renderQueue >= 2450) return true; // alpha test (2450) / transparent (3000)
                foreach (var k in m.shaderKeywords ?? new string[0])
                    if (k != null && k.ToUpperInvariant().Contains("ALPHATEST")) return true;
                if (m.HasProperty("_Mode") && m.GetFloat("_Mode") >= 1f) return true;
            }
            catch (Exception) { }
            return false;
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

        /// <summary>
        /// Returns a private copy of the stone material made fully opaque: alpha 1, no alpha-test/blend keywords,
        /// alpha cutoff 0, geometry render queue. The vanilla material itself is never modified.
        /// </summary>
        private static Material MakeOpaqueCopy(Material src)
        {
            var m = new Material(src) { name = "sb_stone_round_table_stone" };
            if (m.HasProperty("_Color")) { var c = m.GetColor("_Color"); c.a = 1f; m.SetColor("_Color", c); }
            foreach (var k in new[] { "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON" }) m.DisableKeyword(k);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0f);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
            m.SetOverrideTag("RenderType", "Opaque");
            if (m.renderQueue >= 2450 || m.renderQueue < 0) m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            return m;
        }

        private static Material _opaqueStone;

        /// <summary>Replaces every material on the cloned table (all wear states, LODs, submeshes) with an opaque stone material.</summary>
        public static void ApplyStoneMaterial(GameObject clone)
        {
            LogWearStates(clone, "before material swap");
            try
            {
                var stone = FindStoneMaterial();
                if (stone == null)
                {
                    Plugin.Log?.LogWarning("Stone Round Table: no vanilla stone material found; keeping the wood look.");
                    return;
                }
                if (_opaqueStone == null)
                {
                    Plugin.Log?.LogInfo($"Stone Round Table: source stone material {_stoneSource}: {DescribeMaterial(stone)}");
                    _opaqueStone = MakeOpaqueCopy(stone);
                    Plugin.Log?.LogInfo($"Stone Round Table: opaque copy: {DescribeMaterial(_opaqueStone)}");
                }
                int swapped = 0;
                var seen = new List<string>();
                foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    var mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;
                    foreach (var om in mats) if (om != null) seen.Add($"{r.name}:{om.name}");
                    var repl = new Material[mats.Length];
                    for (int i = 0; i < mats.Length; i++) repl[i] = _opaqueStone;
                    r.sharedMaterials = repl;
                    swapped++;
                }
                Plugin.Log?.LogInfo($"Stone Round Table: stone material applied to {swapped} renderers (original materials: {string.Join(", ", seen)}).");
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
