using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// Build-menu icons in the style of OdinsFoodBarrels: its barrel icons (OH_Blueberries, OH_Onions, OH_Carrots...)
    /// are 64 px pre-rendered snapshots of the filled barrel, seen from the front and slightly above, on a
    /// transparent background. We render the finished barrel prefab (with its fill) the same way with
    /// Jotunn's RenderManager.
    /// </summary>
    internal static class BarrelIcons
    {
        private const int RenderSize = 256;

        // Camera looks horizontally from +Z. Pitch tips the barrel's top toward the camera; yaw turns it slightly.
        // Tuned so the top opening shows about as much as in OdinsFoodBarrels' icons.
        private static readonly Quaternion ViewRotation = Quaternion.Euler(32f, 22f, 0f);

        public static Sprite Render(GameObject barrel, string label) => Render(barrel, label, false);

        /// <summary>
        /// fromBack: view the piece from its local -Z side (the room side of the Wall Weapon Rack, whose wall
        /// backplate is at z = 0). The object is turned 180 degrees about Y, with the same slight side yaw mirrored.
        /// </summary>
        public static Sprite Render(GameObject barrel, string label, bool fromBack)
        {
            GameObject proxy = null;
            try
            {
                // Dedicated servers run without a graphics device; skip icon rendering and use the item icon.
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;

                proxy = BuildProxy(barrel);
                if (proxy == null) return null;
                var req = new RenderManager.RenderRequest(proxy)
                {
                    Width = RenderSize,
                    Height = RenderSize,
                    Rotation = fromBack ? Quaternion.Euler(32f, 180f - 22f, 0f) : ViewRotation,
                    ParticleSimulationTime = -1f,
                };
                var sprite = RenderManager.Instance.Render(req);
                if (sprite == null || sprite.texture == null || sprite.texture.width <= 1)
                {
                    Plugin.Log?.LogWarning($"SupplyBarrels: could not render a barrel icon for {label}; using the item icon.");
                    return null;
                }
                var cropped = Crop(sprite) ?? sprite;
                Plugin.Log?.LogInfo($"SupplyBarrels: rendered barrel icon for {label} ({cropped.texture.width}x{cropped.texture.height}).");
                return cropped;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"SupplyBarrels: barrel icon for {label} failed ({e.Message}); using the item icon.");
                return null;
            }
            finally
            {
                if (proxy != null) UnityEngine.Object.DestroyImmediate(proxy);
            }
        }

        /// <summary>
        /// Mesh-only copy of the barrel's visible renderers, placed under an inactive root so no Awake runs,
        /// and active itself so RenderManager sees it. Skips lower LODs and the inactive "Open" barrel state.
        /// </summary>
        private static GameObject BuildProxy(GameObject barrel)
        {
            var lower = new HashSet<Renderer>();
            foreach (var lg in barrel.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = lg.GetLODs();
                if (lods == null || lods.Length < 2) continue;
                var top = new HashSet<Renderer>();
                foreach (var r in lods[0].renderers) if (r != null) top.Add(r);
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers)
                        if (r != null && !top.Contains(r)) lower.Add(r);
            }

            var inactiveRoot = new GameObject("sb_icon_root");
            inactiveRoot.SetActive(false);
            var proxy = new GameObject("sb_icon_" + barrel.name);
            proxy.transform.SetParent(inactiveRoot.transform, false);
            var toRoot = barrel.transform.worldToLocalMatrix;
            int copied = 0;
            try
            {
                foreach (var mf in barrel.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled || lower.Contains(mr)) continue;
                    if (!ActiveSelfChain(mf.transform, barrel.transform)) continue;
                    var c = new GameObject(mf.name);
                    c.transform.SetParent(proxy.transform, false);
                    Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
                    c.transform.localPosition = m.GetColumn(3);
                    Vector3 cx = m.GetColumn(0), cy = m.GetColumn(1), cz = m.GetColumn(2);
                    var sc = new Vector3(cx.magnitude, cy.magnitude, cz.magnitude);
                    if (Vector3.Dot(Vector3.Cross(cx, cy), cz) < 0f) sc.x = -sc.x;
                    c.transform.localScale = sc;
                    if (cz.sqrMagnitude > 1e-12f && cy.sqrMagnitude > 1e-12f)
                        c.transform.localRotation = Quaternion.LookRotation(cz, cy);
                    c.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    c.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
                    copied++;
                }
                foreach (var smr in barrel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr == null || smr.sharedMesh == null || !smr.enabled || lower.Contains(smr)) continue;
                    if (!ActiveSelfChain(smr.transform, barrel.transform)) continue;
                    var baked = new Mesh();
                    smr.BakeMesh(baked);
                    var c = new GameObject(smr.name);
                    c.transform.SetParent(proxy.transform, false);
                    Matrix4x4 m = toRoot * smr.transform.localToWorldMatrix;
                    c.transform.localPosition = m.GetColumn(3);
                    Vector3 cx = m.GetColumn(0), cy = m.GetColumn(1), cz = m.GetColumn(2);
                    c.transform.localScale = new Vector3(cx.magnitude, cy.magnitude, cz.magnitude);
                    if (cz.sqrMagnitude > 1e-12f && cy.sqrMagnitude > 1e-12f)
                        c.transform.localRotation = Quaternion.LookRotation(cz, cy);
                    c.AddComponent<MeshFilter>().sharedMesh = baked;
                    c.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    copied++;
                }
            }
            finally
            {
                proxy.transform.SetParent(null, false);
                UnityEngine.Object.DestroyImmediate(inactiveRoot);
            }
            if (copied == 0)
            {
                UnityEngine.Object.DestroyImmediate(proxy);
                return null;
            }
            proxy.SetActive(true);
            return proxy;
        }

        private static bool ActiveSelfChain(Transform t, Transform root)
        {
            while (t != null)
            {
                if (!t.gameObject.activeSelf) return false;
                if (t == root) break;
                t = t.parent;
            }
            return true;
        }

        /// <summary>Trims transparent borders (2 px margin), like OdinsFoodBarrels' tightly cropped icons.</summary>
        private static Sprite Crop(Sprite s)
        {
            var tex = s.texture;
            if (!tex.isReadable) return null;
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32();
            int minx = w, miny = h, maxx = -1, maxy = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a < 8) continue;
                    if (x < minx) minx = x;
                    if (x > maxx) maxx = x;
                    if (y < miny) miny = y;
                    if (y > maxy) maxy = y;
                }
            if (maxx < minx) return null;
            const int pad = 4;
            minx = Math.Max(0, minx - pad); miny = Math.Max(0, miny - pad);
            maxx = Math.Min(w - 1, maxx + pad); maxy = Math.Min(h - 1, maxy + pad);
            int cw = maxx - minx + 1, ch = maxy - miny + 1;
            var outTex = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
            var dst = new Color32[cw * ch];
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                    dst[y * cw + x] = px[(y + miny) * w + (x + minx)];
            outTex.SetPixels32(dst);
            outTex.Apply();
            outTex.filterMode = FilterMode.Bilinear;
            outTex.wrapMode = TextureWrapMode.Clamp;
            var sprite = Sprite.Create(outTex, new Rect(0, 0, cw, ch), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = s.name;
            return sprite;
        }
    }
}
