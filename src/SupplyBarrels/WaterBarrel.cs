using System;
using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;

namespace SupplyBarrels
{
    /// <summary>
    /// Water Barrel (sb_barrel_water): OdinsFoodBarrels' larger barrel (OH_CloudBerries, the Cloudberry Barrel:
    /// Mesh_53, rim top y 1.220, outer radius 0.526, inner opening radius ~0.371 near the top) with the cloudberries
    /// removed and a round water surface inside the rim at the Cloudberry Barrel's fill level. The surface uses the
    /// water material of Valharvest's full Water Well (water_well/water/WaterSurface (1), vanilla "water_hottub").
    /// Stores Valharvest's Water Bucket (water_bucket), the item the Water Well gives.
    /// </summary>
    internal static class WaterBarrel
    {
        public const string Prefab = "sb_barrel_water";
        public const string DisplayName = "Water Barrel";
        public const string WaterItem = "water_bucket";
        public const string LargeBarrel = "OH_CloudBerries";
        public const string WellPrefab = "water_well";
        private const string HolderName = "sb_visuals";
        private const string SurfaceName = "sb_water_surface";

        // Measured on OH_CloudBerries (root space): rim top 1.220; cloudberry tops 1.140..1.214 (median 1.182);
        // inner wall radius 0.371 at y 1.18.
        private const float LargeRimY = 1.220f;
        private const float CloudberryFillY = 1.182f;
        private const float LargeInnerRadius = 0.371f;

        private static Material _surfaceMat;
        private static string _surfaceSource;
        private static bool _builtLarge = true;

        public static BarrelDef MakeDef() => new BarrelDef
        {
            Prefab = Prefab, DisplayName = DisplayName, Item = WaterItem, ItemAmount = 0, Kind = PieceKind.WaterBarrel,
        };

        // ------------------------------------------------------------ registration

        public static bool Register(BarrelRuntime rt, bool inMainScene)
        {
            GameObject itemPrefab = Plugin.FindItemPrefab(WaterItem);
            if (itemPrefab == null || itemPrefab.GetComponent<ItemDrop>() == null)
            {
                if (inMainScene) Plugin.Log.LogWarning($"Skipping {DisplayName}: item prefab '{WaterItem}' not found (is Valharvest installed?).");
                return false;
            }

            bool large = true;
            GameObject basePrefab = Plugin.FindPrefabAnywhere(LargeBarrel);
            if (basePrefab != null && (basePrefab.GetComponent<Container>() == null || basePrefab.GetComponent<Piece>() == null)) basePrefab = null;
            if (basePrefab == null)
            {
                // Fallback: the regular (smaller) OdinsFoodBarrels barrel, scaled up to the larger barrel's size.
                large = false;
                basePrefab = Plugin.FindPrefabAnywhere(Plugin.OdinCarrotBarrel);
                if (basePrefab != null && basePrefab.GetComponent<Container>() == null) basePrefab = null;
            }
            if (basePrefab == null)
            {
                basePrefab = PrefabManager.Instance.GetPrefab("piece_chest_barrel") ?? PrefabManager.Instance.GetPrefab("piece_chest_wood");
            }
            if (basePrefab == null)
            {
                if (inMainScene) Plugin.Log.LogError($"{DisplayName}: no barrel base prefab found.");
                return false;
            }

            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(Prefab, basePrefab);
            if (clone == null) return false;
            var container = clone.GetComponent<Container>();
            if (container == null)
            {
                Plugin.Log.LogError($"{basePrefab.name} has no Container component; cannot build {DisplayName}.");
                return false;
            }
            container.m_width = Plugin.ColumnsOf(rt);
            container.m_height = Plugin.RowsOf(rt);
            container.m_name = DisplayName;

            var itemDrop = itemPrefab.GetComponent<ItemDrop>();
            Sprite icon = null;
            var icons = itemDrop.m_itemData?.m_shared?.m_icons;
            if (icons != null && icons.Length > 0) icon = icons[0];
            var piece = clone.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_craftingStation = null;
                piece.m_name = DisplayName;
                piece.m_description = $"Storage barrel for {itemDrop.m_itemData?.m_shared?.m_name ?? WaterItem}.";
                if (icon != null) piece.m_icon = icon;
                piece.m_enabled = rt.Enabled.Value;
            }

