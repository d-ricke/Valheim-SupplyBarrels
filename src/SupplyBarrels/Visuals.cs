using System;
using System.Collections.Generic;
using UnityEngine;

namespace SupplyBarrels
{
    internal static class Visuals
    {
        private const string HolderName = "sb_visuals";

        // ---------------------------------------------------------------- carrots

        /// <summary>
        /// Removes the carrot pile from a clone of OdinsFoodBarrels' OH_Carrots.
        /// In that prefab every carrot is its own child GameObject ("carrot", "carrot (1)" ... "carrot (8)")
        /// under New/Closed, each with a "blast" child for the greens; the barrel itself is the
        /// Mesh_72 mesh (material fi_village_wood3) on Closed. Returns how many carrot objects were removed.
        /// </summary>
        public static int RemoveCarrots(GameObject barrel)
        {
            var toRemove = new List<GameObject>();
            CollectCarrots(barrel.transform, toRemove);
            foreach (var go in toRemove)
            {
                if (go == null) continue;
                go.SetActive(false);
                UnityEngine.Object.DestroyImmediate(go);
            }
            PruneLodGroups(barrel);
            return toRemove.Count;
        }

        private static void CollectCarrots(Transform t, List<GameObject> list)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c == null) continue;
                if (IsCarrotName(c.name) || UsesCarrotMaterial(c.gameObject))
                {
                    list.Add(c.gameObject); // children (greens) go with it
                    continue;
                }
                CollectCarrots(c, list);
            }
        }

        private static bool IsCarrotName(string n) =>
            n != null && n.StartsWith("carrot", StringComparison.OrdinalIgnoreCase);

        private static bool UsesCarrotMaterial(GameObject go)
        {
            var r = go.GetComponent<MeshRenderer>();
            if (r == null) return false;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || m.name == null) continue;
                var n = m.name.Replace(" (Instance)", "");
                if (n.Equals("carrot", StringComparison.OrdinalIgnoreCase) ||
                    n.Equals("carrot_blast", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>Drops LOD entries whose renderer was destroyed with the carrots.</summary>
        internal static void PruneLodGroups(GameObject root)
        {
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true))
            {
                if (lod == null) continue;
                try
                {
                    var lods = lod.GetLODs();
                    for (int i = 0; i < lods.Length; i++)
                    {
                        var kept = new List<Renderer>();
                        foreach (var r in lods[i].renderers)
                            if (r != null) kept.Add(r);
                        lods[i].renderers = kept.ToArray();
                    }
                    lod.SetLODs(lods);
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogWarning($"SupplyBarrels: could not prune LODGroup on {root.name}: {e.Message}");
                }
            }
        }

        // ---------------------------------------------------------------- pile

        private enum Shape { Round, Long, Flat }

        private struct Slot
        {
            public float X;        // offset from the barrel centre, in units of the inner radius
            public float Z;
            public int Layer;      // 0 = lower visible layer, 1 = upper layer
            public float YawDeg;   // spin around Y (long items: direction of the long axis)
            public float TiltDeg;  // small tilt for a natural look
            public Slot(float x, float z, int layer, float yaw, float tilt) { X = x; Z = z; Layer = layer; YawDeg = yaw; TiltDeg = tilt; }
        }

        // Round / compact items: lower layer of 9 (centre + ring of 8), upper layer of 6 nestled in the gaps.
        // Modelled on OH_Onions (18 onions, ~0.24 of the opening across) and OH_Turnips (14 turnips, ~0.19).
        private static readonly Slot[] RoundLayout =
        {
            new Slot( 0.00f,  0.00f, 0,   0f,  6f),
            new Slot( 0.72f,  0.00f, 0,  40f, 10f),
            new Slot( 0.51f,  0.51f, 0,  95f,  8f),
            new Slot( 0.00f,  0.72f, 0, 150f, 10f),
            new Slot(-0.51f,  0.51f, 0, 200f,  8f),
            new Slot(-0.72f,  0.00f, 0, 260f, 10f),
            new Slot(-0.51f, -0.51f, 0, 310f,  8f),
            new Slot( 0.00f, -0.72f, 0,  20f, 10f),
            new Slot( 0.51f, -0.51f, 0,  75f,  8f),
            new Slot( 0.36f,  0.21f, 1, 130f, 14f),
            new Slot( 0.00f,  0.42f, 1, 185f, 12f),
            new Slot(-0.36f,  0.21f, 1, 240f, 14f),
            new Slot(-0.36f, -0.21f, 1, 300f, 12f),
            new Slot( 0.00f, -0.42f, 1, 350f, 14f),
            new Slot( 0.36f, -0.21f, 1,  55f, 12f),
        };

        // Long items (corn, bone fragments, feathers, crystal...): laid on their side.
        // Lower layer of 6 in two rows of 3, upper layer of 6 turned about 90 degrees across them.
        private static readonly Slot[] LongLayout =
        {
            new Slot(-0.46f,  0.36f, 0,   8f, 0f),
            new Slot( 0.00f,  0.40f, 0,  -6f, 0f),
            new Slot( 0.46f,  0.36f, 0,   5f, 0f),
            new Slot(-0.46f, -0.36f, 0,  -7f, 0f),
            new Slot( 0.00f, -0.40f, 0,   6f, 0f),
            new Slot( 0.46f, -0.36f, 0,  -4f, 0f),
            new Slot(-0.36f,  0.46f, 1,  78f, 0f),
            new Slot(-0.40f,  0.00f, 1,  84f, 0f),
            new Slot(-0.36f, -0.46f, 1,  74f, 0f),
            new Slot( 0.36f,  0.46f, 1, 102f, 0f),
            new Slot( 0.40f,  0.00f, 1,  96f, 0f),
            new Slot( 0.36f, -0.46f, 1, 106f, 0f),
        };

        // Flat items: laid flat, lower layer of 4 side by side, upper layer of 4 turned 45 degrees on top.
        private static readonly Slot[] FlatLayout =
        {
            new Slot(-0.36f,  0.36f, 0,  10f, 0f),
            new Slot( 0.36f,  0.36f, 0, 100f, 0f),
            new Slot(-0.36f, -0.36f, 0, 190f, 0f),
            new Slot( 0.36f, -0.36f, 0, 280f, 0f),
            new Slot(-0.30f,  0.00f, 1,  55f, 0f),
            new Slot( 0.00f,  0.30f, 1, 145f, 0f),
            new Slot( 0.30f,  0.00f, 1, 235f, 0f),
            new Slot( 0.00f, -0.30f, 1, 325f, 0f),
        };

        // Item size targets, as a fraction of the barrel's inner opening diameter.
        // OH_Onions: onions ~0.24 of the opening; OH_Turnips: turnip bodies ~0.19; OH_Blueberries: berries ~0.135.
        private const float RoundSize = 0.32f;
        private const float LongLength = 0.55f;
        private const float LongMaxThickness = 0.30f;
        private const float FlatWidth = 0.55f;

        /// <summary>
        /// Adds a fill of the stored item.
        /// openTop = true (clone of OH_Carrots): the fill sits inside the open rim, right at the top,
        /// like the blueberries, onions and turnips in OdinsFoodBarrels. openTop = false (fallback
        /// piece_chest_barrel / piece_chest_wood): the same fill sits on top of the closed lid.
        /// </summary>
        public static void AddItemPile(GameObject barrel, GameObject itemPrefab, float scaleMul, bool openTop)
        {
            if (barrel.transform.Find(HolderName) != null) return;

            if (!TryGetWorldBounds(barrel, out var worldBounds))
            {
                Plugin.Log.LogWarning($"No renderers on barrel {barrel.name}; skipping item visuals.");
                return;
            }

            // Work in the barrel root's local space so placement is independent of where the prefab sits.
            var invRoot = barrel.transform.worldToLocalMatrix;
            Bounds lb = TransformBounds(worldBounds, invRoot);
            Vector3 center = lb.center;
            float halfWidth = Mathf.Max(lb.extents.x, lb.extents.z);
            float height = lb.size.y;

            float rimY, rimRadius;
            if (openTop)
            {
                // Measured on OH_Carrots (root space): bottom -0.230, rim top 0.702, outer radius 0.402,
                // inner opening radius ~0.285.
                rimY = lb.max.y;
                rimRadius = halfWidth * 0.71f;
            }
            else
            {
                rimY = lb.max.y;
                rimRadius = halfWidth * 0.80f;
            }
            float opening = rimRadius * 2f;
            float mul = Mathf.Clamp(scaleMul, 0.2f, 3f);

            var holder = new GameObject(HolderName);
            holder.transform.SetParent(barrel.transform, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;
            holder.layer = barrel.layer;

            // Measure the item in its own rest pose (prefab root space), so odd prefab rotations don't skew it.
            var sample = MakeVisual(itemPrefab, holder.transform);
            if (sample == null || !TryGetWorldBounds(sample, out var sampleWorld))
            {
                if (sample != null) UnityEngine.Object.DestroyImmediate(sample);
                UnityEngine.Object.DestroyImmediate(holder);
                Plugin.Log.LogWarning($"Item prefab {itemPrefab.name} has no visible mesh; skipping item visuals.");
                return;
            }
            Bounds ib = TransformBounds(sampleWorld, holder.transform.worldToLocalMatrix);
            UnityEngine.Object.DestroyImmediate(sample);

            Vector3 size = ib.size;
            int thin = SmallestAxis(size), lng = LargestAxis(size);
            float d0 = size[thin], d2 = size[lng], d1 = size.x + size.y + size.z - d0 - d2;
            Shape shape;
            if (d2 > 0.0001f && d0 / d2 < 0.30f && d1 / d2 > 0.45f) shape = Shape.Flat;
            else if (d1 > 0.0001f && d2 / d1 > 1.6f) shape = Shape.Long;
            else shape = Shape.Round;

            // Scale from the item's own measured size.
            float scale;
            Slot[] layout;
            switch (shape)
            {
                case Shape.Long:
                    scale = LongLength * opening / Mathf.Max(d2, 0.0001f);
                    if (d1 * scale > LongMaxThickness * opening) scale = LongMaxThickness * opening / d1;
                    layout = LongLayout;
                    break;
                case Shape.Flat:
                    scale = FlatWidth * opening / Mathf.Max(d2, 0.0001f);
                    layout = FlatLayout;
                    break;
                default:
                    scale = RoundSize * opening / Mathf.Max(d2, 0.0001f);
                    layout = RoundLayout;
                    break;
            }
            scale *= mul;

            // Base rotations: long items lie with their long axis along X, flat items lie with their thin axis up.
            Quaternion align = Quaternion.identity;
            if (shape == Shape.Long && lng != 0) align = Quaternion.FromToRotation(Axis(lng), Vector3.right);
            if (shape == Shape.Flat && thin != 1) align = Quaternion.FromToRotation(Axis(thin), Vector3.up);

            var placed = new List<GameObject>();
            var bounds = new List<Bounds>();
            var layers = new List<int>();
            for (int i = 0; i < layout.Length; i++)
            {
                var vis = MakeVisual(itemPrefab, holder.transform);
                if (vis == null) continue;
                var slot = layout[i];

                vis.transform.localScale = vis.transform.localScale * scale;
                Quaternion pose = Quaternion.Euler(0f, slot.YawDeg, 0f) * align;
                if (slot.TiltDeg != 0f)
                {
                    float td = (slot.YawDeg + 90f) * Mathf.Deg2Rad;
                    pose = Quaternion.AngleAxis(slot.TiltDeg, new Vector3(Mathf.Cos(td), 0f, Mathf.Sin(td))) * pose;
                }
                vis.transform.localRotation = pose * vis.transform.localRotation;

                if (!TryGetLocalBounds(vis, invRoot, out var b))
                {
                    UnityEngine.Object.DestroyImmediate(vis);
                    continue;
                }

                // Keep the item inside the rim: if any bounds corner is outside the opening circle,
                // shift the item toward the centre until it fits (or centre it if it is too big).
                Vector3 c0 = b.center;
                float px = center.x + slot.X * rimRadius;
                float pz = center.z + slot.Z * rimRadius;
                vis.transform.localPosition += new Vector3(px - c0.x, 0f, pz - c0.z);
                if (!TryGetLocalBounds(vis, invRoot, out b))
                {
                    UnityEngine.Object.DestroyImmediate(vis);
                    continue;
                }
                Vector3 shift = FitInsideCircle(b, center, rimRadius * 0.98f);
                if (shift != Vector3.zero)
                {
                    vis.transform.localPosition += shift;
                    if (!TryGetLocalBounds(vis, invRoot, out b))
                    {
                        UnityEngine.Object.DestroyImmediate(vis);
                        continue;
                    }
                }
                placed.Add(vis);
                bounds.Add(b);
                layers.Add(slot.Layer);
            }

            if (placed.Count == 0)
            {
                UnityEngine.Object.DestroyImmediate(holder);
                return;
            }

            // Heights. The lower layer fills the opening with its tops just under the rim;
            // the upper layer rests on the lower layer and peeks above the rim.
            float lowerH = 0f, upperH = 0f;
            for (int i = 0; i < placed.Count; i++)
            {
                if (layers[i] == 0) lowerH = Mathf.Max(lowerH, bounds[i].size.y);
                else upperH = Mathf.Max(upperH, bounds[i].size.y);
            }
            if (lowerH <= 0f) lowerH = upperH;
            float lowerTop = openTop ? rimY - 0.015f * height : rimY + lowerH;
            float upperBottom = openTop ? lowerTop - 0.40f * lowerH : lowerTop - 0.30f * lowerH;
            float maxAbove = rimY + 0.35f * opening;

            for (int i = 0; i < placed.Count; i++)
            {
                var b = bounds[i];
                float dy;
                if (layers[i] == 0)
                    dy = openTop ? lowerTop - b.max.y : rimY - b.min.y;
                else
                {
                    dy = upperBottom - b.min.y;
                    if (b.max.y + dy > maxAbove) dy = maxAbove - b.max.y;
                }
                placed[i].transform.localPosition += new Vector3(0f, dy, 0f);
            }

            Plugin.Log.LogInfo($"SupplyBarrels: {barrel.name} fill: {shape}, {placed.Count} items, item size {size.x:0.###}x{size.y:0.###}x{size.z:0.###}, scale {scale:0.###}.");
        }

        /// <summary>XZ shift that brings all bounds corners within 'limit' of the barrel centre (0,c.z / c.x).</summary>
        private static Vector3 FitInsideCircle(Bounds b, Vector3 center, float limit)
        {
            Vector3 total = Vector3.zero;
            for (int iter = 0; iter < 6; iter++)
            {
                // corner farthest from the centre
                float worst = 0f; Vector3 worstDir = Vector3.zero;
                for (int i = 0; i < 4; i++)
                {
                    float x = ((i & 1) == 0 ? b.min.x : b.max.x) + total.x;
                    float z = ((i & 2) == 0 ? b.min.z : b.max.z) + total.z;
                    float dx = x - center.x, dz = z - center.z;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > worst) { worst = d; worstDir = new Vector3(dx, 0f, dz); }
                }
                if (worst <= limit || worst < 0.00001f) break;
                // move toward the centre by the overflow
                Vector3 step = -worstDir / worst * (worst - limit);
                total += step;
            }
            // If the item is wider than the opening, centre it.
            float halfDiag = new Vector2(b.extents.x, b.extents.z).magnitude;
            if (halfDiag > limit * 1.4f)
                total = new Vector3(center.x - b.center.x, 0f, center.z - b.center.z);
            return total;
        }

        private static int SmallestAxis(Vector3 s)
        {
            if (s.x <= s.y && s.x <= s.z) return 0;
            if (s.y <= s.z) return 1;
            return 2;
        }

        private static int LargestAxis(Vector3 s)
        {
            if (s.x >= s.y && s.x >= s.z) return 0;
            if (s.y >= s.z) return 1;
            return 2;
        }

        private static Vector3 Axis(int i) => i == 0 ? Vector3.right : (i == 1 ? Vector3.up : Vector3.forward);

        internal static GameObject MakeVisual(GameObject itemPrefab, Transform parent)
        {
            bool wasActive = itemPrefab.activeSelf;
            GameObject vis;
            // Instantiate from an inactive copy so no Awake/OnEnable runs on ItemDrop, ZNetView, etc.
            if (wasActive) itemPrefab.SetActive(false);
            try
            {
                vis = UnityEngine.Object.Instantiate(itemPrefab, parent, false);
            }
            finally
            {
                if (wasActive) itemPrefab.SetActive(true);
            }
            if (vis == null) return null;
            vis.name = "sb_item_visual";
            Strip(vis);
            SetLayerRecursive(vis.transform, parent.gameObject.layer);
            vis.SetActive(true);
            return vis;
        }

        private static void Strip(GameObject root)
        {
            var comps = root.GetComponentsInChildren<Component>(true);
            // Pass 1: scripts (MonoBehaviours such as ItemDrop, ZNetView, ZSyncTransform, Floating).
            foreach (var c in comps)
            {
                if (c == null) continue;
                if (c is MonoBehaviour) SafeDestroy(c);
            }
            // Pass 2: physics and everything else that is not a mesh or transform.
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                if (c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer) continue;
                SafeDestroy(c);
            }
        }

        private static void SafeDestroy(Component c)
        {
            try { UnityEngine.Object.DestroyImmediate(c); }
            catch (Exception) { /* dependency order; a later pass or leftover inert component is harmless while inactive */ }
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
        }

        internal static bool TryGetLocalBounds(GameObject go, Matrix4x4 worldToLocal, out Bounds bounds)
        {
            if (!TryGetWorldBounds(go, out var wb)) { bounds = new Bounds(); return false; }
            bounds = TransformBounds(wb, worldToLocal);
            return true;
        }

        private static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            var r = new Bounds();
            bool any = false;
            Encapsulate(ref r, ref any, b, m);
            return r;
        }

        public static bool TryGetBounds(GameObject go, out Bounds bounds) => TryGetWorldBounds(go, out bounds);

        private static bool TryGetWorldBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;
                if (!ActiveUnder(mf.transform, go.transform)) continue;
                Encapsulate(ref bounds, ref any, mf.sharedMesh.bounds, mf.transform.localToWorldMatrix);
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || !smr.enabled) continue;
                Encapsulate(ref bounds, ref any, smr.sharedMesh.bounds, smr.transform.localToWorldMatrix);
            }
            return any;
        }

        // Prefab assets are not in a scene, so activeInHierarchy is unreliable; walk activeSelf instead.
        private static bool ActiveUnder(Transform t, Transform root)
        {
            while (t != null)
            {
                if (!t.gameObject.activeSelf) return false;
                if (t == root) break;
                t = t.parent;
            }
            return true;
        }

        private static void Encapsulate(ref Bounds total, ref bool any, Bounds local, Matrix4x4 m)
        {
            Vector3 c = local.center, e = local.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    c.x + ((i & 1) == 0 ? -e.x : e.x),
                    c.y + ((i & 2) == 0 ? -e.y : e.y),
                    c.z + ((i & 4) == 0 ? -e.z : e.z));
                var w = m.MultiplyPoint3x4(corner);
                if (!any) { total = new Bounds(w, Vector3.zero); any = true; }
                else total.Encapsulate(w);
            }
        }
    }
}
