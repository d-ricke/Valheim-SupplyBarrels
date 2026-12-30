using System;
using System.Collections.Generic;
using System.Linq;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>Prefab-asset and crafting-station lookup shared by every piece builder.</summary>
    internal static class PrefabUtil
    {
        public static GameObject FindPrefabAsset(string name, bool needContainer = false, bool needPiece = false)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var go = PrefabManager.Instance.GetPrefab(name);
            if (Satisfies(go, needContainer, needPiece)) return go;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (c == null || c.name != name || c.scene.IsValid()) continue;
                    if (Satisfies(c, needContainer, needPiece)) return c;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: search for {name} failed: {e.Message}"); }
            return null;
        }

        private static bool Satisfies(GameObject go, bool needContainer, bool needPiece)
        {
            if (go == null) return false;
            if (needContainer && go.GetComponent<Container>() == null) return false;
            if (needPiece && go.GetComponent<Piece>() == null) return false;
            return true;
        }

        public static CraftingStation FindStation(string prefabName)
        {
            try
            {
                var go = PrefabManager.Instance.GetPrefab(prefabName);
                if (go == null)
                    foreach (var c in Resources.FindObjectsOfTypeAll<CraftingStation>())
                        if (c != null && (c.gameObject.name == prefabName || c.name == prefabName)) { go = c.gameObject; break; }
                return go != null ? go.GetComponent<CraftingStation>() : null;
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>DX11-safe Custom/Piece material helpers. Never assign a 2D texture to a non-2D shader slot.</summary>
    internal static class MaterialUtil
    {
        public static bool Is2DShaderProperty(Material m, string slot)
        {
            try
            {
                if (m == null) return false;
                var sh = m.shader;
                if (sh == null) return m.HasProperty(slot);
                int n = sh.GetPropertyCount();
                for (int i = 0; i < n; i++)
                {
                    if (sh.GetPropertyName(i) != slot) continue;
                    if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture) return false;
                    return sh.GetPropertyTextureDimension(i) == UnityEngine.Rendering.TextureDimension.Tex2D;
                }
                return m.HasProperty(slot);
            }
            catch (Exception) { return m != null && m.HasProperty(slot); }
        }

        public static void SetIf2D(Material m, string slot, Texture tex)
        {
            if (m == null || !m.HasProperty(slot)) return;
            if (!Is2DShaderProperty(m, slot)) return;
            m.SetTexture(slot, tex);
            m.SetTextureScale(slot, Vector2.one);
            m.SetTextureOffset(slot, Vector2.zero);
        }

        public static void FinishOpaque(Material m)
        {
            if (m == null) return;
            foreach (var p in new[] { "_Cutoff", "_Moss", "_MossAmount", "_Wear", "_Snow", "_SnowAmount" })
                if (m.HasProperty(p)) m.SetFloat(p, 0f);
            foreach (var k in new[] { "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON", "_METALLICGLOSSMAP", "_SPECGLOSSMAP", "_EMISSION" })
                m.DisableKeyword(k);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
        }

        public static Material NewPieceMaterial(Material src, string name)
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
    }

    /// <summary>Display rebuild helpers: destroy children immediately so rebuilds never leak Unity objects.</summary>
    internal static class DisplayUtil
    {
        public static void ClearChildren(Transform holder)
        {
            if (holder == null) return;
            for (int i = holder.childCount - 1; i >= 0; i--)
            {
                var c = holder.GetChild(i);
                if (c == null) continue;
                c.gameObject.SetActive(false);
                UnityEngine.Object.DestroyImmediate(c.gameObject);
            }
            WearGuard.Sync(holder.gameObject);
        }

        public static void RefreshLive<T>(List<T> live, Action<T> refresh) where T : class
        {
            if (live == null || refresh == null) return;
            foreach (var d in live.ToArray())
            {
                if (d == null) continue;
                try { refresh(d); }
                catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: display refresh failed: {e.Message}"); }
            }
        }
    }
}