            int removed = 0;
            try
            {
                removed = large ? RemoveCloudberries(clone) : (basePrefab.name == Plugin.OdinCarrotBarrel ? Visuals.RemoveCarrots(clone) : 0);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Could not clear the fill from {DisplayName}: {e.Message}"); }

            if (!large)
            {
                try { ScaleToLargeBarrel(clone); }
                catch (Exception e) { Plugin.Log.LogWarning($"Could not scale {DisplayName} to the larger barrel size: {e.Message}"); }
            }

            if (Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value)
            {
                try { AddWaterSurface(clone, large); }
                catch (Exception e) { Plugin.Log.LogWarning($"Could not add the water surface to {DisplayName}: {e.Message}"); }
            }

            Sprite barrelIcon = BarrelIcons.Render(clone, DisplayName);
            if (barrelIcon != null)
            {
                icon = barrelIcon;
                if (piece != null) piece.m_icon = barrelIcon;
            }

            var cfg = new PieceConfig
            {
                Name = DisplayName,
                Description = piece != null ? piece.m_description : "",
                PieceTable = PieceTables.Hammer,
                Category = Plugin.CategoryOf(rt.Def),
                Icon = icon,
                Enabled = rt.Enabled.Value,
            };
            // Same cost as every other Supply Barrel: 15 Bronze Nails + 6 Fine Wood at a Workbench, fully refunded.
            cfg.CraftingStation = CraftingStations.Workbench;
            cfg.AddRequirement("BronzeNails", 15, true);
            cfg.AddRequirement("FineWood", 6, true);

            if (!PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg)))
            {
                Plugin.Log.LogError($"Jotunn refused to add piece {Prefab}.");
                return false;
            }
            rt.PrefabObject = clone;
            Plugin.ApplyPieceSettingsSafe(rt);
            if (inMainScene)
            {
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.CategoryOf(rt.Def)); }
                catch (Exception e) { Plugin.Log.LogWarning($"Late PieceTable registration note for {Prefab}: {e.Message}"); }
            }
            Plugin.Log.LogInfo($"SupplyBarrels: {DisplayName} built from {basePrefab.name}{(large ? " (larger barrel)" : " (fallback, scaled)")}, removed {removed} fill objects.");
            _builtLarge = large;
            return true;
        }

        /// <summary>Shows or hides the water surface on the prefab and placed Water Barrels after a visual config change.</summary>
        public static void RefreshLive()
        {
            bool show = Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value;
            if (Plugin.BarrelsByPrefab.TryGetValue(Prefab, out var rt) && rt.PrefabObject != null)
                ApplyVisual(rt.PrefabObject, show);
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<Container>())
                {
                    if (c == null || !c.gameObject.scene.IsValid()) continue;
                    var found = BarrelLookup.ForContainer(c);
                    if (found?.Def == null || found.Def.Prefab != Prefab) continue;
                    ApplyVisual(c.gameObject, show);
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: Water Barrel visual refresh failed: {e.Message}"); }
        }

        private static void ApplyVisual(GameObject barrel, bool show)
        {
            if (barrel == null) return;
            var holder = barrel.transform.Find(HolderName);
            if (!show)
            {
                if (holder != null) holder.gameObject.SetActive(false);
                return;
            }
            if (holder == null)
            {
                try { AddWaterSurface(barrel, _builtLarge); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Could not add the water surface to {DisplayName}: {e.Message}"); }
                holder = barrel.transform.Find(HolderName);
            }
            if (holder == null) return;
            holder.gameObject.SetActive(true);
            float scale = Plugin.VisualScale != null ? Mathf.Clamp(Plugin.VisualScale.Value, 0.2f, 3f) : 1f;
            var surface = holder.Find(SurfaceName);
            if (surface != null) surface.localScale = new Vector3(scale, 1f, scale);
            WearGuard.Sync(barrel);
        }

        // ------------------------------------------------------------ clearing the cloudberries

        /// <summary>Removes the cloudberry models (children named "model"/"model (n)") from Closed and Open.</summary>
        private static int RemoveCloudberries(GameObject barrel)
        {
            var toRemove = new List<GameObject>();
            CollectBerries(barrel.transform, toRemove);
            foreach (var go in toRemove)
            {
                if (go == null) continue;
                go.SetActive(false);
                UnityEngine.Object.DestroyImmediate(go);
            }
            Visuals.PruneLodGroups(barrel);
            WearGuard.Sync(barrel);
            return toRemove.Count;
        }

        private static void CollectBerries(Transform t, List<GameObject> list)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c == null) continue;
                if (c.name.StartsWith("model", StringComparison.OrdinalIgnoreCase) || UsesBerryMaterial(c.gameObject))
                {
                    list.Add(c.gameObject);
                    continue;
                }
                CollectBerries(c, list);
            }
        }

        private static bool UsesBerryMaterial(GameObject go)
        {
            var r = go.GetComponent<MeshRenderer>();
            if (r == null) return false;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || m.name == null) continue;
                if (m.name.Replace(" (Instance)", "").Equals("cloudberry", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ fallback scaling

        /// <summary>
        /// Fallback base (regular barrel): scale the root so the barrel's footprint and height match the larger
        /// Cloudberry Barrel (outer radius 0.526, rim top 1.220 above the bottom).
        /// </summary>
        private static void ScaleToLargeBarrel(GameObject clone)
        {
            if (!Visuals.TryGetWorldBounds(clone, out var wb)) return;
            Bounds lb = Visuals.TransformBounds(wb, clone.transform.worldToLocalMatrix);
            float halfWidth = Mathf.Max(lb.extents.x, lb.extents.z);
            if (halfWidth < 0.01f) return;
            float f = 0.526f / halfWidth;
            clone.transform.localScale = clone.transform.localScale * f;
            Plugin.Log.LogInfo($"SupplyBarrels: {DisplayName} fallback base scaled x{f:0.###} (half width {halfWidth:0.###}).");
        }

        // ------------------------------------------------------------ water surface

        private static void AddWaterSurface(GameObject barrel, bool large)
        {
            if (barrel.transform.Find(HolderName) != null) return;
            if (!Visuals.TryGetWorldBounds(barrel, out var wb))
            {
                Plugin.Log.LogWarning($"No renderers on {barrel.name}; skipping water surface.");
                return;
            }
            Bounds lb = Visuals.TransformBounds(wb, barrel.transform.worldToLocalMatrix);
            Vector3 center = lb.center;
            float rimY = lb.max.y;
            float bottom = lb.min.y;
            float halfWidth = Mathf.Max(lb.extents.x, lb.extents.z);

            float waterY, radius;
            string how;
            if (large)
            {
                // Cloudberry fill level measured from the OH_CloudBerries prefab itself when possible.
                float fillY = CloudberryFillY, rim = LargeRimY;
                if (TryMeasureCloudberryFill(out float mFill, out float mRim)) { fillY = mFill; rim = mRim; how = "measured"; }
                else how = "calibrated";
                waterY = rimY - (rim - fillY);
                radius = LargeInnerRadius * (halfWidth / 0.526f) - 0.006f;
            }
            else
            {
                // Same relative level: 0.038 below the rim on a 1.220-tall barrel.
                float h = Mathf.Max(rimY - bottom, 0.01f);
                waterY = rimY - (LargeRimY - CloudberryFillY) * (h / LargeRimY);
                radius = halfWidth * (LargeInnerRadius / 0.526f) - 0.006f;
                how = "fallback scaled";
            }

            var mat = GetSurfaceMaterial(barrel);
            var holder = new GameObject(HolderName);
            holder.transform.SetParent(barrel.transform, false);
            holder.layer = barrel.layer;
            var wet = new GameObject("sb_liquid_wet");
            wet.transform.SetParent(holder.transform, false);
            wet.layer = barrel.layer;
            wet.transform.localPosition = new Vector3(center.x, waterY - 0.028f, center.z);
            wet.AddComponent<MeshFilter>().sharedMesh = MakeDisc(radius * 0.98f, 48);
            var wetMr = wet.AddComponent<MeshRenderer>();
            wetMr.sharedMaterial = VisualsWetInterior();
            wetMr.shadowCastingMode = ShadowCastingMode.Off;
            var surf = new GameObject(SurfaceName);
            surf.transform.SetParent(holder.transform, false);
            surf.layer = barrel.layer;
            surf.transform.localPosition = new Vector3(center.x, waterY, center.z);
            surf.AddComponent<MeshFilter>().sharedMesh = MakeDisc(radius, 48);
            float scale = Plugin.VisualScale != null ? Mathf.Clamp(Plugin.VisualScale.Value, 0.2f, 3f) : 1f;
            surf.transform.localScale = new Vector3(scale, 1f, scale);
            var mr = surf.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            Plugin.Log.LogInfo($"SupplyBarrels: {DisplayName} water surface ({how}) at local y {waterY:0.###} (rim {rimY:0.###}), radius {radius:0.###}, material {_surfaceSource}.");
        }

        /// <summary>
        /// Reads the Cloudberry Barrel prefab: rim top = top of its barrel mesh, fill level = median top of its berries.
        /// </summary>
        private static bool TryMeasureCloudberryFill(out float fillY, out float rimY)
        {
            fillY = CloudberryFillY; rimY = LargeRimY;
            try
            {
                var src = Plugin.FindPrefabAnywhere(LargeBarrel);
                if (src == null) return false;
                var inv = src.transform.worldToLocalMatrix;
                float rim = float.MinValue;
                var tops = new List<float>();
                foreach (var mf in src.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null) continue;
                    Bounds b;
                    try { b = Visuals.TransformBounds(mf.sharedMesh.bounds, inv * mf.transform.localToWorldMatrix); }
                    catch (Exception) { continue; }
                    bool berry = mf.name.StartsWith("model", StringComparison.OrdinalIgnoreCase) || UsesBerryMaterial(mf.gameObject);
                    if (berry) tops.Add(b.max.y);
                    else if (ActiveChain(mf.transform, src.transform)) rim = Mathf.Max(rim, b.max.y);
                }
                if (tops.Count < 3 || rim == float.MinValue) return false;
                tops.Sort();
                float med = tops[tops.Count / 2];
                if (med >= rim || rim - med > 0.2f) return false;
                fillY = med; rimY = rim;
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"SupplyBarrels: could not measure the Cloudberry Barrel fill level ({e.Message}); using calibrated values.");
                return false;
            }
        }

        private static bool ActiveChain(Transform t, Transform root)
        {
            while (t != null)
            {
                if (!t.gameObject.activeSelf) return false;
                if (t == root) break;
                t = t.parent;
            }
            return true;
        }

        /// <summary>
        /// Water material: the full Water Well's surface material (water_well &gt; water &gt; WaterSurface (1)), cloned.
        /// Fallback: the Water Bucket's own water surface, then glossy blue-green Standard.
        /// </summary>
        private static Material GetSurfaceMaterial(GameObject barrel)
        {
            if (_surfaceMat != null) return _surfaceMat;
            Material src = null;
            try
            {
                var well = Plugin.FindPrefabAnywhere(WellPrefab);
                if (well != null)
                {
                    var water = well.transform.Find("water");
                    Transform ws = water != null ? water.Find("WaterSurface (1)") : null;
                    var r = ws != null ? ws.GetComponent<MeshRenderer>() : null;
                    src = PickWaterMaterial(r);
                    if (src == null && water != null)
                        foreach (var rr in water.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            src = PickWaterMaterial(rr);
                            if (src != null) break;
                        }
                    if (src != null) _surfaceSource = $"well {WellPrefab} ({src.name} / {(src.shader != null ? src.shader.name : "?")})";
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning($"SupplyBarrels: well water material lookup failed: {e.Message}"); }

            if (src == null)
            {
                try
                {
                    var bucket = Plugin.FindItemPrefab(WaterItem);
                    if (bucket != null)
                        foreach (var rr in bucket.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            src = PickWaterMaterial(rr);
                            if (src != null) { _surfaceSource = $"water bucket ({src.name})"; break; }
                        }
                }
                catch (Exception) { }
            }

            Material m;
            if (src != null) m = new Material(src);
            else
            {
                var sh = Shader.Find("Standard");
                if (sh == null)
                {
                    foreach (var r in barrel.GetComponentsInChildren<MeshRenderer>(true))
                        if (r != null && r.sharedMaterial != null) { sh = r.sharedMaterial.shader; break; }
                }
                m = new Material(sh);
                _surfaceSource = "fallback glossy Standard";
            }
            m.name = "sb_water_surface";
            bool wellLike = _surfaceSource != null && _surfaceSource.StartsWith("well", StringComparison.Ordinal);
            var c = new Color(0.22f, 0.42f, 0.40f, 0.46f);
            if (wellLike && m.HasProperty("_ColorTop"))
            {
                c = m.GetColor("_ColorTop");
                c.a = 0.46f;
            }
            // Custom/Water on a small barrel disc reads as solid paint. Use a player-safe
            // alpha-blended surface so the wet barrel interior shows through.
            m = MakeTranslucentLiquid(m, c, 0.46f, true);
            if (wellLike) SoftenWaves(m);
            _surfaceMat = m;
            return m;
        }

        /// <summary>
        /// Builds a translucent liquid material that actually blends in Valheim's player build.
        /// Sprites/Default and Unlit/Transparent are already used by stencil labels; Standard Fade
        /// is the glossy fallback when those are missing.
        /// </summary>
        internal static Material MakeTranslucentLiquid(Material src, Color tint, float alpha, bool glossy)
        {
            // Custom/LitParticles and Sprites/Default are compiled into Valheim's player and
            // actually alpha-blend. Standard Fade variants are stripped and render opaque.
            Shader sh = Shader.Find("Custom/LitParticles") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
            Material m = sh != null ? new Material(sh) : (src != null ? new Material(src) : new Material(Shader.Find("Diffuse")));
            m.name = src != null ? src.name + "_translucent" : "sb_liquid_translucent";
            tint.a = Mathf.Clamp01(alpha);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_RendererColor")) m.SetColor("_RendererColor", tint);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", tint);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Texture2D.whiteTexture);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            if (m.shader != null && m.shader.name.IndexOf("LitParticles", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                m.EnableKeyword("_ALPHABLEND_ON");
                m.SetOverrideTag("RenderType", "Transparent");
            }
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", glossy ? 0.92f : 0.35f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", glossy ? 0.92f : 0.35f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return m;
        }

        /// <summary>Keeps the well's look but calms wave displacement/foam, which is sized for the big well.</summary>
        private static void SoftenWaves(Material m)
        {
            try
            {
                if (m.HasProperty("_WaveHeight")) m.SetFloat("_WaveHeight", Mathf.Min(m.GetFloat("_WaveHeight"), 0.15f));
            }
            catch (Exception) { }
        }

        private static Material PickWaterMaterial(MeshRenderer r)
        {
            if (r == null) return null;
            Material first = null;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                if (first == null) first = m;
                if (m.name != null && m.name.IndexOf("hottub", StringComparison.OrdinalIgnoreCase) >= 0) return m;
            }
            return first;
        }

        /// <summary>Shared Water Well / Water Bucket surface material for barrel liquid fills.</summary>
        internal static Material SharedSurfaceMaterial(GameObject barrel) => GetSurfaceMaterial(barrel);

        /// <summary>Circular liquid disc used by the Water Barrel and by dynamic liquid fills.</summary>
        internal static Mesh SharedLiquidDisc(float radius) => MakeDisc(radius, 48);

        private static Material _wetMat;
        private static Material VisualsWetInterior()
        {
            if (_wetMat != null) return _wetMat;
            // Dark wet wood with a slight cool blue-teal shift so the interior reads as wood seen through water.
            _wetMat = MakeTranslucentLiquid(null, new Color(0.06f, 0.10f, 0.13f, 0.55f), 0.55f, false);
            _wetMat.name = "sb_water_wet_interior";
            return _wetMat;
        }

        /// <summary>Flat disc of radius r with separate top (normals up) and bottom (normals down) faces.</summary>
        private static Mesh MakeDisc(float r, int seg)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int b = v.Count;
                Vector3 nrm = side == 0 ? Vector3.up : Vector3.down;
                v.Add(Vector3.zero); n.Add(nrm); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    v.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                    n.Add(nrm);
                    uv.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a)));
                }
                for (int i = 0; i < seg; i++)
                {
                    int j = (i + 1) % seg;
                    if (side == 0) { tris.Add(b); tris.Add(b + 1 + j); tris.Add(b + 1 + i); }   // top, seen from above
                    else { tris.Add(b); tris.Add(b + 1 + i); tris.Add(b + 1 + j); }            // bottom
                }
            }
            var mesh = new Mesh { name = "sb_water_disc" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.SetNormals(n);
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            mesh.SetColors(cols);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
