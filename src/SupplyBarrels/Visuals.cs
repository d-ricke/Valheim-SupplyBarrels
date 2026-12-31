using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SupplyBarrels
{
    internal static class Visuals
    {
        internal const string HolderName = "sb_visuals";

        /// <summary>Rebuilds barrel fills on prefabs and placed barrels after Show Items On Top / Visual Item Scale change.</summary>
        public static void RefreshLiveBarrels()
        {
            bool show = Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value;
            float scale = Plugin.VisualScale != null ? Plugin.VisualScale.Value : 1f;
            foreach (var rt in Plugin.BarrelsByPrefab.Values)
            {
                if (rt?.Def == null || (rt.Def.Kind != PieceKind.Barrel && rt.Def.Kind != PieceKind.SupplyBarrel)) continue;
                if (rt.PrefabObject != null) RebuildBarrelFill(rt.PrefabObject, rt, show, scale);
            }
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<Container>())
                {
                    if (c == null) continue;
                    var rt = BarrelLookup.ForContainer(c);
                    if (rt?.Def == null || (rt.Def.Kind != PieceKind.Barrel && rt.Def.Kind != PieceKind.SupplyBarrel)) continue;
                    if (c.gameObject.scene.IsValid() == false) continue;
                    RebuildBarrelFill(c.gameObject, rt, show, scale);
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: live barrel visual refresh failed: {e.Message}"); }
        }

        private static void RebuildBarrelFill(GameObject barrel, BarrelRuntime rt, bool show, float scale)
        {
            if (barrel == null || rt?.Def == null) return;
            // Runtime BarrelContentsDisplay owns the fill on uniform / dynamic barrels.
            if (barrel.GetComponent<BarrelContentsDisplay>() != null) return;
            var old = barrel.transform.Find(HolderName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            if (!show) return;
            var itemPrefab = Plugin.FindItemPrefab(rt.Def.Item);
            if (itemPrefab == null) return;
            // Open-top OdinsFoodBarrels clones keep a "New" child. Uniform 1x1 barrels are always open-top.
            bool openTop = UniformBarrel.IsUniform(barrel) || barrel.transform.Find("New") != null;
            try
            {
                if (string.Equals(rt.Def.Item, "rice", StringComparison.OrdinalIgnoreCase))
                    AddRiceFill(barrel, itemPrefab, scale, openTop);
                else if (IsOatItem(rt.Def.Item))
                    AddOatFill(barrel, itemPrefab, scale, openTop);
                else if (IsSheafItem(rt.Def.Item))
                    AddSheafFill(barrel, itemPrefab, scale, rt.Def.Item);
                else
                    AddItemPile(barrel, itemPrefab, scale, openTop, rt.Def.Item);
                if (UniformBarrel.IsUniform(barrel) && !IsSheafItem(rt.Def.Item))
                {
                    var fill = barrel.transform.Find(HolderName);
                    if (fill != null)
                    {
                        bool liquid = IsLiquidFillItem(rt.Def.Item) || fill.Find("sb_liquid_surface") != null;
                        bool grainBed = string.Equals(rt.Def.Item, "rice", StringComparison.OrdinalIgnoreCase) || IsOatItem(rt.Def.Item);
                        if (!liquid && !grainBed)
                            RaiseMoundAboveRim(barrel, fill.gameObject);
                        if (!liquid && IsCornItem(rt.Def.Item))
                            RaiseCornMound(barrel, fill.gameObject);
                        if (!liquid) ClampFillToBarrel(barrel, fill.gameObject);
                        if (!liquid) SeatFillBed(barrel, fill.gameObject, rt.Def.Item);
                    }
                }
                else if (UniformBarrel.IsUniform(barrel))
                {
                    var fill = barrel.transform.Find(HolderName);
                    if (fill != null) ClampFillToBarrel(barrel, fill.gameObject);
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: could not rebuild fill on {rt.Def.DisplayName}: {e.Message}"); }
            WearGuard.Sync(barrel);
        }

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
            WearGuard.Sync(barrel);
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

        // 0.0.30: items keep their natural dropped size (1.0) unless they cannot fit the opening.
        // Round/lump items may occupy up to ~0.44 of the opening; long items (carrots, bones) up to ~0.75.
        // Shrink is gentle (targetMax / d) and never goes below 0.50 of the natural dropped scale.
        private const float NaturalScaleFloor = 0.50f;
        private const float RoundFitFraction = 0.44f;
        private const float LongFitFraction = 0.75f;
        private const float MicroExtent = 0.012f;
        private const float MicroTarget = 0.036f;

        /// <summary>
        /// Adds a fill of the stored item.
        /// openTop = true (clone of OH_Carrots): the fill sits inside the open rim, right at the top,
        /// like the blueberries, onions and turnips in OdinsFoodBarrels. openTop = false (fallback
        /// piece_chest_barrel / piece_chest_wood): the same fill sits on top of the closed lid.
        /// </summary>
        public static void AddItemPile(GameObject barrel, GameObject itemPrefab, float scaleMul, bool openTop, string itemName = null)
        {
            if (barrel.transform.Find(HolderName) != null) return;

            string displayName = ItemDisplayName(itemPrefab);
            if (IsLiquidFillItem(itemName) || IsLiquidFillItem(displayName) || IsLiquidFillItem(itemPrefab != null ? itemPrefab.name : null))
            {
                AddLiquidFill(barrel, itemPrefab, scaleMul, openTop, FirstNonEmpty(itemName, itemPrefab != null ? itemPrefab.name : null, displayName));
                return;
            }
            if (IsOatItem(itemName) || IsOatItem(displayName) || IsOatItem(itemPrefab != null ? itemPrefab.name : null))
            {
                AddOatFill(barrel, itemPrefab, scaleMul, openTop);
                return;
            }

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
            if (UniformBarrel.IsUniform(barrel))
            {
                // 0.0.23 uniform 1x1 barrel: known rim and inner opening, centred on the root.
                center = new Vector3(0f, center.y, 0f);
                rimY = UniformBarrel.Height;
                rimRadius = UniformBarrel.InnerRadius;
                height = UniformBarrel.Height;
            }
            else if (openTop)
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
            var sample = MakeFillVisual(itemPrefab, holder.transform, itemName, 0);
            if (sample == null || !TryGetWorldBounds(sample, out var sampleWorld))
            {
                if (sample != null) UnityEngine.Object.DestroyImmediate(sample);
                UnityEngine.Object.DestroyImmediate(holder);
                Plugin.Log.LogWarning($"Item prefab {itemPrefab.name} has no visible mesh; skipping item visuals.");
                return;
            }
            Bounds ib = TransformBounds(sampleWorld, holder.transform.worldToLocalMatrix);

            // Pile drops (BoneFragments, BronzeNails, IronNails, and any other drop made of several loose
            // pieces): split the pile into its separate pieces so single pieces can be spread over the rim.
            var parts = new List<GameObject>();
            string splitNote = "";
            try
            {
                // Berries, onions and turnips stay as whole drops. Splitting a raspberry cluster or a
                // turnip/onion mesh (Onion reuses the turnip mesh) made d2 tiny and the copies huge or odd.
                if (KeepWholeDrop(itemName) || IsBlackMarbleItem(itemName) || IsFeatherItem(itemName))
                {
                    parts = new List<GameObject>();
                    splitNote = IsBlackMarbleItem(itemName) ? "cubic marble chunks"
                        : (IsFeatherItem(itemName) ? "procedural icon feathers" : "kept whole drop");
                }
                else parts = SplitPile(sample, itemName, ib, out splitNote);
            }
            catch (Exception e) { parts = new List<GameObject>(); splitNote = "split failed: " + e.Message; }
            UnityEngine.Object.DestroyImmediate(sample);
            bool fromParts = parts.Count >= 2;
            if (fromParts)
            {
                ib = MedianPartBounds(parts, holder.transform);
            }

            Vector3 size = ib.size;
            int thin = SmallestAxis(size), lng = LargestAxis(size);
            float d0 = size[thin], d2 = size[lng], d1 = size.x + size.y + size.z - d0 - d2;
            Shape shape;
            if (d2 > 0.0001f && d0 / d2 < 0.30f && d1 / d2 > 0.45f) shape = Shape.Flat;
            else if (d1 > 0.0001f && d2 / d1 > 1.6f) shape = Shape.Long;
            else shape = Shape.Round;
            // Stems, leaves and turnip greens must not flip these drops onto the Long layout.
            if (KeepRoundProduce(itemName)) shape = Shape.Round;

            // 0.0.30: start from the item's natural dropped size. Only shrink when the measured
            // extent cannot sit cleanly in the opening, and never below 50% of that natural size.
            Slot[] layout;
            switch (shape)
            {
                case Shape.Long:
                    layout = LongLayout;
                    break;
                case Shape.Flat:
                    layout = FlatLayout;
                    break;
                default:
                    layout = RoundLayout;
                    break;
            }

            // A pile that could not be split: one copy of the pile, spread over the whole opening,
            // instead of several shrunken piles pulled into the middle.
            bool wholePile = !fromParts && IsPileItem(itemName);
            if (wholePile) shape = Shape.Flat;

            float fitExtent = FitExtent(size, d1, d2, shape, itemName, wholePile);
            float fitFraction = FitFraction(shape, itemName, wholePile);
            float scale = NaturalScaleForOpening(fitExtent, opening, fitFraction, mul);
            // Oat drops are large clusters; keep them at the 0.50 floor so the barrel fills with smaller grains.
            if (IsOatItem(itemName)) scale = Mathf.Min(scale, NaturalScaleFloor * mul);

            // Base rotations: long items lie with their long axis along X, flat items lie with their thin axis up.
            // Thistle and dandelion stand heads-up so the barrel shows the flower heads instead of a sideways stalk bundle.
            Quaternion align = Quaternion.identity;
            bool uprightPlant = UniformBarrel.IsUniform(barrel) && IsUprightPlant(itemName);
            if (uprightPlant && lng != 1) align = Quaternion.FromToRotation(Axis(lng), Vector3.up);
            else
            {
                if (shape == Shape.Long && lng != 0) align = Quaternion.FromToRotation(Axis(lng), Vector3.right);
                if (shape == Shape.Flat && thin != 1) align = Quaternion.FromToRotation(Axis(thin), Vector3.up);
            }

            var placed = new List<GameObject>();
            var bounds = new List<Bounds>();
            var layers = new List<int>();
            var placedLifts = new List<float>();
            // 0.0.24: on the uniform 1x1 barrel spread the fill toward the inner staves as a heaped dome.
            // 0.0.26: lumps, berries, onions and turnips share one continuous parabolic height surface.
            // 0.0.27: every Shape.Round item uses that settled dome, including Greydwarf Eyes, pumpkins and tomatoes.
            // 0.0.28: the settled dome places copies on a golden-angle spiral with area-based counts.
            bool spread = UniformBarrel.IsUniform(barrel);
            float[] ringLift = null;
            bool continuousDome = false;
            if (spread)
            {
                if (wholePile)
                {
                    // Several copies of an unsplittable pile, poured across the opening. Keep the
                    // natural-scale result (50% floor) instead of crushing each copy to 0.46 of the opening.
                    float horiz = Mathf.Max(size.x, Mathf.Max(size.z, d2));
                    float pileFit = IsNailItem(itemName) ? 0.20f : (IsFeatherItem(itemName) ? 0.30f : LongFitFraction);
                    scale = NaturalScaleForOpening(horiz, opening, pileFit, mul);
                }
                layout = BuildSpreadLayout(holder, itemPrefab, parts, fromParts, scale, align, shape, invRoot, rimRadius, false, itemName, uprightPlant, out ringLift, out continuousDome);
                wholePile = false;
            }

            int count = wholePile ? 1 : layout.Length;
            for (int i = 0; i < count; i++)
            {
                GameObject vis;
                if (IsBlackMarbleItem(itemName) || IsFeatherItem(itemName)) vis = MakeFillVisual(itemPrefab, holder.transform, itemName, i);
                else if (fromParts) vis = ClonePart(parts[i % parts.Count], holder.transform);
                else vis = MakeVisual(itemPrefab, holder.transform);
                if (vis == null) continue;
                var slot = wholePile ? new Slot(0f, 0f, 0, 0f, 0f) : layout[i];
                float thisScale = scale;
                if (fromParts)
                {
                    // Normalise each piece to the median piece size so odd fragments don't dominate.
                    float mine = PartLargest(parts[i % parts.Count], holder.transform);
                    float med = Mathf.Max(ib.size.x, Mathf.Max(ib.size.y, ib.size.z));
                    if (mine > 0.0001f && med > 0.0001f)
                    {
                        thisScale = scale * Mathf.Clamp(med / mine, 0.6f, 1.6f);
                        // Keep the 0.50 natural-size floor, and do not enlarge a piece past the pile scale.
                        thisScale = Mathf.Clamp(thisScale, NaturalScaleFloor * mul, Mathf.Max(scale, NaturalScaleFloor * mul));
                    }
                }

                vis.transform.localScale = vis.transform.localScale * thisScale;
                if (IsCarrotItem(itemName)) TameCarrotLeaves(vis);
                Quaternion pose = Quaternion.Euler(0f, slot.YawDeg, 0f) * align;
                if (slot.TiltDeg != 0f)
                {
                    float td = (slot.YawDeg + 90f) * Mathf.Deg2Rad;
                    pose = Quaternion.AngleAxis(slot.TiltDeg, new Vector3(Mathf.Cos(td), 0f, Mathf.Sin(td))) * pose;
                }
                vis.transform.localRotation = pose * vis.transform.localRotation;

                if (uprightPlant) OrientPlantHeadUp(vis, holder.transform, invRoot);
                if (IsTurnipItem(itemName)) OrientTurnipBulbOut(vis, invRoot, slot);
                if (IsCarrotItem(itemName)) OrientCarrotRootOut(vis, invRoot, slot);

                if (!TryGetLocalBounds(vis, invRoot, out var b))
                {
                    UnityEngine.Object.DestroyImmediate(vis);
                    continue;
                }

                // Place by the mesh centre, then clamp with the actual mesh (stalks, stems, leafy tops),
                // not the axis-aligned box corners that used to yank items back into the middle.
                Vector3 c0 = b.center;
                float px = center.x + slot.X * rimRadius;
                float pz = center.z + slot.Z * rimRadius;
                vis.transform.localPosition += new Vector3(px - c0.x, 0f, pz - c0.z);
                if (IsFlintItem(itemName)) OrientFlintAlongRim(vis, invRoot, center, rimRadius);
                if (spread)
                {
                    if (!ClampItemMesh(vis, invRoot, center, rimY, rimRadius - FillMargin, FillFloorY, false))
                    {
                        UnityEngine.Object.DestroyImmediate(vis);
                        continue;
                    }
                    if (!TryGetLocalBounds(vis, invRoot, out b))
                    {
                        UnityEngine.Object.DestroyImmediate(vis);
                        continue;
                    }
                }
                else
                {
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
                }
                placed.Add(vis);
                bounds.Add(b);
                layers.Add(slot.Layer);
                placedLifts.Add(ringLift != null && i < ringLift.Length ? ringLift[i] : 0f);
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

            // Continuous dome: every ring sits on one parabola. Clamp the peak so thin pieces such as
            // Flint never rise more than a fraction of their thickness and keep overlapping the layer below.
            if (continuousDome && placedLifts.Count > 0)
            {
                float thickness = 0f;
                for (int i = 0; i < placed.Count; i++) thickness = Mathf.Max(thickness, bounds[i].size.y);
                if (thickness <= 0f) thickness = lowerH;
                float maxDome = thickness * (thickness < 0.050f ? 0.40f : 0.72f);
                float peak = 0f;
                for (int i = 0; i < placedLifts.Count; i++) peak = Mathf.Max(peak, placedLifts[i]);
                if (peak > maxDome && peak > 0.0001f)
                {
                    float shrink = maxDome / peak;
                    for (int i = 0; i < placedLifts.Count; i++) placedLifts[i] *= shrink;
                }
            }

            for (int i = 0; i < placed.Count; i++)
            {
                var b = bounds[i];
                float dy;
                if (continuousDome)
                {
                    // Same top alignment on every ring: y(r) = lowerTop + domeH * (1 - (r / rOuter)^2).
                    dy = openTop ? lowerTop - b.max.y : rimY - b.min.y;
                    if (i < placedLifts.Count) dy += placedLifts[i];
                    if (b.max.y + dy > maxAbove) dy = maxAbove - b.max.y;
                }
                else if (layers[i] == 0)
                    dy = openTop ? lowerTop - b.max.y : rimY - b.min.y;
                else
                {
                    dy = upperBottom - b.min.y;
                    if (b.max.y + dy > maxAbove) dy = maxAbove - b.max.y;
                }
                if (!continuousDome && i < placedLifts.Count) dy += placedLifts[i];
                placed[i].transform.localPosition += new Vector3(0f, dy, 0f);
                if (spread)
                {
                    // Keep stems and stalks above the barrel floor, and keep the whole mesh inside the staves.
                    ClampItemMesh(placed[i], invRoot, center, rimY, rimRadius - FillMargin, FillFloorY, true);
                    if (IsFlintItem(itemName) || IsBlackMarbleItem(itemName))
                    {
                        OrientFlintAlongRim(placed[i], invRoot, center, rimRadius);
                        ClampItemMesh(placed[i], invRoot, center, rimY, rimRadius - FillMargin, FillFloorY, true);
                    }
                    if (uprightPlant || IsFeatherItem(itemName))
                    {
                        if (TryGetLocalBounds(placed[i], invRoot, out var lifted))
                        {
                            float wantTop = rimY + (uprightPlant ? 0.085f : 0.028f);
                            if (lifted.max.y < wantTop)
                                placed[i].transform.localPosition += new Vector3(0f, wantTop - lifted.max.y, 0f);
                        }
                    }
                    if (TryGetLocalBounds(placed[i], invRoot, out var seated)) bounds[i] = seated;
                }
            }

            string extra = fromParts ? $", split into {parts.Count} pieces ({splitNote})"
                : (wholePile ? $", whole pile spread over the opening ({splitNote})" : (splitNote.Length > 0 ? $" ({splitNote})" : ""));
            Plugin.Log.LogInfo($"SupplyBarrels: {barrel.name} fill: {shape}{(spread ? " spread" : "")}{(continuousDome ? " dome" : "")}, {placed.Count} items, item size {size.x:0.###}x{size.y:0.###}x{size.z:0.###}, fit extent {fitExtent:0.###}, scale {scale:0.###}, opening {opening:0.###}{extra}.");
            foreach (var p in parts) if (p != null) UnityEngine.Object.DestroyImmediate(p);
            SeatFillBed(barrel, holder, itemName);
        }

        /// <summary>
        /// 0.0.31: liquids and liquid-in-container items (Water Bucket, Mead Bases, Meads, Milk, Sap, …)
        /// show a circular tinted surface just inside the rim instead of stacked buckets, bowls or bottles.
        /// </summary>
        internal static void AddLiquidFill(GameObject barrel, GameObject itemPrefab, float scaleMul, bool openTop, string itemName)
        {
            if (barrel == null || barrel.transform.Find(HolderName) != null) return;
            if (!TryGetWorldBounds(barrel, out var worldBounds))
            {
                Plugin.Log.LogWarning($"No renderers on barrel {barrel.name}; skipping liquid surface.");
                return;
            }

            var invRoot = barrel.transform.worldToLocalMatrix;
            Bounds lb = TransformBounds(worldBounds, invRoot);
            Vector3 center = lb.center;
            float rimY = lb.max.y;
            float rimRadius = Mathf.Max(lb.extents.x, lb.extents.z) * (openTop ? 0.71f : 0.80f);
            if (UniformBarrel.IsUniform(barrel))
            {
                center = new Vector3(0f, center.y, 0f);
                rimY = UniformBarrel.Height;
                rimRadius = UniformBarrel.InnerRadius;
            }

            float waterY = rimY - 0.038f;
            float radius = Mathf.Max(0.04f, rimRadius - 0.006f);
            string displayName = ItemDisplayName(itemPrefab);
            Color tint = LiquidTint(itemName, displayName, itemPrefab);
            bool water = LooksLikeWater(itemName) || LooksLikeWater(displayName) || LooksLikeWater(itemPrefab != null ? itemPrefab.name : null);

            var holder = new GameObject(HolderName);
            holder.transform.SetParent(barrel.transform, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;
            holder.layer = barrel.layer;

            AddWetInterior(holder, center, waterY, radius, barrel.layer);
            var surf = new GameObject("sb_liquid_surface");
            surf.transform.SetParent(holder.transform, false);
            surf.layer = barrel.layer;
            surf.transform.localPosition = new Vector3(center.x, waterY, center.z);
            surf.AddComponent<MeshFilter>().sharedMesh = WaterBarrel.SharedLiquidDisc(radius);
            var mr = surf.AddComponent<MeshRenderer>();
            mr.sharedMaterial = LiquidSurfaceMaterial(barrel, itemName, tint, water);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            Plugin.Log.LogInfo($"SupplyBarrels: {barrel.name} liquid surface ({itemName}) at local y {waterY:0.###} (rim {rimY:0.###}), radius {radius:0.###}, tint {tint}.");
        }

        private static Material _wetInteriorMat;

        /// <summary>Dark wet disc just under a translucent liquid so the barrel interior reads as depth.</summary>
        private static void AddWetInterior(GameObject holder, Vector3 center, float waterY, float radius, int layer)
        {
            if (holder == null) return;
            if (_wetInteriorMat == null)
            {
                _wetInteriorMat = WaterBarrel.MakeTranslucentLiquid(null, new Color(0.08f, 0.07f, 0.05f, 0.55f), 0.55f, false);
                _wetInteriorMat.name = "sb_liquid_wet_interior";
            }
            var wet = new GameObject("sb_liquid_wet");
            wet.transform.SetParent(holder.transform, false);
            wet.layer = layer;
            wet.transform.localPosition = new Vector3(center.x, waterY - 0.028f, center.z);
            wet.AddComponent<MeshFilter>().sharedMesh = WaterBarrel.SharedLiquidDisc(radius * 0.98f);
            var mr = wet.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _wetInteriorMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static readonly Dictionary<string, Material> LiquidMats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        private static Material LiquidSurfaceMaterial(GameObject barrel, string itemName, Color tint, bool water)
        {
            string key = water ? "water" : (string.IsNullOrEmpty(itemName) ? "liquid" : itemName);
            if (LiquidMats.TryGetValue(key, out var cached) && cached != null) return cached;

            Material src = null;
            try { src = WaterBarrel.SharedSurfaceMaterial(barrel); }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: liquid surface material lookup failed: {e.Message}"); }

            float alpha = LiquidAlpha(itemName, water);
            Material m = WaterBarrel.MakeTranslucentLiquid(src, tint, alpha, true);
            m.name = "sb_liquid_" + key;
            ApplyLiquidTint(m, tint, alpha);
            LiquidMats[key] = m;
            return m;
        }

        private static float LiquidAlpha(string itemName, bool water)
        {
            if (water) return 0.46f;
            if (HasNameToken(itemName, "milk")) return 0.94f;
            if (LooksLikeMead(itemName) || LooksLikeMeadBase(itemName)) return 0.86f;
            if (HasNameToken(itemName, "sap")) return 0.74f;
            if (HasNameToken(itemName, "oil", "honey")) return 0.90f;
            return 0.62f;
        }

        private static void ApplyLiquidTint(Material m, Color tint, float alpha = 1f)
        {
            if (m == null) return;
            tint.a = Mathf.Clamp01(alpha);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_ColorTop")) m.SetColor("_ColorTop", tint);
            if (m.HasProperty("_ColorBottom")) m.SetColor("_ColorBottom", ScaleRgb(tint, 0.72f));
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Texture2D.whiteTexture);
        }

        private static Color LiquidTint(string itemName, string displayName, GameObject itemPrefab)
        {
            string key = FirstNonEmpty(itemName, displayName, itemPrefab != null ? itemPrefab.name : null) ?? "";
            if (LooksLikeWater(itemName) || LooksLikeWater(displayName) || LooksLikeWater(key))
                return new Color(0.22f, 0.42f, 0.40f, 1f);
            if (HasNameToken(key, "milk") || HasNameToken(displayName, "milk"))
                return new Color(0.93f, 0.90f, 0.82f, 1f);
            if (ItemIs(key, "Sap", "$item_sap") || HasNameToken(key, "sap") || HasNameToken(displayName, "sap"))
            {
                Color sapIcon = SampleLiquidIconColor(itemPrefab, FirstNonEmpty(key, "Sap"));
                if (sapIcon.a > 0f && sapIcon.g > sapIcon.r + 0.08f && sapIcon.g >= sapIcon.b)
                    return sapIcon;
                return new Color(0.32f, 0.94f, 0.22f, 1f);
            }
            if (NameHas(key, "poison")) return new Color(0.18f, 0.62f, 0.28f, 1f);
            if (NameHas(key, "frost")) return new Color(0.42f, 0.78f, 0.88f, 1f);
            if (NameHas(key, "health") || NameHas(key, "healing")) return new Color(0.72f, 0.22f, 0.16f, 1f);
            if (NameHas(key, "stamina") || NameHas(key, "tasty")) return new Color(0.86f, 0.64f, 0.18f, 1f);
            if (NameHas(key, "eitr") || NameHas(key, "magic")) return new Color(0.42f, 0.28f, 0.72f, 1f);
            if (NameHas(key, "bzerker") || NameHas(key, "berserk")) return new Color(0.70f, 0.18f, 0.14f, 1f);
            if (HasNameToken(key, "wine") || HasNameToken(key, "barleywine")) return new Color(0.48f, 0.12f, 0.16f, 1f);
            if (HasNameToken(key, "ale") || HasNameToken(key, "beer")) return new Color(0.78f, 0.50f, 0.16f, 1f);
            if (HasNameToken(key, "vinegar")) return new Color(0.82f, 0.74f, 0.42f, 1f);
            if (HasNameToken(key, "broth")) return new Color(0.62f, 0.42f, 0.22f, 1f);
            if (HasNameToken(key, "oil")) return new Color(0.80f, 0.62f, 0.18f, 1f);
            if (LooksLikeMeadBase(key) || LooksLikeMead(key)) return new Color(0.74f, 0.38f, 0.16f, 1f);

            Color sampled = SampleLiquidIconColor(itemPrefab, key);
            if (sampled.a > 0f) return sampled;
            return new Color(0.55f, 0.42f, 0.28f, 1f);
        }

        private static Color SampleLiquidIconColor(GameObject itemPrefab, string itemName)
        {
            try
            {
                var drop = itemPrefab != null ? itemPrefab.GetComponent<ItemDrop>() : null;
                if (drop == null && !string.IsNullOrEmpty(itemName))
                {
                    var prefab = Plugin.FindItemPrefab(itemName);
                    drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                }
                Sprite icon = null;
                var icons = drop?.m_itemData?.m_shared?.m_icons;
                if (icons != null && icons.Length > 0) icon = icons[0];
                if (icon == null || icon.texture == null) return new Color(0f, 0f, 0f, 0f);
                Texture2D readable = MakeReadableTexture(icon.texture);
                if (readable == null) return new Color(0f, 0f, 0f, 0f);
                Rect tr = icon.textureRect;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(tr.x), 0, readable.width - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt(tr.y), 0, readable.height - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt(tr.xMax), x0 + 1, readable.width);
                int y1 = Mathf.Clamp(Mathf.CeilToInt(tr.yMax), y0 + 1, readable.height);
                Color sum = Color.black;
                int n = 0;
                int stepX = Mathf.Max(1, (x1 - x0) / 10);
                int stepY = Mathf.Max(1, (y1 - y0) / 10);
                for (int y = y0; y < y1; y += stepY)
                    for (int x = x0; x < x1; x += stepX)
                    {
                        Color c = readable.GetPixel(x, y);
                        if (c.a < 0.40f || Luma(c) < 0.08f) continue;
                        sum += c;
                        n++;
                    }
                if (readable != icon.texture) UnityEngine.Object.DestroyImmediate(readable);
                if (n == 0) return new Color(0f, 0f, 0f, 0f);
                Color avg = sum / n;
                avg.a = 1f;
                return avg;
            }
            catch (Exception) { return new Color(0f, 0f, 0f, 0f); }
        }

        private static string ItemDisplayName(GameObject itemPrefab)
        {
            try
            {
                var drop = itemPrefab != null ? itemPrefab.GetComponent<ItemDrop>() : null;
                return drop?.m_itemData?.m_shared?.m_name;
            }
            catch (Exception) { return null; }
        }

        private static string FirstNonEmpty(params string[] values)
        {
            if (values == null) return null;
            foreach (var v in values)
                if (!string.IsNullOrEmpty(v)) return v;
            return null;
        }

        /// <summary>Deterministic 0..1 hash for per-slot jitter.</summary>
        private static float Hash01(int i, int salt)
        {
            unchecked
            {
                int h = (i * 73856093) ^ (salt * 19349663) ^ 0x5bd1e995;
                h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                return ((h & 0x7fffffff) % 10000) / 9999f;
            }
        }

        /// <summary>
        /// 0.0.24 dome layout for the uniform barrel. Outer copies sit close to the inner staves, a middle ring
        /// fills the opening, and several crown copies form a heaped top. Nothing is planted on the exact centre.
        /// Radius, angle, yaw, tilt and height are jittered deterministically so a full barrel reads as a mound.
        /// 0.0.26: lump items, berries, onions and turnips take the single-surface parabolic dome.
        /// 0.0.27: every other Shape.Round item uses that same settled dome. Carrots, sheaves, rice,
        /// liquids and upright plants keep their specialized layouts.
        /// 0.0.28: settled-dome copies use Vogel golden-angle placement instead of concentric rings.
        /// </summary>
        private static Slot[] BuildSpreadLayout(GameObject holder, GameObject itemPrefab, List<GameObject> parts, bool fromParts,
            float scale, Quaternion align, Shape shape, Matrix4x4 invRoot, float rimRadius, bool wholePile, string itemName, bool uprightPlant, out float[] ringLift, out bool continuousDome)
        {
            continuousDome = false;
            float halfExt = MeasureHalfExtent(holder, itemPrefab, parts, fromParts, scale, align, invRoot);
            if (wholePile) halfExt *= 0.46f / 0.92f;
            if (!wholePile && UsesSettledDome(itemName, shape, uprightPlant))
            {
                continuousDome = true;
                return BuildParabolicDomeLayout(halfExt, rimRadius, itemName, out ringLift);
            }
            if (uprightPlant)
                return BuildUprightPlantLayout(halfExt, rimRadius, out ringLift);

            float limit = rimRadius - FillMargin;
            float rOuter = Mathf.Clamp(limit - halfExt * 0.92f, rimRadius * 0.62f, limit - 0.01f);
            float rMid = Mathf.Clamp(rOuter * 0.58f, rimRadius * 0.28f, rOuter * 0.72f);
            int outerN = halfExt < rimRadius * 0.16f ? 12 : 10;
            int midN = halfExt < rimRadius * 0.16f ? 8 : 7;
            bool corn = IsCornItem(itemName);
            if (corn)
            {
                outerN = 16;
                midN = 12;
            }

            var slots = new List<Slot>();
            var lifts = new List<float>();
            void Ring(int n, float r, float phaseDeg, int layer, float lift, float radialJitter, float dome, int salt)
            {
                for (int k = 0; k < n; k++)
                {
                    float ang = (phaseDeg + k * 360f / n + (Hash01(k, salt) - 0.5f) * (n > 3 ? 18f : 36f)) * Mathf.Deg2Rad;
                    float rr = r + (Hash01(k, salt + 1) - 0.5f) * 2f * radialJitter;
                    rr = Mathf.Clamp(rr, rimRadius * 0.08f, limit - halfExt * 0.35f);
                    float yaw = Hash01(k, salt + 2) * 360f;
                    float tilt = (Hash01(k, salt + 3) - 0.5f) * 18f;
                    float q = Mathf.Clamp01(rr / Mathf.Max(rOuter, 0.01f));
                    float h = lift + dome * (1f - q * q) + (Hash01(k, salt + 4) - 0.5f) * 0.012f;
                    if (corn) h += 0.028f;
                    slots.Add(new Slot(rr * Mathf.Cos(ang) / rimRadius, rr * Mathf.Sin(ang) / rimRadius, layer, yaw, tilt));
                    lifts.Add(h);
                }
            }
            Ring(outerN, rOuter, 0f, 0, 0f, 0.018f, 0.010f, 11);
            Ring(midN, rMid, 19f, 0, 0.012f, 0.020f, 0.028f, 37);
            if (shape == Shape.Long)
            {
                for (int k = 0; k < slots.Count; k++)
                {
                    var sl = slots[k];
                    float angDeg = Mathf.Atan2(sl.Z, sl.X) * Mathf.Rad2Deg;
                    float tangentYaw = -(angDeg + 90f) + (Hash01(k, 91) - 0.5f) * 28f;
                    slots[k] = new Slot(sl.X, sl.Z, sl.Layer, tangentYaw, sl.TiltDeg * 0.5f);
                }
            }
            // Crown: five copies around the middle, none on (0,0), so the top is a heap rather than one cherry.
            for (int k = 0; k < 5; k++)
            {
                float ang = (k * 72f + 14f + (Hash01(k, 80) - 0.5f) * 26f) * Mathf.Deg2Rad;
                float rr = 0.038f + Hash01(k, 81) * 0.055f;
                float yaw = Hash01(k, 82) * 360f;
                float tilt = (Hash01(k, 83) - 0.5f) * 16f;
                float h = (corn ? 0.068f : 0.040f) + Hash01(k, 84) * 0.018f;
                slots.Add(new Slot(rr * Mathf.Cos(ang) / rimRadius, rr * Mathf.Sin(ang) / rimRadius, 1, yaw, tilt));
                lifts.Add(h);
            }
            if (corn)
            {
                for (int k = 0; k < 8; k++)
                {
                    float ang = (k * 45f + 8f + (Hash01(k, 86) - 0.5f) * 18f) * Mathf.Deg2Rad;
                    float rr = 0.070f + Hash01(k, 87) * 0.055f;
                    float yaw = Hash01(k, 88) * 360f;
                    float tilt = (Hash01(k, 89) - 0.5f) * 14f;
                    float h = 0.086f + Hash01(k, 90) * 0.016f;
                    slots.Add(new Slot(rr * Mathf.Cos(ang) / rimRadius, rr * Mathf.Sin(ang) / rimRadius, 1, yaw, tilt));
                    lifts.Add(h);
                }
            }
            ringLift = lifts.ToArray();
            return slots.ToArray();
        }

        /// <summary>
        /// Dense upright Dandelion / Thistle fill. The old ring layout left a wide empty bed;
        /// Vogel packing covers the opening with flower heads while stems stay mostly vertical.
        /// </summary>
        private static Slot[] BuildUprightPlantLayout(float halfExt, float rimRadius, out float[] ringLift)
        {
            float limit = rimRadius - FillMargin;
            float rOuter = Mathf.Clamp(limit - halfExt * 0.38f, rimRadius * 0.72f, limit - 0.008f);
            float footprintR = Mathf.Max(halfExt * 0.52f, 0.016f);
            float openingArea = Mathf.PI * limit * limit;
            int n = Mathf.RoundToInt(openingArea / Mathf.Max(Mathf.PI * footprintR * footprintR, 0.00001f));
            n = Mathf.Clamp(n, 36, 72);

            float goldenAngle = 137.507764f * Mathf.Deg2Rad;
            float phase = Hash01(7, 41) * Mathf.PI * 2f;
            var slots = new List<Slot>(n);
            var lifts = new List<float>(n);
            for (int k = 0; k < n; k++)
            {
                float r = rOuter * Mathf.Sqrt((k + 0.5f) / n);
                r = Mathf.Clamp(r, 0f, Mathf.Max(0.01f, limit - halfExt * 0.12f));
                float theta = phase + k * goldenAngle + (Hash01(k, 42) - 0.5f) * 0.18f;
                float yaw = Hash01(k, 43) * 360f;
                float tilt = (Hash01(k, 44) - 0.5f) * 10f;
                float q = Mathf.Clamp01(r / Mathf.Max(rOuter, 0.01f));
                // Stack in three height bands so smaller natural-size flowers fill up toward the rim.
                float band = (k % 3) * 0.026f;
                float h = band + 0.022f * (1f - q * q) + (Hash01(k, 45) - 0.5f) * 0.006f;
                slots.Add(new Slot(r * Mathf.Cos(theta) / rimRadius, r * Mathf.Sin(theta) / rimRadius, k % 3 == 2 ? 1 : 0, yaw, tilt));
                lifts.Add(h);
            }
            ringLift = lifts.ToArray();
            return slots.ToArray();
        }

        private static float MeasureHalfExtent(GameObject holder, GameObject itemPrefab, List<GameObject> parts, bool fromParts,
            float scale, Quaternion align, Matrix4x4 invRoot)
        {
            float halfExt = 0.10f;
            GameObject probe = null;
            try
            {
                probe = fromParts && parts.Count > 0 ? ClonePart(parts[0], holder.transform) : MakeVisual(itemPrefab, holder.transform);
                string probeName = itemPrefab != null ? itemPrefab.name : null;
                if (IsBlackMarbleItem(probeName) || IsFeatherItem(probeName))
                {
                    if (probe != null) UnityEngine.Object.DestroyImmediate(probe);
                    probe = MakeFillVisual(itemPrefab, holder.transform, probeName, 0);
                }
                if (probe != null)
                {
                    probe.transform.localScale = probe.transform.localScale * scale;
                    TameCarrotLeaves(probe);
                    probe.transform.localRotation = align * probe.transform.localRotation;
                    if (TryMeasureItemMesh(probe, invRoot, out var measured))
                        halfExt = Mathf.Max(0.02f, measured.HorizRadius);
                    else if (TryGetLocalBounds(probe, invRoot, out var pb))
                        halfExt = 0.5f * Mathf.Max(pb.size.x, pb.size.z);
                }
            }
            catch (Exception) { }
            finally { if (probe != null) UnityEngine.Object.DestroyImmediate(probe); }
            return halfExt;
        }

        /// <summary>
        /// 0.0.26 settled dome for lumps, berries, onions and turnips. Every copy uses layer 0 and one
        /// shallow parabola y(r) = domeH * (1 - (r / rOuter)^2) plus small jitter.
        /// 0.0.28: concentric rings are replaced by Vogel golden-angle phyllotaxis so small items no
        /// longer form radial spokes or outer V-gaps. Count comes from area packing of the measured
        /// item footprint, with a mesh cap for tiny berries. ClampItemMesh keeps every copy inside
        /// the stave radius and above the floor. Thin-item thickness clamping still runs afterwards
        /// so Flint never floats.
        /// </summary>
        private static Slot[] BuildParabolicDomeLayout(float halfExt, float rimRadius, string itemName, out float[] ringLift)
        {
            float limit = rimRadius - FillMargin;
            bool large = IsLargeProduceItem(itemName);
            bool berry = IsBerryItem(itemName);
            bool flint = IsFlintItem(itemName);
            bool marble = IsBlackMarbleItem(itemName);
            // 0.0.29: Flint flakes are long, so the 0.90 half-extent pullback left an empty rim ring.
            // Outer Flint sits closer to the staves; tangential orientation keeps the long axis off the wood.
            // Black Marble chunks are similarly large and were bunching in the centre.
            float extPull = large ? 0.70f : ((flint || marble) ? 0.34f : 0.90f);
            float minOuter = large ? 0.36f : ((flint || marble) ? 0.76f : 0.48f);
            float rOuter = Mathf.Clamp(limit - halfExt * extPull, rimRadius * minOuter, limit - 0.008f);
            float domeH = IsLumpItem(itemName) ? 0.062f : (berry ? 0.054f : (IsCornItem(itemName) ? 0.078f : 0.050f));

            // Area packing: N = openingArea / (itemFootprintArea * packingFactor).
            // packingFactor is spacing^2, so berries at 0.72-0.80 of diameter overlap cheek-to-cheek
            // and pumpkins naturally land around 7-10 copies.
            float spacing = PackingSpacing(itemName);
            float footprintR = Mathf.Max(halfExt * spacing, 0.010f);
            float openingArea = Mathf.PI * limit * limit;
            float itemFootprintArea = Mathf.PI * footprintR * footprintR;
            int n = Mathf.RoundToInt(openingArea / Mathf.Max(itemFootprintArea, 0.00001f));
            int minN = large ? 7 : (halfExt > rimRadius * 0.16f ? 6 : 8);
            // Tiny natural drops (berries, seeds) can still pack densely; larger natural items
            // land at a lower count from the same area formula.
            int maxN = halfExt < rimRadius * 0.055f ? 210 : (berry || halfExt < rimRadius * 0.10f ? 160 : 120);
            if (IsCornItem(itemName))
            {
                minN = Mathf.Max(minN, 18);
                maxN = Mathf.Max(maxN, 36);
            }
            n = Mathf.Clamp(n, minN, maxN);

            float goldenAngle = 137.507764f * Mathf.Deg2Rad;
            float phase = Hash01(5, 29) * Mathf.PI * 2f;
            float tiltAmp = large || IsTurnipItem(itemName) ? 24f : (berry ? 18f : 16f);
            float radialJitter = Mathf.Min(0.016f, halfExt * 0.18f);

            var slots = new List<Slot>(n);
            var lifts = new List<float>(n);
            for (int k = 0; k < n; k++)
            {
                float r = rOuter * Mathf.Sqrt((k + 0.5f) / n);
                r += (Hash01(k, 21) - 0.5f) * 2f * radialJitter;
                float inset = (flint || marble) ? 0.10f : 0.28f;
                r = Mathf.Clamp(r, 0f, Mathf.Max(0.01f, limit - halfExt * inset));
                float theta = phase + k * goldenAngle + (Hash01(k, 22) - 0.5f) * 0.16f;
                float yaw = Hash01(k, 23) * 360f;
                if (flint && r > rOuter * 0.42f)
                {
                    float angDeg = theta * Mathf.Rad2Deg;
                    yaw = -(angDeg + 90f) + (Hash01(k, 23) - 0.5f) * 22f;
                }
                float tilt = (Hash01(k, 24) - 0.5f) * tiltAmp;
                // Extra tumble so copies do not stand in a soldier formation.
                tilt += (Hash01(k, 26) - 0.5f) * (large || IsTurnipItem(itemName) ? 10f : 6f);
                float q = Mathf.Clamp01(r / Mathf.Max(rOuter, 0.01f));
                float h = domeH * (1f - q * q) + (Hash01(k, 25) - 0.5f) * 0.006f;
                slots.Add(new Slot(r * Mathf.Cos(theta) / rimRadius, r * Mathf.Sin(theta) / rimRadius, 0, yaw, tilt));
                lifts.Add(h);
            }

            ringLift = lifts.ToArray();
            return slots.ToArray();
        }

        /// <summary>Centre-to-centre spacing as a fraction of item diameter. Lower values overlap more.</summary>
        private static float PackingSpacing(string itemName)
        {
            if (IsTinyPackedBerry(itemName)) return 0.76f;
            if (IsBerryItem(itemName)) return 0.80f;
            if (IsFlintItem(itemName) || IsBlackMarbleItem(itemName)) return 0.78f;
            if (IsOatItem(itemName)) return 0.52f;
            if (IsLumpItem(itemName)) return 0.84f;
            if (IsNailItem(itemName)) return 0.62f;
            if (IsFeatherItem(itemName)) return 0.64f;
            if (IsTurnipItem(itemName) || IsOnionItem(itemName)) return 0.86f;
            if (IsCornItem(itemName)) return 0.72f;
            if (IsLargeProduceItem(itemName)) return 0.90f;
            return 0.90f;
        }

        private static bool IsLumpItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            return itemName.Equals("Ooze", StringComparison.OrdinalIgnoreCase)
                || itemName.Equals("Guck", StringComparison.OrdinalIgnoreCase)
                || itemName.Equals("Stone", StringComparison.OrdinalIgnoreCase)
                || itemName.Equals("Coal", StringComparison.OrdinalIgnoreCase)
                || itemName.Equals("Flint", StringComparison.OrdinalIgnoreCase)
                || itemName.Equals("BlackMarble", StringComparison.OrdinalIgnoreCase)
                || itemName.Equals("Resin", StringComparison.OrdinalIgnoreCase)
                || itemName.Equals("Tar", StringComparison.OrdinalIgnoreCase)
                || itemName.Equals("Clay", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Berry identity marker. 0.0.30 no longer uses these fractions as a render scale;
        /// berries keep natural dropped size under the same 0.50 floor as every other item.
        /// Values stay non-zero so IsBerryItem / packing still recognise each berry.
        /// </summary>
        private static float BerryTargetSize(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return 0f;
            if (ItemIs(itemName, "Raspberry", "$item_raspberries") || NameHas(itemName, "raspberr")) return 0.070f;
            if (ItemIs(itemName, "Blueberries", "$item_blueberries") || NameHas(itemName, "blueberr")) return 0.135f;
            if (ItemIs(itemName, "Cloudberry", "$item_cloudberries") || NameHas(itemName, "cloudberr")) return 0.120f;
            if (ItemIs(itemName, "Lingonberry", "$item_lingonberry") || NameHas(itemName, "lingonberr")) return 0.115f;
            if (ItemIs(itemName, "Vineberry", "$item_vineberry") || NameHas(itemName, "vineberr")) return 0.115f;
            if (IsPukeberryItem(itemName)) return 0.120f;
            return 0f;
        }

        /// <summary>Raspberries, Cloudberries and Bukeperries/Pukeberries pack cheek-to-cheek.</summary>
        private static bool IsTinyPackedBerry(string itemName)
        {
            if (IsPukeberryItem(itemName)) return true;
            if (ItemIs(itemName, "Raspberry", "$item_raspberries") || NameHas(itemName, "raspberr")) return true;
            if (ItemIs(itemName, "Cloudberry", "$item_cloudberries") || NameHas(itemName, "cloudberr")) return true;
            return false;
        }

        /// <summary>Valheim's Bukeperries drop is Pukeberries; accept both spellings case-insensitively.</summary>
        private static bool IsPukeberryItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            return ItemIs(itemName, "Pukeberries", "$item_pukeberries")
                || ItemIs(itemName, "Bukeperries", "$item_bukeperries")
                || NameHas(itemName, "pukeberr")
                || NameHas(itemName, "bukeperr");
        }

        private static bool IsBerryItem(string itemName) => BerryTargetSize(itemName) > 0f;

        private static bool IsOnionItem(string itemName) => ItemIs(itemName, "Onion", "$item_onion");

        private static bool IsTurnipItem(string itemName) =>
            ItemIs(itemName, "Turnip", "$item_turnip")
            || (NameHas(itemName, "turnip") && !NameHas(itemName, "seed") && !NameHas(itemName, "candied"));

        private static bool ItemIs(string itemName, string prefab, string token)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (itemName.Equals(prefab, StringComparison.OrdinalIgnoreCase)) return true;
            return token != null && itemName.Equals(token, StringComparison.OrdinalIgnoreCase);
        }

        private static bool NameHas(string itemName, string token) =>
            !string.IsNullOrEmpty(itemName) && !string.IsNullOrEmpty(token)
            && itemName.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// Pumpkin-scale produce. Seeds are excluded so PumpkinSeeds keep their own fill.
        /// Modded names match pumpkin / melon / watermelon / cabbage without catching seed items.
        /// </summary>
        private static bool IsLargeProduceItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName) || NameHas(itemName, "seed")) return false;
            if (ItemIs(itemName, "pumpkin", "$item_pumpkin")) return true;
            if (ItemIs(itemName, "melon", "$item_melon")) return true;
            if (ItemIs(itemName, "watermelon", "$item_watermelon")) return true;
            if (ItemIs(itemName, "cabbage", "$item_cabbage")) return true;
            if (NameHas(itemName, "pumpkin") || NameHas(itemName, "watermelon") || NameHas(itemName, "cabbage")) return true;
            if (NameHas(itemName, "_melon") || NameHas(itemName, "melon_") || itemName.Equals("Melon", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool KeepRoundProduce(string itemName) =>
            IsBerryItem(itemName) || IsOnionItem(itemName) || IsTurnipItem(itemName) || IsRoundProduceDrop(itemName) || IsLargeProduceItem(itemName);

        private static bool KeepWholeDrop(string itemName) => KeepRoundProduce(itemName);

        /// <summary>Round vanilla/modded produce and drops whose stems or leaves must not flip them onto Long/Flat.</summary>
        private static bool IsRoundProduceDrop(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            return ItemIs(itemName, "pumpkin", "$item_pumpkin")
                || ItemIs(itemName, "tomato", "$item_tomato")
                || ItemIs(itemName, "apple", "$item_apple")
                || ItemIs(itemName, "potato", "$item_potato")
                || ItemIs(itemName, "garlic", "$item_garlic")
                || ItemIs(itemName, "pepper", "$item_pepper")
                || ItemIs(itemName, "GreydwarfEye", "$item_greydwarfeye")
                || IsLargeProduceItem(itemName);
        }

        internal static bool IsCornItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (NameHas(itemName, "acorn") || NameHas(itemName, "popcorn") || NameHas(itemName, "seed")) return false;
            return ItemIs(itemName, "corn", "$item_corn") || HasNameToken(itemName, "corn");
        }

        private static bool IsCarrotItem(string itemName) =>
            ItemIs(itemName, "Carrot", "$item_carrot") || ItemIs(itemName, "CarrotSeeds", "$item_carrotseeds");

        /// <summary>
        /// 0.0.27: lumps keep their 0.0.26 dome even if a mesh classifies as Flat/Long.
        /// Every Shape.Round item uses the settled dome unless a specialized renderer owns it
        /// (sheaves, rice, liquids, upright plants, carrots).
        /// </summary>
        private static bool UsesSettledDome(string itemName, Shape shape, bool uprightPlant)
        {
            if (uprightPlant || IsUprightPlant(itemName) || IsCarrotItem(itemName)) return false;
            if (IsLumpItem(itemName) || KeepRoundProduce(itemName) || IsNailItem(itemName) || IsFeatherItem(itemName) || IsOatItem(itemName)) return true;
            return shape == Shape.Round;
        }

        /// <summary>
        /// When a stem, leaf or greens stretch the longest axis, size the drop from the body (second-largest axis).
        /// </summary>
        private static float BodyScaleDim(float d1, float d2)
        {
            if (d1 > 0.0001f && d2 > d1 * 1.28f) return d1;
            return d2;
        }

        /// <summary>
        /// Horizontal (or laid-flat long-axis) extent used to decide whether an item already fits the opening.
        /// Leafy roots and berries measure the body so greens/stems do not force an extra shrink.
        /// </summary>
        private static float FitExtent(Vector3 size, float d1, float d2, Shape shape, string itemName, bool wholePile)
        {
            if (wholePile) return Mathf.Max(size.x, Mathf.Max(size.z, d2));
            if (IsBerryItem(itemName) || IsOnionItem(itemName) || IsTurnipItem(itemName) || IsCarrotItem(itemName) || IsOatItem(itemName))
                return BodyScaleDim(d1, d2);
            if (shape == Shape.Long || shape == Shape.Flat) return d2;
            float horiz = Mathf.Max(size.x, size.z);
            return horiz > 0.0001f ? horiz : d2;
        }

        private static float FitFraction(Shape shape, string itemName, bool wholePile)
        {
            // Nails and feathers are large at natural 1.0x, so only a few copies fit. Shrink gently
            // toward the 0.50 floor so the barrel can pack a brim-full layer.
            if (IsNailItem(itemName)) return 0.20f;
            if (IsFeatherItem(itemName)) return 0.30f;
            if (IsOatItem(itemName)) return 0.16f;
            if (wholePile) return LongFitFraction;
            if (IsBerryItem(itemName) || IsOnionItem(itemName) || IsTurnipItem(itemName) || KeepRoundProduce(itemName))
                return RoundFitFraction;
            if (shape == Shape.Long || shape == Shape.Flat) return LongFitFraction;
            return RoundFitFraction;
        }

        /// <summary>
        /// Natural dropped scale, shrunk only when the item is physically too big for the opening.
        /// Hard floor is 0.50 of natural size. Tiny micro-prefabs may grow just enough to read in the barrel.
        /// </summary>
        private static float NaturalScaleForOpening(float extent, float opening, float fitFraction, float mul)
        {
            float d = Mathf.Max(extent, 0.0001f);
            float targetMax = Mathf.Max(fitFraction, 0.01f) * opening;
            float scale = 1f;
            bool micro = d < MicroExtent;
            if (micro)
                scale = Mathf.Clamp(MicroTarget / d, 1f, 3f);
            else if (d > targetMax)
                scale = targetMax / d;

            scale *= mul;
            float floor = NaturalScaleFloor * mul;
            float ceil = (micro ? Mathf.Max(1f, scale / Mathf.Max(mul, 0.0001f)) : 1f) * mul;
            if (ceil < floor) ceil = floor;
            return Mathf.Clamp(scale, floor, ceil);
        }

        // ---------------------------------------------------------------- barley / flax sheaves

        internal static bool IsSheafItem(string key) =>
            string.Equals(key, "Barley", StringComparison.OrdinalIgnoreCase) || string.Equals(key, "Flax", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// 0.0.24: Barley and Flax stand upright as packed sheaves built from the vanilla drop prefabs.
        /// Heads face up, bundles fill the opening out toward the inner staves, and tops sit above the rim
        /// so Barley reads as golden grain rather than a sparse centre clump of stalks.
        /// </summary>
        public static void AddSheafFill(GameObject barrel, GameObject itemPrefab, float scaleMul, string key)
        {
            if (barrel.transform.Find(HolderName) != null) return;
            var holder = new GameObject(HolderName);
            holder.transform.SetParent(barrel.transform, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;
            holder.layer = barrel.layer;
            var invRoot = barrel.transform.worldToLocalMatrix;

            float rimY = UniformBarrel.Height;
            float innerR = UniformBarrel.InnerRadius;
            if (!UniformBarrel.IsUniform(barrel) && TryGetWorldBounds(barrel, out var wb))
            {
                Bounds lb = TransformBounds(wb, invRoot);
                rimY = lb.max.y;
                innerR = Mathf.Max(lb.extents.x, lb.extents.z) * 0.71f;
            }
            float mul = Mathf.Clamp(scaleMul, 0.2f, 3f);
            float floorY = UniformBarrel.IsUniform(barrel) ? FillFloorY : 0.05f;
            float limit = innerR - FillMargin;

            var sample = MakeVisual(itemPrefab, holder.transform);
            if (sample == null || !TryGetLocalBounds(sample, invRoot, out var sb))
            {
                if (sample != null) UnityEngine.Object.DestroyImmediate(sample);
                UnityEngine.Object.DestroyImmediate(holder);
                Plugin.Log.LogWarning($"Item prefab {itemPrefab.name} has no visible mesh; skipping sheaf visuals.");
                return;
            }
            Quaternion baseRot = sample.transform.localRotation;
            int lng = LargestAxis(sb.size);
            Quaternion upright = Quaternion.FromToRotation(Axis(lng), Vector3.up);
            sample.transform.localRotation = upright * baseRot;
            bool flipped = ShouldFlipHeadUp(sample, holder.transform, invRoot);
            if (flipped)
            {
                upright = Quaternion.Euler(180f, 0f, 0f) * upright;
                sample.transform.localRotation = upright * baseRot;
            }
            TryGetLocalBounds(sample, invRoot, out sb);
            UnityEngine.Object.DestroyImmediate(sample);

            float len = Mathf.Max(sb.size.y, 0.0001f);
            float horiz = Mathf.Max(sb.size.x, sb.size.z);
            float targetTop = rimY + 0.13f;
            float scale = (targetTop - floorY) / len;
            if (len * scale < (rimY + 0.08f - floorY)) scale = (rimY + 0.08f - floorY) / len;
            // Keep several sheaves across the opening instead of one fat centre bundle.
            if (horiz * scale > innerR * 0.46f) scale = innerR * 0.46f / Mathf.Max(horiz, 0.0001f);
            scale *= mul;

            float bundleR = 0.5f * horiz * scale;
            float maxCentre = Mathf.Max(0.04f, limit - bundleR * 0.85f);
            var slots = new List<(float x, float z, float splay, float yaw, float top)>();
            void SheafRing(int n, float r, float phaseDeg, int salt)
            {
                for (int k = 0; k < n; k++)
                {
                    float a = (phaseDeg + k * 360f / n + (Hash01(k, salt) - 0.5f) * 12f) * Mathf.Deg2Rad;
                    float rr = Mathf.Clamp(r + (Hash01(k, salt + 1) - 0.5f) * 0.02f, 0.03f, maxCentre);
                    float splay = 4f + Hash01(k, salt + 2) * 8f;
                    float top = rimY + 0.10f + Hash01(k, salt + 3) * 0.04f;
                    slots.Add((rr * Mathf.Cos(a), rr * Mathf.Sin(a), splay, Hash01(k, salt + 4) * 360f, top));
                }
            }
            int outerN = Mathf.Clamp(Mathf.RoundToInt(2f * Mathf.PI * maxCentre / Mathf.Max(bundleR * 1.15f, 0.06f)), 8, 14);
            SheafRing(outerN, maxCentre * 0.96f, 0f, 5);
            SheafRing(Mathf.Max(6, outerN - 4), maxCentre * 0.52f, 17f, 21);
            // Four inner sheaves, none sitting alone on the centre.
            SheafRing(4, maxCentre * 0.20f, 33f, 41);

            int placed = 0; float allTop = float.MinValue, allBottom = float.MaxValue, maxR = 0f;
            Vector3 centre = Vector3.zero;
            foreach (var sl in slots)
            {
                var vis = MakeVisual(itemPrefab, holder.transform);
                if (vis == null) continue;
                vis.transform.localScale = vis.transform.localScale * scale;
                float rr = Mathf.Sqrt(sl.x * sl.x + sl.z * sl.z);
                Vector3 radial = rr > 0.001f ? new Vector3(sl.x / rr, 0f, sl.z / rr) : Vector3.right;
                Quaternion splay = Quaternion.AngleAxis(sl.splay, Vector3.Cross(Vector3.up, radial));
                vis.transform.localRotation = splay * Quaternion.Euler(0f, sl.yaw, 0f) * upright * baseRot;
                if (!TryGetLocalBounds(vis, invRoot, out var b)) { UnityEngine.Object.DestroyImmediate(vis); continue; }
                vis.transform.localPosition += new Vector3(sl.x - b.center.x, sl.top - b.max.y, sl.z - b.center.z);
                ClampItemMesh(vis, invRoot, centre, rimY, limit, floorY, true);
                if (TryMeasureItemMesh(vis, invRoot, out var measured))
                {
                    allTop = Mathf.Max(allTop, measured.MaxY);
                    allBottom = Mathf.Min(allBottom, measured.MinY);
                    maxR = Mathf.Max(maxR, measured.MaxRadius);
                }
                placed++;
            }
            Plugin.Log.LogInfo($"SupplyBarrels: {barrel.name} sheaf fill ({key}): {placed} upright bundles, scale {scale:0.###}, head flipped {flipped}, top {allTop:0.###}, bottom {allBottom:0.###}, max mesh radius {maxR:0.###}.");
        }

        /// <summary>True if the upper half of the mesh is narrower than the lower half (head pointing down).</summary>
        private static bool HeadIsDown(GameObject vis, Transform holder, Matrix4x4 invRoot)
        {
            try
            {
                if (!TryGetLocalBounds(vis, invRoot, out var b)) return false;
                float mid = b.center.y, h = b.size.y;
                float upSpread = 0f, downSpread = 0f; int upN = 0, downN = 0;
                var lower = LowerLodRenderers(vis);
                var toHolder = holder.worldToLocalMatrix;
                foreach (var mf in vis.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled || lower.Contains(mr)) continue;
                    Matrix4x4 m = toHolder * mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        Vector3 p = m.MultiplyPoint3x4(v);
                        float rad = new Vector2(p.x - b.center.x, p.z - b.center.z).magnitude;
                        if (p.y > mid + 0.2f * h) { upSpread += rad; upN++; }
                        else if (p.y < mid - 0.2f * h) { downSpread += rad; downN++; }
                    }
                }
                if (upN == 0 || downN == 0) return false;
                return downSpread / downN > upSpread / upN * 1.15f;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// 0.0.24: lift the fill so raspberries, mushrooms, carrots and other piles read above the rim.
        /// Outer items sit just above the rim and the crown heaps higher. Floor and stave clamps run afterwards.
        /// </summary>
        internal static void RaiseMoundAboveRim(GameObject barrel, GameObject fill)
        {
            if (barrel == null || fill == null) return;
            var toLocal = barrel.transform.worldToLocalMatrix;
            float rimY = UniformBarrel.Height;
            var rends = fill.GetComponentsInChildren<Renderer>(false);
            if (rends.Length == 0) return;
            var bs = new List<Bounds>();
            foreach (var r in rends)
            {
                if (r == null || !r.enabled) continue;
                if (IsFillBedRenderer(r.transform, fill.transform)) continue;
                Bounds wb;
                if (r is SkinnedMeshRenderer smr) wb = smr.bounds;
                else { var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; wb = TransformBounds(mf.sharedMesh.bounds, r.transform.localToWorldMatrix); }
                bs.Add(TransformBounds(wb, toLocal));
            }
            if (bs.Count == 0) return;
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var b in bs) { top = Mathf.Max(top, b.max.y); bottom = Mathf.Min(bottom, b.min.y); }
            float outerTop = float.MinValue;
            foreach (var b in bs)
            {
                float d = new Vector2(b.center.x, b.center.z).magnitude;
                if (d > UniformBarrel.InnerRadius * 0.40f) outerTop = Mathf.Max(outerTop, b.max.y);
            }
            float dy;
            if (outerTop > float.MinValue) dy = (rimY + 0.035f) - outerTop;
            else dy = (rimY + 0.12f) - top;
            if (top + dy > rimY + 0.16f) dy = rimY + 0.16f - top;
            if (top + dy < rimY + 0.10f) dy = rimY + 0.10f - top;
            fill.transform.localPosition += new Vector3(0f, dy, 0f);
            Plugin.Log?.LogInfo($"SupplyBarrels: {barrel.name} mound raised {dy:0.###} m: top {top + dy:0.###}, outer top {(outerTop > float.MinValue ? outerTop + dy : top + dy):0.###}, bottom {bottom + dy:0.###}.");
        }

        /// <summary>Corn cobs lie flatter than garlic or berries, so lift the pile until it domes slightly above the rim.</summary>
        internal static void RaiseCornMound(GameObject barrel, GameObject fill)
        {
            if (barrel == null || fill == null) return;
            var toLocal = barrel.transform.worldToLocalMatrix;
            float rimY = UniformBarrel.Height;
            float top = float.MinValue, outerTop = float.MinValue;
            foreach (var r in fill.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled) continue;
                if (IsFillBedRenderer(r.transform, fill.transform)) continue;
                Bounds wb;
                if (r is SkinnedMeshRenderer smr) wb = smr.bounds;
                else { var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; wb = TransformBounds(mf.sharedMesh.bounds, r.transform.localToWorldMatrix); }
                Bounds b = TransformBounds(wb, toLocal);
                top = Mathf.Max(top, b.max.y);
                float d = new Vector2(b.center.x, b.center.z).magnitude;
                if (d > UniformBarrel.InnerRadius * 0.40f) outerTop = Mathf.Max(outerTop, b.max.y);
            }
            if (top == float.MinValue) return;
            float wantTop = rimY + 0.11f;
            float wantOuter = rimY + 0.045f;
            float dy = wantTop - top;
            if (outerTop > float.MinValue) dy = Mathf.Max(dy, wantOuter - outerTop);
            if (top + dy > rimY + 0.15f) dy = rimY + 0.15f - top;
            if (dy > 0.001f) fill.transform.localPosition += new Vector3(0f, dy, 0f);
            Plugin.Log?.LogInfo($"SupplyBarrels: {barrel.name} corn mound raised {dy:0.###} m: top {top + dy:0.###}.");
        }

        /// <summary>
        /// After the mound is raised, keep every item mesh above the barrel floor and inside the inner staves.
        /// Rice is left alone: its grain bed is already built to the inner rim.
        /// </summary>
        internal static void ClampFillToBarrel(GameObject barrel, GameObject fill)
        {
            if (barrel == null || fill == null || !UniformBarrel.IsUniform(barrel)) return;
            if (fill.transform.Find("sb_rice_bed") != null || fill.transform.Find("sb_oat_bed") != null) return;
            // Fill beds are reseated after clamp so the bumpy dome still meets the floor and sits under the items.
            var invRoot = barrel.transform.worldToLocalMatrix;
            float rimY = UniformBarrel.Height;
            float limit = UniformBarrel.InnerRadius - FillMargin;
            Vector3 centre = Vector3.zero;
            int clamped = 0;
            foreach (Transform child in fill.transform)
            {
                if (child == null || child.name != "sb_item_visual") continue;
                if (ClampItemMesh(child.gameObject, invRoot, centre, rimY, limit, FillFloorY, true)) clamped++;
            }
            // The mound holder itself may have been lifted; if any stem still reaches through the floor, lift the holder.
            float minY = float.MaxValue;
            foreach (Transform child in fill.transform)
            {
                if (child == null || child.name != "sb_item_visual") continue;
                if (TryMeasureItemMesh(child.gameObject, invRoot, out var m)) minY = Mathf.Min(minY, m.MinY);
            }
            if (minY < FillFloorY && minY < float.MaxValue)
                fill.transform.localPosition += new Vector3(0f, FillFloorY - minY, 0f);
            Plugin.Log?.LogInfo($"SupplyBarrels: {barrel.name} fill clamped ({clamped} item meshes) to floor {FillFloorY:0.###} and inner radius {limit:0.###}.");
        }

        private const float FillMargin = 0.016f;
        private static float FillFloorY => UniformBarrel.InnerFloorY + 0.008f;

        private struct ItemMeshMeasure
        {
            public Bounds Bounds;
            public float MinY, MaxY, MaxRadius, HorizRadius;
            public Vector3 WorstPoint;
        }

        private static bool IsUprightPlant(string itemName) =>
            string.Equals(itemName, "Thistle", StringComparison.OrdinalIgnoreCase)
            || string.Equals(itemName, "Dandelion", StringComparison.OrdinalIgnoreCase)
            || NameHas(itemName, "thistle")
            || NameHas(itemName, "dandelion");

        private static bool IsFeatherItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (ItemIs(itemName, "Feathers", "$item_feathers")) return true;
            return NameHas(itemName, "feather") && !NameHas(itemName, "cape") && !NameHas(itemName, "cloak");
        }

        private static bool IsFlintItem(string itemName) =>
            ItemIs(itemName, "Flint", "$item_flint") || NameHas(itemName, "flint");

        private static bool IsBlackMarbleItem(string itemName) =>
            ItemIs(itemName, "BlackMarble", "$item_blackmarble")
            || NameHas(itemName, "blackmarble")
            || NameHas(itemName, "black marble");

        internal static bool IsOatItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (NameHas(itemName, "flour") || NameHas(itemName, "milk") || NameHas(itemName, "meal") || NameHas(itemName, "seed")) return false;
            return ItemIs(itemName, "Oat", "$item_oat") || ItemIs(itemName, "Oats", "$item_oats")
                || NameHas(itemName, "oat");
        }

        private static bool IsNailItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (ItemIs(itemName, "BronzeNails", "$item_bronzenails") || ItemIs(itemName, "IronNails", "$item_ironnails")) return true;
            return NameHas(itemName, "nail");
        }

        private static bool IsFillBedRenderer(Transform t, Transform fill) =>
            IsUnderNamed(t, fill, "sb_fill_bed") || IsUnderNamed(t, fill, "sb_berry_bed");

        /// <summary>
        /// 0.0.29: outer Flint flakes turn so the long axis follows the rim. A radial flake
        /// used to poke the staves and ClampItemMesh yanked the whole piece into the centre.
        /// </summary>
        private static void OrientFlintAlongRim(GameObject vis, Matrix4x4 invRoot, Vector3 center, float rimRadius)
        {
            if (vis == null || !TryMeasureItemMesh(vis, invRoot, out var start)) return;
            float cx = start.Bounds.center.x - center.x;
            float cz = start.Bounds.center.z - center.z;
            float r = Mathf.Sqrt(cx * cx + cz * cz);
            if (r < rimRadius * 0.34f) return;

            Quaternion orig = vis.transform.localRotation;
            Vector3 keep = start.Bounds.center;
            float best = start.MaxRadius;
            Quaternion bestRot = orig;
            for (int i = 1; i < 12; i++)
            {
                vis.transform.localRotation = Quaternion.Euler(0f, i * 15f, 0f) * orig;
                if (!TryMeasureItemMesh(vis, invRoot, out var trial)) continue;
                vis.transform.localPosition += new Vector3(keep.x - trial.Bounds.center.x, 0f, keep.z - trial.Bounds.center.z);
                if (!TryMeasureItemMesh(vis, invRoot, out trial)) continue;
                if (trial.MaxRadius < best)
                {
                    best = trial.MaxRadius;
                    bestRot = vis.transform.localRotation;
                }
            }
            vis.transform.localRotation = bestRot;
            if (TryMeasureItemMesh(vis, invRoot, out var done))
                vis.transform.localPosition += new Vector3(keep.x - done.Bounds.center.x, 0f, keep.z - done.Bounds.center.z);
        }

        /// <summary>
        /// Carrot drops keep a separate carrot_blast greens mesh. Scale those leaf cards down so the
        /// orange roots stay readable, without shrinking the whole carrot past the 0.50 floor.
        /// </summary>
        private static void TameCarrotLeaves(GameObject vis)
        {
            if (vis == null) return;
            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!IsCarrotLeafRenderer(r)) continue;
                if (r.transform == vis.transform) continue;
                r.transform.localScale *= 0.56f;
            }
            foreach (var t in vis.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == vis.transform) continue;
                string n = t.name ?? "";
                if (n.IndexOf("blast", StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("green", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (t.GetComponent<Renderer>() != null) continue;
                t.localScale *= 0.56f;
            }
        }

        private static bool IsCarrotLeafRenderer(Renderer r)
        {
            if (r == null) return false;
            string n = r.gameObject.name ?? "";
            if (n.IndexOf("blast", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("green", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            var mats = r.sharedMaterials;
            if (mats == null) return false;
            foreach (var m in mats)
            {
                if (m == null || m.name == null) continue;
                string mn = m.name.Replace(" (Instance)", "");
                if (mn.IndexOf("carrot_blast", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>Lay carrots so the orange root faces out and up, with the smaller greens tucked inward.</summary>
        private static void OrientCarrotRootOut(GameObject vis, Matrix4x4 invRoot, Slot slot)
        {
            if (vis == null || !TryGetLocalBounds(vis, invRoot, out var b)) return;
            int lng = LargestAxis(b.size);
            if (lng != 0)
            {
                Quaternion lay = Quaternion.FromToRotation(Axis(lng), Vector3.right);
                vis.transform.localRotation = Quaternion.Euler(0f, slot.YawDeg, 0f) * lay * vis.transform.localRotation;
                if (!TryGetLocalBounds(vis, invRoot, out b)) return;
            }
            if (CarrotRootPointsDownOrIn(vis, invRoot, slot))
                vis.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.up) * vis.transform.localRotation;
            float pitch = 18f + Hash01((int)(Mathf.Abs(slot.X * 700f) + Mathf.Abs(slot.Z * 500f)), 71) * 16f;
            float td = (slot.YawDeg + 90f) * Mathf.Deg2Rad;
            vis.transform.localRotation = Quaternion.AngleAxis(-pitch, new Vector3(Mathf.Cos(td), 0f, Mathf.Sin(td))) * vis.transform.localRotation;
        }

        private static bool CarrotRootPointsDownOrIn(GameObject vis, Matrix4x4 invRoot, Slot slot)
        {
            try
            {
                if (!TryGetLocalBounds(vis, invRoot, out var b) || b.size.y < 0.0001f) return false;
                Vector3 radial = new Vector3(slot.X, 0f, slot.Z);
                if (radial.sqrMagnitude < 0.0001f) radial = Vector3.right;
                radial.Normalize();
                float rootOut = 0f, leafOut = 0f;
                int rootN = 0, leafN = 0;
                foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (!TryGetLocalBounds(r.gameObject, invRoot, out var rb)) continue;
                    float outward = (rb.center.x - b.center.x) * radial.x + (rb.center.z - b.center.z) * radial.z;
                    if (IsCarrotLeafRenderer(r)) { leafOut += outward; leafN++; }
                    else { rootOut += outward; rootN++; }
                }
                if (rootN == 0 || leafN == 0) return b.center.y < (b.min.y + b.max.y) * 0.42f;
                return (rootOut / rootN) + 0.004f < (leafOut / leafN);
            }
            catch (Exception) { return false; }
        }

        /// <summary>Stand a plant so the wider head / flower sits above the stem.</summary>
        private static void OrientPlantHeadUp(GameObject vis, Transform holder, Matrix4x4 invRoot)
        {
            if (vis == null || !ShouldFlipHeadUp(vis, holder, invRoot)) return;
            vis.transform.localRotation = Quaternion.Euler(180f, 0f, 0f) * vis.transform.localRotation;
        }

        /// <summary>
        /// 0.0.28: lay turnips on their side and tumble them so the golden bulb faces out and up
        /// at rim height instead of standing as a buried stub with only the greens showing.
        /// </summary>
        private static void OrientTurnipBulbOut(GameObject vis, Matrix4x4 invRoot, Slot slot)
        {
            if (vis == null || !TryGetLocalBounds(vis, invRoot, out var b)) return;
            int lng = LargestAxis(b.size);
            float horiz = Mathf.Max(b.size.x, b.size.z);
            if (b.size.y > horiz * 0.72f || lng == 1)
            {
                Quaternion lay = Quaternion.FromToRotation(Axis(lng), Vector3.right);
                vis.transform.localRotation = Quaternion.Euler(0f, slot.YawDeg, 0f) * lay * vis.transform.localRotation;
                if (!TryGetLocalBounds(vis, invRoot, out b)) return;
            }
            if (TurnipBulbPointsDownOrIn(vis, invRoot, slot))
                vis.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.up) * vis.transform.localRotation;

            float pitch = 28f + Hash01((int)(Mathf.Abs(slot.X * 700f) + Mathf.Abs(slot.Z * 500f)), 63) * 26f;
            float td = (slot.YawDeg + 90f) * Mathf.Deg2Rad;
            vis.transform.localRotation = Quaternion.AngleAxis(-pitch, new Vector3(Mathf.Cos(td), 0f, Mathf.Sin(td))) * vis.transform.localRotation;
        }

        /// <summary>True when the wider turnip bulb sits lower or closer to the barrel centre than the greens.</summary>
        private static bool TurnipBulbPointsDownOrIn(GameObject vis, Matrix4x4 invRoot, Slot slot)
        {
            try
            {
                if (!TryGetLocalBounds(vis, invRoot, out var b) || b.size.y < 0.0001f) return false;
                float midY = b.center.y, h = b.size.y;
                float upSpread = 0f, downSpread = 0f; int upN = 0, downN = 0;
                Vector3 radial = new Vector3(slot.X, 0f, slot.Z);
                if (radial.sqrMagnitude < 0.0001f) radial = Vector3.right;
                radial.Normalize();
                float inSpread = 0f, outSpread = 0f; int inN = 0, outN = 0;
                var lower = LowerLodRenderers(vis);
                foreach (var mf in vis.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled || lower.Contains(mr)) continue;
                    Matrix4x4 m = invRoot * mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        Vector3 p = m.MultiplyPoint3x4(v);
                        float rad = new Vector2(p.x - b.center.x, p.z - b.center.z).magnitude;
                        if (p.y > midY + 0.18f * h) { upSpread += rad; upN++; }
                        else if (p.y < midY - 0.18f * h) { downSpread += rad; downN++; }
                        float along = Vector3.Dot(new Vector3(p.x - b.center.x, 0f, p.z - b.center.z), radial);
                        if (along > 0.12f * Mathf.Max(b.size.x, b.size.z)) { outSpread += rad; outN++; }
                        else if (along < -0.12f * Mathf.Max(b.size.x, b.size.z)) { inSpread += rad; inN++; }
                    }
                }
                bool bulbDown = downN > 0 && upN > 0 && downSpread / downN > upSpread / upN * 1.08f;
                bool bulbIn = inN > 0 && outN > 0 && inSpread / inN > outSpread / outN * 1.08f;
                return bulbDown || bulbIn;
            }
            catch (Exception) { return false; }
        }

        private static bool ShouldFlipHeadUp(GameObject vis, Transform holder, Matrix4x4 invRoot)
        {
            if (HeadIsDown(vis, holder, invRoot)) return true;
            if (!TryGetLocalBounds(vis, invRoot, out var b) || b.size.y < 0.0001f) return false;
            Vector3 pivot = invRoot.MultiplyPoint3x4(vis.transform.position);
            // A pivot in the upper part of the mesh means the stem base is pointing up.
            return pivot.y > b.center.y + 0.18f * b.size.y;
        }

        /// <summary>
        /// Measure a cloned item from its actual mesh points in barrel-local space.
        /// Readable meshes use vertices so stalks, stems and leafy tops are included; otherwise mesh-bounds corners.
        /// </summary>
        private static bool TryMeasureItemMesh(GameObject go, Matrix4x4 worldToLocal, out ItemMeshMeasure measure)
        {
            measure = new ItemMeshMeasure();
            if (go == null) return false;
            bool any = false;
            var bounds = new Bounds();
            float maxR = 0f;
            float minY = float.MaxValue, maxY = float.MinValue;
            Vector3 worst = Vector3.zero;
            var lower = LowerLodRenderers(go);

            void Consider(Vector3 local)
            {
                if (!any) { bounds = new Bounds(local, Vector3.zero); any = true; }
                else bounds.Encapsulate(local);
                minY = Mathf.Min(minY, local.y);
                maxY = Mathf.Max(maxY, local.y);
                float r = new Vector2(local.x, local.z).magnitude;
                if (r >= maxR) { maxR = r; worst = local; }
            }

            void ConsiderMesh(Mesh mesh, Transform t, Renderer rend)
            {
                if (mesh == null || t == null) return;
                if (rend != null && lower.Contains(rend)) return;
                if (!ActiveUnder(t, go.transform)) return;
                Matrix4x4 m = worldToLocal * t.localToWorldMatrix;
                if (mesh.isReadable)
                {
                    var verts = mesh.vertices;
                    if (verts != null && verts.Length > 0)
                    {
                        for (int i = 0; i < verts.Length; i++) Consider(m.MultiplyPoint3x4(verts[i]));
                        return;
                    }
                }
                Bounds lb = mesh.bounds;
                Vector3 c = lb.center, e = lb.extents;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        c.x + ((i & 1) == 0 ? -e.x : e.x),
                        c.y + ((i & 2) == 0 ? -e.y : e.y),
                        c.z + ((i & 4) == 0 ? -e.z : e.z));
                    Consider(m.MultiplyPoint3x4(corner));
                }
            }

            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                ConsiderMesh(mf.sharedMesh, mf.transform, mf.GetComponent<MeshRenderer>());
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                ConsiderMesh(smr.sharedMesh, smr.transform, smr);
            }
            if (!any) return false;
            measure.Bounds = bounds;
            measure.MinY = minY;
            measure.MaxY = maxY;
            measure.MaxRadius = maxR;
            measure.WorstPoint = worst;
            measure.HorizRadius = Mathf.Max(0.01f, Mathf.Max(bounds.extents.x, bounds.extents.z));
            return true;
        }

        /// <summary>
        /// Scale, nudge or lift one cloned item so its mesh stays inside the inner staves and, when seated,
        /// above the barrel floor. Returns false if the mesh cannot be measured.
        /// </summary>
        private static bool ClampItemMesh(GameObject vis, Matrix4x4 invRoot, Vector3 center, float rimY, float limit, float floorY, bool seatFloor)
        {
            if (vis == null) return false;
            for (int pass = 0; pass < 6; pass++)
            {
                if (!TryMeasureItemMesh(vis, invRoot, out var m)) return false;
                if (seatFloor)
                {
                    float height = m.MaxY - m.MinY;
                    float maxH = (rimY + 0.18f) - floorY;
                    if (height > maxH && height > 0.001f)
                    {
                        vis.transform.localScale *= maxH / height;
                        continue;
                    }
                    if (m.MinY < floorY)
                    {
                        vis.transform.localPosition += new Vector3(0f, floorY - m.MinY, 0f);
                        continue;
                    }
                }
                if (m.HorizRadius > limit * 0.98f)
                {
                    vis.transform.localScale *= (limit * 0.96f) / m.HorizRadius;
                    continue;
                }
                if (m.MaxRadius > limit)
                {
                    Vector3 flat = new Vector3(m.WorstPoint.x - center.x, 0f, m.WorstPoint.z - center.z);
                    float wr = flat.magnitude;
                    if (wr > 0.0001f)
                    {
                        vis.transform.localPosition -= flat / wr * (wr - limit);
                        continue;
                    }
                }
                return true;
            }
            return TryMeasureItemMesh(vis, invRoot, out _);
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

        private static Mesh _marbleCubeMesh;
        private static Material _marbleChunkMat;

        /// <summary>Tumbled roughly-cut black marble block using the vanilla BlackMarble material.</summary>
        private static GameObject MakeMarbleChunk(Transform parent, GameObject itemPrefab, int index)
        {
            if (parent == null) return null;
            var vis = new GameObject("sb_item_visual");
            vis.transform.SetParent(parent, false);
            vis.layer = parent.gameObject.layer;
            vis.AddComponent<MeshFilter>().sharedMesh = MarbleCubeMesh();
            var mr = vis.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MarbleChunkMaterial(itemPrefab);
            float sx = 0.092f + Hash01(index, 51) * 0.028f;
            float sy = 0.078f + Hash01(index, 52) * 0.026f;
            float sz = 0.088f + Hash01(index, 53) * 0.030f;
            vis.transform.localScale = new Vector3(sx, sy, sz);
            vis.transform.localRotation = Quaternion.Euler(Hash01(index, 54) * 360f, Hash01(index, 55) * 360f, Hash01(index, 56) * 360f);
            return vis;
        }

        private static Material MarbleChunkMaterial(GameObject itemPrefab)
        {
            if (_marbleChunkMat != null) return _marbleChunkMat;
            Material src = null;
            try
            {
                if (itemPrefab != null)
                    foreach (var r in itemPrefab.GetComponentsInChildren<MeshRenderer>(true))
                        if (r != null && r.sharedMaterial != null) { src = r.sharedMaterial; break; }
            }
            catch (Exception) { }
            if (src == null)
            {
                try
                {
                    var pile = Plugin.FindItemPrefab("BlackMarble");
                    if (pile != null)
                        foreach (var r in pile.GetComponentsInChildren<MeshRenderer>(true))
                            if (r != null && r.sharedMaterial != null) { src = r.sharedMaterial; break; }
                }
                catch (Exception) { }
            }
            Material m = src != null ? new Material(src) : new Material(Shader.Find("Custom/Piece") ?? Shader.Find("Standard"));
            m.name = "sb_blackmarble_chunk";
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            _marbleChunkMat = m;
            return m;
        }

        private static Mesh MarbleCubeMesh()
        {
            if (_marbleCubeMesh != null) return _marbleCubeMesh;
            // Unit cube with slightly clipped corners so the blocks read as rough-cut stone, not perfect dice.
            const float h = 0.5f;
            const float b = 0.08f;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            void Face(Vector3 nrm, Vector3 u, Vector3 vAxis)
            {
                int i = v.Count;
                Vector3[] p =
                {
                    nrm * h - u * (h - b) - vAxis * (h - b),
                    nrm * h + u * (h - b) - vAxis * (h - b),
                    nrm * h + u * (h - b) + vAxis * (h - b),
                    nrm * h - u * (h - b) + vAxis * (h - b),
                };
                for (int k = 0; k < 4; k++)
                {
                    v.Add(p[k]); n.Add(nrm);
                    uv.Add(new Vector2(k == 1 || k == 2 ? 1f : 0f, k >= 2 ? 1f : 0f));
                }
                // Clockwise when viewed from outside so the blocks are not back-face culled.
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.back, Vector3.up);
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.back);
            Face(Vector3.forward, Vector3.left, Vector3.up);
            Face(Vector3.back, Vector3.right, Vector3.up);
            var mesh = new Mesh { name = "sb_blackmarble_cube" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            _marbleCubeMesh = mesh;
            return mesh;
        }

        private static Mesh _featherMesh;
        private static Material _featherMat;
        private static Texture2D _featherTex;

        private static GameObject MakeFillVisual(GameObject itemPrefab, Transform parent, string itemName, int index)
        {
            if (IsBlackMarbleItem(itemName)) return MakeMarbleChunk(parent, itemPrefab, index);
            if (IsFeatherItem(itemName)) return MakeFeatherVisual(parent, itemPrefab, index);
            return MakeVisual(itemPrefab, parent);
        }

        /// <summary>
        /// Vanilla Feathers drops read as dark crumpled fabric in a barrel. Build a lit 3D plume
        /// coloured from the Feathers inventory icon so the fill looks like pale feathers.
        /// </summary>
        private static GameObject MakeFeatherVisual(Transform parent, GameObject itemPrefab, int index)
        {
            if (parent == null) return null;
            var vis = new GameObject("sb_item_visual");
            vis.transform.SetParent(parent, false);
            vis.layer = parent.gameObject.layer;
            vis.AddComponent<MeshFilter>().sharedMesh = FeatherMesh();
            var mr = vis.AddComponent<MeshRenderer>();
            mr.sharedMaterial = FeatherMaterial(itemPrefab);
            float len = 0.118f + Hash01(index, 61) * 0.028f;
            float wid = 0.92f + Hash01(index, 62) * 0.16f;
            vis.transform.localScale = new Vector3(wid, 1f, len / 0.132f);
            vis.transform.localRotation = Quaternion.Euler(
                (Hash01(index, 63) - 0.5f) * 28f,
                Hash01(index, 64) * 360f,
                (Hash01(index, 65) - 0.5f) * 36f);
            return vis;
        }

        private static Material FeatherMaterial(GameObject itemPrefab)
        {
            if (_featherMat != null) return _featherMat;
            Color shaft, vane, tip;
            SampleFeatherPalette(itemPrefab, out shaft, out vane, out tip);
            _featherTex = BuildFeatherTexture(shaft, vane, tip);
            // Use the same lit opaque Custom/Piece path as rice grains and marble chunks.
            Material src = FindOpaquePieceSource();
            Material m = src != null ? new Material(src) : MaterialUtil.NewPieceMaterial(null, "sb_feather");
            m.name = "sb_feather";
            Texture albedo = _featherTex != null ? (Texture)_featherTex : Texture2D.whiteTexture;
            MaterialUtil.SetIf2D(m, "_MainTex", albedo);
            if (m.HasProperty("_DiffuseTex")) m.SetTexture("_DiffuseTex", albedo);
            MaterialUtil.FinishOpaque(m);
            Color cream = new Color(0.93f, 0.89f, 0.80f, 1f);
            if (m.HasProperty("_Color")) m.SetColor("_Color", cream);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cream);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.18f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.18f);
            m.renderQueue = (int)RenderQueue.Geometry;
            _featherMat = m;
            return m;
        }

        private static Material FindOpaquePieceSource()
        {
            try
            {
                var rice = Plugin.FindItemPrefab("rice");
                if (rice != null)
                    foreach (var r in rice.GetComponentsInChildren<MeshRenderer>(true))
                        if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null
                            && r.sharedMaterial.shader.name == "Custom/Piece")
                            return r.sharedMaterial;
            }
            catch (Exception) { }
            try
            {
                var marble = Plugin.FindItemPrefab("BlackMarble");
                if (marble != null)
                    foreach (var r in marble.GetComponentsInChildren<MeshRenderer>(true))
                        if (r != null && r.sharedMaterial != null) return r.sharedMaterial;
            }
            catch (Exception) { }
            return null;
        }

        private static void SampleFeatherPalette(GameObject itemPrefab, out Color shaft, out Color vane, out Color tip)
        {
            shaft = new Color(0.91f, 0.87f, 0.76f, 1f);
            vane = new Color(0.80f, 0.76f, 0.68f, 1f);
            tip = new Color(0.62f, 0.56f, 0.48f, 1f);
            try
            {
                var drop = itemPrefab != null ? itemPrefab.GetComponent<ItemDrop>() : null;
                if (drop == null)
                {
                    var prefab = Plugin.FindItemPrefab("Feathers");
                    drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                }
                Sprite icon = null;
                var icons = drop?.m_itemData?.m_shared?.m_icons;
                if (icons != null && icons.Length > 0) icon = icons[0];
                if (icon == null || icon.texture == null) return;
                Texture2D readable = MakeReadableTexture(icon.texture);
                if (readable == null) return;
                Rect tr = icon.textureRect;
                float sx = icon.texture.width > 0 ? readable.width / (float)icon.texture.width : 1f;
                float sy = icon.texture.height > 0 ? readable.height / (float)icon.texture.height : 1f;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(tr.x * sx), 0, readable.width - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt(tr.y * sy), 0, readable.height - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt(tr.xMax * sx), x0 + 1, readable.width);
                int y1 = Mathf.Clamp(Mathf.CeilToInt(tr.yMax * sy), y0 + 1, readable.height);
                var samples = new List<Color>();
                int stepX = Mathf.Max(1, (x1 - x0) / 16);
                int stepY = Mathf.Max(1, (y1 - y0) / 16);
                for (int y = y0; y < y1; y += stepY)
                    for (int x = x0; x < x1; x += stepX)
                    {
                        Color c = readable.GetPixel(x, y);
                        if (c.a < 0.40f || Luma(c) < 0.18f) continue;
                        samples.Add(c);
                    }
                if (readable != icon.texture) UnityEngine.Object.DestroyImmediate(readable);
                if (samples.Count == 0) return;
                samples.Sort((a, b) => Luma(b).CompareTo(Luma(a)));
                int hi = Mathf.Max(1, samples.Count / 4);
                int loStart = Mathf.Min(samples.Count - 1, samples.Count * 3 / 4);
                Color light = Color.black, mid = Color.black, dark = Color.black;
                for (int i = 0; i < hi; i++) light += samples[i];
                light /= hi;
                int midN = 0;
                for (int i = hi; i < loStart; i++) { mid += samples[i]; midN++; }
                if (midN > 0) mid /= midN; else mid = light;
                int darkN = 0;
                for (int i = loStart; i < samples.Count; i++) { dark += samples[i]; darkN++; }
                if (darkN > 0) dark /= darkN; else dark = mid;
                shaft = LiftFeatherTone(light, 0.78f);
                vane = LiftFeatherTone(mid, 0.68f);
                tip = LiftFeatherTone(dark, 0.50f);
            }
            catch (Exception) { }
        }

        private static Color LiftFeatherTone(Color c, float minLuma)
        {
            c.a = 1f;
            float luma = Luma(c);
            if (luma < minLuma && luma > 0.001f) c = ScaleRgb(c, minLuma / luma);
            c.r = Mathf.Clamp01(c.r);
            c.g = Mathf.Clamp01(c.g);
            c.b = Mathf.Clamp01(c.b);
            return c;
        }

        private static Texture2D BuildFeatherTexture(Color shaft, Color vane, Color tip)
        {
            const int w = 64, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "sb_feather_albedo", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                Color along = Color.Lerp(shaft, Color.Lerp(vane, tip, Mathf.SmoothStep(0.35f, 1f, v)), v * 0.85f);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float dist = Mathf.Abs(u - 0.5f) * 2f;
                    Color c = dist < 0.16f ? Color.Lerp(shaft, along, dist / 0.16f) : along;
                    float barb = 0.92f + 0.08f * Mathf.Sin((v * 46f + dist * 9f) * Mathf.PI);
                    c = ScaleRgb(c, barb);
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        private static Mesh FeatherMesh()
        {
            if (_featherMesh != null) return _featherMesh;
            const int segs = 12;
            const float length = 0.132f;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float HalfWidth(float s)
            {
                if (s < 0.10f) return Mathf.Lerp(0.0032f, 0.008f, s / 0.10f);
                float u = (s - 0.10f) / 0.90f;
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.34f));
                float taper = 1f - Mathf.SmoothStep(0.48f, 1f, u);
                return Mathf.Lerp(0.008f, 0.026f, rise) * Mathf.Max(0.06f, taper);
            }
            int Station(float s, float sideSign)
            {
                int start = v.Count;
                float z = (s - 0.5f) * length;
                float arch = 0.014f * Mathf.Sin(s * Mathf.PI);
                float bend = 0.010f * Mathf.Sin(s * Mathf.PI) * sideSign;
                float hw = HalfWidth(s);
                float thick = 0.0075f + 0.0035f * (1f - s);
                float[] xs = { -hw, -hw * 0.45f, 0f, hw * 0.45f, hw };
                for (int k = 0; k < xs.Length; k++)
                {
                    float x = xs[k] + bend;
                    float yTop = arch + (k == 2 ? 0.0042f : 0.0012f * (1f - Mathf.Abs(xs[k]) / Mathf.Max(hw, 0.0001f)));
                    v.Add(new Vector3(x, yTop, z));
                    n.Add(Vector3.up);
                    uv.Add(new Vector2(k / 4f, s));
                }
                for (int k = 0; k < xs.Length; k++)
                {
                    float x = xs[k] + bend;
                    float yBot = arch - thick;
                    v.Add(new Vector3(x, yBot, z));
                    n.Add(Vector3.down);
                    uv.Add(new Vector2(k / 4f, s));
                }
                return start;
            }
            int prev = -1;
            for (int i = 0; i <= segs; i++)
            {
                float s = i / (float)segs;
                int cur = Station(s, 1f);
                if (prev >= 0)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        int a = prev + k, b = prev + k + 1, c = cur + k, d = cur + k + 1;
                        // Clockwise when viewed from above, matching the marble cubes that already render.
                        t.Add(a); t.Add(d); t.Add(b);
                        t.Add(a); t.Add(c); t.Add(d);
                        int ab = prev + 5 + k, bb = prev + 5 + k + 1, cb = cur + 5 + k, db = cur + 5 + k + 1;
                        // Reverse winding so the underside is visible from below.
                        t.Add(ab); t.Add(bb); t.Add(db);
                        t.Add(ab); t.Add(db); t.Add(cb);
                    }
                    // Side walls so the plume has thickness from every angle.
                    int[] edge = { 0, 4 };
                    foreach (int e in edge)
                    {
                        int top0 = prev + e, top1 = cur + e, bot0 = prev + 5 + e, bot1 = cur + 5 + e;
                        if (e == 0)
                        {
                            t.Add(top0); t.Add(bot0); t.Add(top1);
                            t.Add(top1); t.Add(bot0); t.Add(bot1);
                        }
                        else
                        {
                            t.Add(top0); t.Add(top1); t.Add(bot0);
                            t.Add(top1); t.Add(bot1); t.Add(bot0);
                        }
                    }
                }
                prev = cur;
            }
            var mesh = new Mesh { name = "sb_feather" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _featherMesh = mesh;
            return mesh;
        }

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
            StripLodGroups(vis);
            SetLayerRecursive(vis.transform, parent.gameObject.layer);
            vis.SetActive(true);
            EnableVisualMeshes(vis);
            SanitizeBarrelVisual(vis);
            return vis;
        }

        /// <summary>Item drops sometimes leave stalk, leaf or LOD0 meshes disabled on the prefab. Turn those mesh renderers on so the fill shows the whole item and bounds include stems and greens.</summary>
        private static void EnableVisualMeshes(GameObject vis)
        {
            if (vis == null) return;
            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!ActiveUnder(r.transform, vis.transform)) continue;
                r.enabled = true;
                r.forceRenderingOff = false;
            }
        }

        private static readonly Dictionary<int, Material> SanitizedBarrelMats = new Dictionary<int, Material>();

        /// <summary>Drops LODGroups so cloned barrel items never cull or pop at close range.</summary>
        private static void StripLodGroups(GameObject root)
        {
            if (root == null) return;
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true))
            {
                if (lod == null) continue;
                SafeDestroy(lod);
            }
        }

        /// <summary>Sanitize every mesh renderer on a cloned barrel item visual.</summary>
        private static void SanitizeBarrelVisual(GameObject vis)
        {
            if (vis == null) return;
            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                var next = new Material[mats.Length];
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    next[i] = SanitizeBarrelMaterial(mats[i]);
                    if (next[i] != mats[i]) changed = true;
                }
                if (changed) r.sharedMaterials = next;
            }
        }

        /// <summary>
        /// Keep native item shaders. Emissive materials (Greydwarf Eye, Freeze Gland, Guck) and
        /// alpha-cutout materials (Tomato, Dandelion, Carrot, Turnip, Feathers) stay on their
        /// original shaders so glow and clipping survive. Wind sway and close-up camera fade are
        /// zeroed on the original shader. Only opaque, non-cutout, non-emissive wind/fade meshes
        /// such as Potato and Rice are rewritten onto Custom/Piece.
        /// </summary>
        internal static Material SanitizeBarrelMaterial(Material mat)
        {
            if (mat == null) return null;
            bool cutout = MaterialUsesCutout(mat);
            bool emissive = MaterialIsEmissive(mat);
            bool windOrFade = NeedsWindOrFadeQuiet(mat);
            if (!cutout && !emissive && !windOrFade) return mat;
            // Native cutout / emission shaders stay in place even when they also carry wind or fade.
            // Custom/Piece and Standard cutout swaps turn Feathers, Tomato, Dandelion, Carrot and
            // Turnip cards into solid squares, and they strip Greydwarf Eye / Thistle glow.
            if ((cutout || emissive) && !windOrFade) return mat;

            int id = mat.GetInstanceID();
            if (SanitizedBarrelMats.TryGetValue(id, out var cached) && cached != null) return cached;

            Material clean;
            if (cutout || emissive)
            {
                // Preserve the native clipping / emission shader. Only calm wind and camera fade.
                clean = new Material(mat);
                clean.name = "sb_sanitized_" + (mat.name ?? "mat");
                DisableWindAndFade(clean);
            }
            else
            {
                Texture mainTex = FirstMaterialTexture(mat, "_MainTex", "_DiffuseTex", "_BaseMap");
                Texture bump = FirstMaterialTexture(mat, "_BumpMap", "_NormalMap", "_BumpTex");
                Color color = mat.HasProperty("_Color") ? mat.GetColor("_Color")
                    : (mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white);
                float bumpScale = mat.HasProperty("_BumpScale") ? mat.GetFloat("_BumpScale") : 1f;
                float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                float gloss = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness")
                    : (mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.2f);
                Shader lit = Shader.Find("Custom/Piece") ?? Shader.Find("Standard") ?? Shader.Find("Diffuse");
                clean = lit != null ? new Material(lit) : new Material(mat);
                clean.name = "sb_sanitized_" + (mat.name ?? "mat");
                if (clean.HasProperty("_MainTex") && mainTex != null) clean.SetTexture("_MainTex", mainTex);
                if (clean.HasProperty("_Color")) clean.SetColor("_Color", color);
                if (clean.HasProperty("_BaseColor")) clean.SetColor("_BaseColor", color);
                if (clean.HasProperty("_BumpMap") && bump != null)
                {
                    clean.SetTexture("_BumpMap", bump);
                    clean.EnableKeyword("_NORMALMAP");
                }
                if (clean.HasProperty("_BumpScale")) clean.SetFloat("_BumpScale", bumpScale);
                if (clean.HasProperty("_Metallic")) clean.SetFloat("_Metallic", metallic);
                if (clean.HasProperty("_Glossiness")) clean.SetFloat("_Glossiness", gloss);
                if (clean.HasProperty("_Smoothness")) clean.SetFloat("_Smoothness", gloss);
                if (clean.HasProperty("_Cutoff")) clean.SetFloat("_Cutoff", 0f);
                clean.DisableKeyword("_ALPHATEST_ON");
                clean.DisableKeyword("_ALPHABLEND_ON");
                clean.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                clean.renderQueue = (int)RenderQueue.Geometry;
                DisableWindAndFade(clean);
            }

            SanitizedBarrelMats[id] = clean;
            return clean;
        }

        private static bool MaterialIsEmissive(Material mat)
        {
            if (mat == null) return false;
            try { if (mat.IsKeywordEnabled("_EMISSION")) return true; } catch (Exception) { }
            if (mat.HasProperty("_EmissionColor") && Luma(mat.GetColor("_EmissionColor")) > 0.04f) return true;
            if (mat.HasProperty("_EmissiveColor") && Luma(mat.GetColor("_EmissiveColor")) > 0.04f) return true;
            if (FirstMaterialTexture(mat, "_EmissionMap", "_EmissiveTex") != null) return true;
            return false;
        }

        private static bool NeedsWindOrFadeQuiet(Material mat)
        {
            if (mat == null || mat.shader == null) return false;
            string shader = mat.shader.name ?? "";
            if (ShaderLooksStaticLit(shader)) return false;
            if (ContainsAny(shader, "Vegetation", "Grass", "Foliage", "Plant", "Tree", "Leaf")) return true;
            foreach (var prop in new[]
            {
                "_PushCloth", "_PushClothMode", "_PushDistance", "_SwayDistance", "_SwaySpeed",
                "_Wind", "_Wave", "_CamFade", "_CamCull", "_FadeDistance", "_FadeDistanceMin",
                "_FadeDistanceMax", "_CameraFadeDistanceMin", "_CameraNearFadeDistance"
            })
            {
                if (mat.HasProperty(prop)) return true;
            }
            if (mat.HasProperty("_RippleDistance") && !ShaderLooksStaticLit(shader)) return true;
            return false;
        }

        private static bool NeedsBarrelSanitize(Material mat) =>
            MaterialUsesCutout(mat) || MaterialIsEmissive(mat) || NeedsWindOrFadeQuiet(mat);

        private static bool ShaderLooksStaticLit(string shader)
        {
            if (string.IsNullOrEmpty(shader)) return false;
            return shader.IndexOf("Custom/Piece", StringComparison.OrdinalIgnoreCase) >= 0
                || shader.IndexOf("Custom/StaticRock", StringComparison.OrdinalIgnoreCase) >= 0
                || shader.Equals("Standard", StringComparison.OrdinalIgnoreCase)
                || shader.IndexOf("Standard (", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Custom/Piece alpha-cutout setup used by vanilla straw roofs and beds. Keeps leaf,
        /// feather and flower margins punched out without wind sway or camera-distance fade.
        /// </summary>
        private static void ConfigurePieceCutout(Material clean, float cutoff)
        {
            if (clean == null) return;
            if (clean.HasProperty("_Mode")) clean.SetFloat("_Mode", 1f);
            clean.SetOverrideTag("RenderType", "TransparentCutout");
            clean.SetInt("_SrcBlend", (int)BlendMode.One);
            clean.SetInt("_DstBlend", (int)BlendMode.Zero);
            clean.SetInt("_ZWrite", 1);
            clean.EnableKeyword("_ALPHATEST_ON");
            clean.DisableKeyword("_ALPHABLEND_ON");
            clean.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            clean.renderQueue = (int)RenderQueue.AlphaTest;
            if (clean.HasProperty("_Cutoff")) clean.SetFloat("_Cutoff", cutoff > 0.01f ? cutoff : 0.5f);
            if (clean.HasProperty("_Cull")) clean.SetFloat("_Cull", 0f);
            if (clean.HasProperty("_TwoSidedNormals")) clean.SetFloat("_TwoSidedNormals", 1f);
            clean.EnableKeyword("_TWOSIDEDNORMALS_ON");
            if (clean.HasProperty("_AddRain")) clean.SetFloat("_AddRain", 0f);
            if (clean.HasProperty("_AddSnow")) clean.SetFloat("_AddSnow", 0f);
        }

        private static bool MaterialUsesCutout(Material mat)
        {
            if (mat == null) return false;
            if (mat.IsKeywordEnabled("_ALPHATEST_ON")) return true;
            if (MaterialNameLooksCutout(mat.name)) return true;
            if (mat.renderQueue >= 2400 && mat.renderQueue < 3000) return true;
            try
            {
                string renderType = mat.GetTag("RenderType", false) ?? "";
                if (ContainsAny(renderType, "Cutout", "Transparent")) return true;
            }
            catch (Exception) { }
            string shader = mat.shader != null ? mat.shader.name ?? "" : "";
            bool vegetation = ContainsAny(shader, "Vegetation", "Grass", "Foliage", "Leaf", "Plant");
            Texture mainTex = FirstMaterialTexture(mat, "_MainTex", "_DiffuseTex", "_BaseMap");
            bool sampled = TextureIsReadableOrSampled(mainTex);
            bool texCutout = TextureHasCutoutAlpha(mainTex);
            bool opaqueAlbedo = sampled && mainTex != null && !texCutout;
            if (texCutout) return true;
            if (mat.HasProperty("_Cutoff") && mat.GetFloat("_Cutoff") > 0.01f && !opaqueAlbedo) return true;
            // Custom/Vegetation and Custom/Grass always punch leaf margins. If the albedo cannot
            // be sampled, keep cutout so Carrot and Turnip greens do not become black quads.
            // Opaque Potato / Rice albedos stay on the static Custom/Piece path.
            if (vegetation && !opaqueAlbedo) return true;
            return false;
        }

        private static bool MaterialNameLooksCutout(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return ContainsAny(name, "feather", "dandelion", "thistle", "tomato", "carrot", "turnip", "leaf", "greens");
        }

        private static bool TextureIsReadableOrSampled(Texture tex)
        {
            if (tex == null) return false;
            if (tex is Texture2D t2d && t2d.isReadable) return true;
            Texture2D copy = null;
            try
            {
                copy = MakeReadableTexture(tex);
                return copy != null;
            }
            catch (Exception) { return false; }
            finally
            {
                if (copy != null && copy != tex) UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        private static bool TextureHasCutoutAlpha(Texture tex)
        {
            if (tex == null) return false;
            Texture2D readable = null;
            try
            {
                readable = MakeReadableTexture(tex);
                if (readable == null) return false;
                int stepX = Mathf.Max(1, readable.width / 16);
                int stepY = Mathf.Max(1, readable.height / 16);
                int transparent = 0, opaque = 0;
                for (int y = 0; y < readable.height; y += stepY)
                    for (int x = 0; x < readable.width; x += stepX)
                    {
                        float a = readable.GetPixel(x, y).a;
                        if (a < 0.90f) transparent++;
                        else opaque++;
                    }
                return transparent > 0 && opaque > 0;
            }
            catch (Exception) { return false; }
            finally
            {
                if (readable != null && readable != tex) UnityEngine.Object.DestroyImmediate(readable);
            }
        }

        private static void DisableWindAndFade(Material mat)
        {
            if (mat == null) return;
            foreach (var prop in new[]
            {
                "_SwayDistance", "_SwaySpeed", "_RippleDistance", "_RippleSpeed", "_PushDistance",
                "_PushCloth", "_PushClothMode", "_CamCull", "_Height", "_Wind", "_Wave",
                "_FadeDistance", "_FadeDistanceMin", "_FadeDistanceMax", "_CamFade"
            })
            {
                if (mat.HasProperty(prop)) mat.SetFloat(prop, 0f);
            }
            foreach (var key in new[]
            {
                "_CAMCULL_ON", "_PUSHCLOTHMODE_ON", "_UV2HEIGHT_ON", "_WIND_ON", "_WAVE_ON"
            })
                mat.DisableKeyword(key);
        }

        private static Texture FirstMaterialTexture(Material mat, params string[] props)
        {
            if (mat == null) return null;
            foreach (var prop in props)
                if (mat.HasProperty(prop) && mat.GetTexture(prop) != null) return mat.GetTexture(prop);
            return null;
        }

        private static bool ContainsAny(string text, params string[] tokens)
        {
            if (string.IsNullOrEmpty(text) || tokens == null) return false;
            foreach (var token in tokens)
                if (!string.IsNullOrEmpty(token) && text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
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
            StripParticleFx(root);
        }

        /// <summary>Drop prefab sparkle / VFX so fills never keep a ParticleSystemRenderer cloud.</summary>
        private static void StripParticleFx(GameObject root)
        {
            if (root == null) return;
            foreach (var pr in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (pr == null) continue;
                pr.enabled = false;
                SafeDestroy(pr);
            }
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                SafeDestroy(ps);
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

        internal static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            var r = new Bounds();
            bool any = false;
            Encapsulate(ref r, ref any, b, m);
            return r;
        }

        public static bool TryGetBounds(GameObject go, out Bounds bounds) => TryGetWorldBounds(go, out bounds);

        internal static bool TryGetWorldBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            var lowerLod = LowerLodRenderers(go);
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;
                if (mr != null && lowerLod.Contains(mr)) continue;
                if (!ActiveUnder(mf.transform, go.transform)) continue;
                Encapsulate(ref bounds, ref any, mf.sharedMesh.bounds, mf.transform.localToWorldMatrix);
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || !smr.enabled) continue;
                if (lowerLod.Contains(smr)) continue;
                if (!ActiveUnder(smr.transform, go.transform)) continue;
                Encapsulate(ref bounds, ref any, smr.sharedMesh.bounds, smr.transform.localToWorldMatrix);
            }
            return any;
        }

        /// <summary>Renderers that only belong to LOD1+ of an LODGroup (lower-detail copies), excluded from measuring.</summary>
        private static HashSet<Renderer> LowerLodRenderers(GameObject go)
        {
            var lower = new HashSet<Renderer>();
            try
            {
                foreach (var lg in go.GetComponentsInChildren<LODGroup>(true))
                {
                    if (lg == null) continue;
                    var lods = lg.GetLODs();
                    if (lods == null || lods.Length < 2) continue;
                    var top = new HashSet<Renderer>();
                    foreach (var r in lods[0].renderers) if (r != null) top.Add(r);
                    for (int i = 1; i < lods.Length; i++)
                        foreach (var r in lods[i].renderers)
                            if (r != null && !top.Contains(r)) lower.Add(r);
                }
            }
            catch (Exception) { }
            return lower;
        }

        private static bool IsUnderNamed(Transform t, Transform root, string name)
        {
            while (t != null)
            {
                if (t.name == name) return true;
                if (t == root) break;
                t = t.parent;
            }
            return false;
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
    
        // ---------------------------------------------------------------- pile splitting

        private static readonly HashSet<string> PileItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "BoneFragments", "BronzeNails", "IronNails", "Oat", "Oats",
        };

        private static bool IsPileItem(string itemName) => itemName != null && PileItems.Contains(itemName);

        private class Piece
        {
            public Mesh Mesh;
            public Material[] Mats;
            public Matrix4x4 ToSample;   // mesh space -> sample root space
            public Bounds Bounds;        // in sample root space
        }

        private static Transform TemplateRoot;

        private static Transform GetTemplateRoot()
        {
            if (TemplateRoot != null) return TemplateRoot;
            var go = new GameObject("sb_piece_templates");
            go.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(go);
            TemplateRoot = go.transform;
            return TemplateRoot;
        }

        /// <summary>
        /// Splits a stripped item visual into its separate loose pieces. Pieces are separate mesh objects, or
        /// disconnected islands of one mesh (vertices joined through triangles, seam duplicates welded by position).
        /// Returns one inactive template per piece (pivot at the piece centre, in the sample's orientation), or an
        /// empty list when the item is a single piece.
        /// </summary>
        private static List<GameObject> SplitPile(GameObject sample, string itemName, Bounds sampleBounds, out string note)
        {
            note = "";
            var result = new List<GameObject>();
            var pieces = new List<Piece>();
            var toSample = sample.transform.worldToLocalMatrix;
            var lowerLod = LowerLodRenderers(sample);
            int meshCount = 0, unreadable = 0;

            foreach (var mf in sample.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled || lowerLod.Contains(mr)) continue;
                if (!ActiveUnder(mf.transform, sample.transform)) continue;
                meshCount++;
                var mesh = mf.sharedMesh;
                Matrix4x4 m = toSample * mf.transform.localToWorldMatrix;
                List<Mesh> islands = null;
                if (mesh.isReadable)
                {
                    try { islands = SplitIslands(mesh); }
                    catch (Exception e) { note = "island split error: " + e.Message; }
                }
                else unreadable++;
                if (islands == null || islands.Count <= 1)
                {
                    pieces.Add(new Piece { Mesh = mesh, Mats = mr.sharedMaterials, ToSample = m, Bounds = XBounds(mesh.bounds, m) });
                }
                else
                {
                    foreach (var isl in islands)
                        pieces.Add(new Piece { Mesh = isl, Mats = mr.sharedMaterials, ToSample = m, Bounds = XBounds(isl.bounds, m) });
                }
            }
            foreach (var smr in sample.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || !smr.enabled || lowerLod.Contains(smr)) continue;
                meshCount++;
                Matrix4x4 m = toSample * smr.transform.localToWorldMatrix;
                pieces.Add(new Piece { Mesh = smr.sharedMesh, Mats = smr.sharedMaterials, ToSample = m, Bounds = XBounds(smr.sharedMesh.bounds, m) });
            }

            // Drop specks (tiny fragments under 8% of the largest piece).
            float largest = 0f;
            foreach (var p in pieces) largest = Mathf.Max(largest, MaxDim(p.Bounds.size));
            pieces.RemoveAll(p => MaxDim(p.Bounds.size) < largest * 0.08f);

            if (pieces.Count < 2)
            {
                note = $"{meshCount} mesh(es), {pieces.Count} piece(s)" + (unreadable > 0 ? $", {unreadable} not readable" : "");
                return result;
            }

            // Only treat it as a pile when the pieces are small compared with the whole drop,
            // unless it is one of the known pile items.
            float whole = MaxDim(sampleBounds.size);
            var sizes = new List<float>();
            foreach (var p in pieces) sizes.Add(MaxDim(p.Bounds.size));
            sizes.Sort();
            float median = sizes[sizes.Count / 2];
            if (!IsPileItem(itemName) && median > 0.6f * whole)
            {
                note = $"{pieces.Count} pieces but not a loose pile";
                return result;
            }

            var root = GetTemplateRoot();
            Quaternion sampleRot = sample.transform.rotation;
            foreach (var p in pieces)
            {
                var t = new GameObject("sb_piece");
                t.transform.SetParent(root, false);
                var child = new GameObject("mesh");
                child.transform.SetParent(t.transform, false);
                // child local = sample space, then recentre on the piece bounds
                Decompose(p.ToSample, out var lp, out var lr, out var ls);
                child.transform.localPosition = lp - p.Bounds.center;
                child.transform.localRotation = lr;
                child.transform.localScale = ls;
                child.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                child.AddComponent<MeshRenderer>().sharedMaterials = p.Mats;
                t.layer = sample.layer;
                child.layer = sample.layer;
                result.Add(t);
            }
            note = $"{meshCount} mesh(es), {pieces.Count} pieces, median piece {median:0.###} of whole {whole:0.###}";
            return result;
        }

        private static float MaxDim(Vector3 v) => Mathf.Max(v.x, Mathf.Max(v.y, v.z));

        private static Bounds XBounds(Bounds b, Matrix4x4 m)
        {
            var r = new Bounds();
            bool any = false;
            Encapsulate(ref r, ref any, b, m);
            return r;
        }

        private static void Decompose(Matrix4x4 m, out Vector3 pos, out Quaternion rot, out Vector3 scale)
        {
            pos = m.GetColumn(3);
            Vector3 cx = m.GetColumn(0), cy = m.GetColumn(1), cz = m.GetColumn(2);
            scale = new Vector3(cx.magnitude, cy.magnitude, cz.magnitude);
            if (Vector3.Dot(Vector3.Cross(cx, cy), cz) < 0f) scale.x = -scale.x;
            if (cz.sqrMagnitude < 1e-12f) cz = Vector3.forward;
            if (cy.sqrMagnitude < 1e-12f) cy = Vector3.up;
            rot = Quaternion.LookRotation(cz, cy);
        }

        private static List<Mesh> SplitIslands(Mesh mesh)
        {
            var verts = mesh.vertices;
            int n = verts.Length;
            if (n == 0) return null;
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[b] = a; }

            // weld seam duplicates
            var seen = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(verts[i].x * 2000f), Mathf.RoundToInt(verts[i].y * 2000f), Mathf.RoundToInt(verts[i].z * 2000f));
                if (seen.TryGetValue(k, out var j)) Union(i, j); else seen[k] = j = i;
            }
            var subs = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) return null;
                var tri = mesh.GetTriangles(s);
                subs.Add(tri);
                for (int i = 0; i + 2 < tri.Length; i += 3) { Union(tri[i], tri[i + 1]); Union(tri[i], tri[i + 2]); }
            }
            var groups = new Dictionary<int, List<int>>();
            for (int s = 0; s < subs.Count; s++)
            {
                var tri = subs[s];
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    int g = Find(tri[i]);
                    if (!groups.TryGetValue(g, out var list)) { list = new List<int>(); groups[g] = list; }
                    list.Add(s); list.Add(i);
                }
            }
            if (groups.Count <= 1) return null;
            if (groups.Count > 200) return null;

            var normals = mesh.normals; var uv = mesh.uv; var cols = mesh.colors;
            var result = new List<Mesh>();
            foreach (var kv in groups)
            {
                var map = new Dictionary<int, int>();
                var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var nc = new List<Color>();
                var subTris = new List<int>[subs.Count];
                for (int s = 0; s < subs.Count; s++) subTris[s] = new List<int>();
                var list = kv.Value;
                for (int e = 0; e < list.Count; e += 2)
                {
                    int s = list[e], i = list[e + 1];
                    for (int c = 0; c < 3; c++)
                    {
                        int vi = subs[s][i + c];
                        if (!map.TryGetValue(vi, out var ni))
                        {
                            ni = nv.Count; map[vi] = ni;
                            nv.Add(verts[vi]);
                            if (normals != null && normals.Length == n) nn.Add(normals[vi]);
                            if (uv != null && uv.Length == n) nu.Add(uv[vi]);
                            if (cols != null && cols.Length == n) nc.Add(cols[vi]);
                        }
                        subTris[s].Add(ni);
                    }
                }
                var m = new Mesh { name = mesh.name + "_part" };
                m.SetVertices(nv);
                int used = 0;
                for (int s = 0; s < subs.Count; s++) if (subTris[s].Count > 0) used++;
                m.subMeshCount = subs.Count;
                for (int s = 0; s < subs.Count; s++) m.SetTriangles(subTris[s], s);
                if (nn.Count == nv.Count) m.SetNormals(nn); else m.RecalculateNormals();
                if (nu.Count == nv.Count) m.SetUVs(0, nu);
                if (nc.Count == nv.Count) m.SetColors(nc);
                m.RecalculateBounds();
                result.Add(m);
            }
            return result;
        }

        private static GameObject ClonePart(GameObject template, Transform parent)
        {
            var vis = UnityEngine.Object.Instantiate(template, parent, false);
            if (vis == null) return null;
            vis.name = "sb_item_visual";
            StripLodGroups(vis);
            SetLayerRecursive(vis.transform, parent.gameObject.layer);
            vis.SetActive(true);
            EnableVisualMeshes(vis);
            SanitizeBarrelVisual(vis);
            return vis;
        }

        private static float PartLargest(GameObject part, Transform holder)
        {
            if (!TryGetLocalBounds(part, holder.worldToLocalMatrix, out var b)) return 0f;
            return MaxDim(b.size);
        }

        /// <summary>Bounds whose size is the per-axis median of the piece sizes (orientation of the sample).</summary>
        private static Bounds MedianPartBounds(List<GameObject> parts, Transform holder)
        {
            var xs = new List<float>(); var ys = new List<float>(); var zs = new List<float>();
            foreach (var p in parts)
            {
                if (p == null) continue;
                // templates are inactive; measure their mesh children directly in template space
                var b = new Bounds(); bool any = false;
                foreach (var mf in p.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    Matrix4x4 m = p.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    Encapsulate(ref b, ref any, mf.sharedMesh.bounds, m);
                }
                if (!any) continue;
                xs.Add(b.size.x); ys.Add(b.size.y); zs.Add(b.size.z);
            }
            if (xs.Count == 0) return new Bounds(Vector3.zero, Vector3.one * 0.1f);
            xs.Sort(); ys.Sort(); zs.Sort();
            int k = xs.Count / 2;
            return new Bounds(Vector3.zero, new Vector3(xs[k], ys[k], zs[k]));
        }

        // ---------------------------------------------------------------- fill bed

        private static readonly Dictionary<string, Material> FillBedMats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> FillBedTextures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Keep the 0.0.28 berry-bed entry point; 0.0.29 seats a universal deeper-layer bed.</summary>
        internal static void SeatBerryBed(GameObject barrel, GameObject fill, string itemName) => SeatFillBed(barrel, fill, itemName);

        /// <summary>
        /// 0.0.29: every item-pile barrel gets a domed, shaded, speckled deeper layer of that item
        /// under the visible top copies. Rice, sheaves and liquids keep their own full-coverage fills.
        /// The 0.0.28 berry bed cloned the item shader, then multiplied a dark _Color by dark vertex
        /// colours and left bump maps on a mesh with no UVs, which crushed the bed toward black.
        /// This bed follows Rice's lit setup: item shader, white _Color, speckled _MainTex, no vertex
        /// colours, cleared bump maps, upward normals and planar UVs.
        /// </summary>
        internal static void SeatFillBed(GameObject barrel, GameObject fill, string itemName)
        {
            if (barrel == null || fill == null) return;
            if (SkipFillBed(fill, itemName)) return;
            try
            {
                DestroyNamedChild(fill.transform, "sb_fill_bed");
                DestroyNamedChild(fill.transform, "sb_berry_bed");

                var invRoot = barrel.transform.worldToLocalMatrix;
                float rimY = UniformBarrel.Height;
                float rimRadius = UniformBarrel.InnerRadius;
                float floorY = FillFloorY;
                Vector3 center = Vector3.zero;
                bool openTop = true;
                if (!UniformBarrel.IsUniform(barrel) && TryGetWorldBounds(barrel, out var wb))
                {
                    Bounds lb = TransformBounds(wb, invRoot);
                    center = lb.center;
                    rimY = lb.max.y;
                    rimRadius = Mathf.Max(lb.extents.x, lb.extents.z) * 0.71f;
                    floorY = lb.min.y + 0.02f;
                    openTop = barrel.transform.Find("New") != null;
                }
                else if (UniformBarrel.IsUniform(barrel))
                {
                    center = Vector3.zero;
                    rimY = UniformBarrel.Height;
                    rimRadius = UniformBarrel.InnerRadius;
                    floorY = FillFloorY;
                }

                float holderLift = fill.transform.localPosition.y;
                if (IsFlintItem(itemName) || IsBlackMarbleItem(itemName))
                {
                    float limit = rimRadius - FillMargin;
                    foreach (Transform child in fill.transform)
                    {
                        if (child == null || child.name != "sb_item_visual") continue;
                        OrientFlintAlongRim(child.gameObject, invRoot, center, rimRadius);
                        ClampItemMesh(child.gameObject, invRoot, center, rimY, limit, floorY, true);
                    }
                }
                var items = new List<ItemMeshMeasure>();
                foreach (Transform child in fill.transform)
                {
                    if (child == null || child.name != "sb_item_visual") continue;
                    if (TryMeasureItemMesh(child.gameObject, invRoot, out var m)) items.Add(m);
                }
                if (items.Count == 0) return;

                float bedR = rimRadius * 0.995f;
                float opening = rimRadius * 2f;
                bool upright = IsUprightPlant(itemName);
                // 0.0.31: keep the deeper-layer bed tucked under the lower third of the top copies
                // so it fills gaps without swelling up through nails, feathers or flower stems.
                float domeH = upright ? 0.008f : 0.10f * opening;
                float bedEdgeY = openTop ? rimY - 0.055f * rimRadius : rimY + 0.01f;

                float equatorSum = 0f;
                int equatorN = 0;
                float topLimit = float.PositiveInfinity;
                float minItemY = float.PositiveInfinity;
                foreach (var m in items)
                {
                    float x = m.Bounds.center.x - center.x;
                    float z = m.Bounds.center.z - center.z;
                    float q = Mathf.Clamp01((x * x + z * z) / Mathf.Max(bedR * bedR, 0.0001f));
                    float surface = domeH * (1f - q) + (upright ? 0f : RiceBump(x, z, bedR, domeH));
                    float height = Mathf.Max(0.008f, m.MaxY - m.MinY);
                    minItemY = Mathf.Min(minItemY, m.MinY);
                    float nestle = upright ? 0.08f : (height > 0.14f ? 0.20f : 0.30f);
                    float equator = m.MinY + nestle * height;
                    equatorSum += equator - surface;
                    equatorN++;
                    float cover = upright ? 0.16f : 0.38f;
                    topLimit = Mathf.Min(topLimit, m.MinY + cover * height - surface);
                }
                if (equatorN > 0) bedEdgeY = equatorSum / equatorN;
                if (!float.IsInfinity(topLimit) && bedEdgeY > topLimit) bedEdgeY = topLimit;
                if (upright && !float.IsInfinity(minItemY))
                    bedEdgeY = Mathf.Min(bedEdgeY, minItemY + 0.010f);

                float peak = bedEdgeY + domeH + (upright ? 0f : RiceBump(0f, 0f, bedR, domeH));
                float minPeak = floorY + (upright ? 0.018f : 0.032f);
                if (peak < minPeak) bedEdgeY += minPeak - peak;
                if (!float.IsInfinity(topLimit) && bedEdgeY > topLimit) bedEdgeY = topLimit;
                if (upright && !float.IsInfinity(minItemY) && bedEdgeY + domeH > minItemY + 0.016f)
                    bedEdgeY = minItemY + 0.016f - domeH;

                float skirt = Mathf.Max(0.08f, bedEdgeY - floorY + 0.04f);
                var bed = new GameObject("sb_fill_bed");
                bed.transform.SetParent(fill.transform, false);
                bed.layer = fill.layer;
                var bedMesh = MakeDome(bedR, domeH, skirt, !upright);
                bed.AddComponent<MeshFilter>().sharedMesh = bedMesh;
                bed.AddComponent<MeshRenderer>().sharedMaterial = FillBedMaterial(fill, itemName);
                bed.transform.localPosition = new Vector3(center.x, bedEdgeY - holderLift, center.z);

                if (IsBerryItem(itemName)) NestleBerriesIntoBed(fill, invRoot, center, bedR, domeH, bedEdgeY);
                if (IsFeatherItem(itemName)) SeatFeathersAboveBed(fill, invRoot, center, bedR, domeH, bedEdgeY, rimY);
                Plugin.Log?.LogInfo($"SupplyBarrels: {barrel.name} fill bed ({itemName}): radius {bedR:0.###}, dome {domeH:0.###}, edge {bedEdgeY:0.###}, items {items.Count}.");
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"SupplyBarrels: fill bed for {itemName} failed: {e.Message}");
            }
        }

        private static bool SkipFillBed(GameObject fill, string itemName)
        {
            if (fill != null && (fill.transform.Find("sb_rice_bed") != null || fill.transform.Find("sb_oat_bed") != null)) return true;
            if (string.Equals(itemName, "rice", StringComparison.OrdinalIgnoreCase) || IsOatItem(itemName)) return true;
            if (IsSheafItem(itemName)) return true;
            return IsLiquidFillItem(itemName);
        }

        internal static bool IsLiquidFillItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (IsNonLiquidLookalike(itemName)) return false;
            if (LooksLikeWater(itemName)) return true;
            if (LooksLikeMeadBase(itemName) || LooksLikeMead(itemName)) return true;
            if (HasNameToken(itemName, "milk", "sap", "potion", "barleywine",
                "oil", "broth", "vinegar", "wine", "ale", "beer",
                "juice", "soup", "tea", "coffee"))
                return true;
            return false;
        }

        private static bool IsNonLiquidLookalike(string itemName)
        {
            return NameHas(itemName, "watermelon")
                || NameHas(itemName, "waterlily")
                || NameHas(itemName, "water seed")
                || NameHas(itemName, "waterseed")
                || NameHas(itemName, "meadow")
                || HasNameToken(itemName, "kale", "sapling", "scale", "serpentscale",
                    "pale", "whale", "soil", "foil", "honey", "tar")
                || ItemIs(itemName, "Tar", "$item_tar")
                || NameHas(itemName, "boiledegg")
                || NameHas(itemName, "boiled egg");
        }

        /// <summary>
        /// Token / word-boundary match. Splits on punctuation and camelCase so "Kale" is not "Ale",
        /// "SerpentScale" is not "Ale", and "sapling" is not "Sap".
        /// </summary>
        private static bool HasNameToken(string itemName, params string[] tokens)
        {
            if (string.IsNullOrEmpty(itemName) || tokens == null || tokens.Length == 0) return false;
            var parts = TokenizeItemName(itemName);
            foreach (var token in tokens)
            {
                if (string.IsNullOrEmpty(token)) continue;
                foreach (var part in parts)
                    if (part.Equals(token, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static List<string> TokenizeItemName(string itemName)
        {
            var parts = new List<string>();
            if (string.IsNullOrEmpty(itemName)) return parts;
            string raw = itemName.Trim();
            if (raw.StartsWith("$item_", StringComparison.OrdinalIgnoreCase)) raw = raw.Substring(6);
            else if (raw.StartsWith("$", StringComparison.Ordinal)) raw = raw.Substring(1);

            var buf = new System.Text.StringBuilder();
            void Flush()
            {
                if (buf.Length == 0) return;
                parts.Add(buf.ToString());
                buf.Length = 0;
            }
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (!char.IsLetterOrDigit(c))
                {
                    Flush();
                    continue;
                }
                if (buf.Length > 0 && char.IsUpper(c) && (char.IsLower(raw[i - 1]) || (i + 1 < raw.Length && char.IsLower(raw[i + 1]) && char.IsUpper(raw[i - 1]))))
                    Flush();
                buf.Append(c);
            }
            Flush();
            return parts;
        }

        private static bool LooksLikeWater(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (NameHas(itemName, "watermelon") || NameHas(itemName, "waterlily") || NameHas(itemName, "waterseed")) return false;
            if (ItemIs(itemName, "Water", "$item_water")) return true;
            if (ItemIs(itemName, "water_bucket", "$item_water_bucket")) return true;
            if (ItemIs(itemName, "WaterBucket", "$item_waterbucket")) return true;
            if (ItemIs(itemName, "Water_Bucket", "$item_water_bucket")) return true;
            if (NameHas(itemName, "water_bucket") || NameHas(itemName, "waterbucket") || NameHas(itemName, "water bucket")) return true;
            if (itemName.Equals("$item_water", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool LooksLikeMeadBase(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (itemName.StartsWith("MeadBase", StringComparison.OrdinalIgnoreCase)) return true;
            return NameHas(itemName, "meadbase") || NameHas(itemName, "mead base");
        }

        private static bool LooksLikeMead(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            if (itemName.StartsWith("Meadow", StringComparison.OrdinalIgnoreCase) || HasNameToken(itemName, "meadow")) return false;
            if (HasNameToken(itemName, "mead", "meadbase")) return true;
            return false;
        }

        private static void DestroyNamedChild(Transform parent, string name)
        {
            if (parent == null) return;
            var old = parent.Find(name);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        /// <summary>Keep feather plumes sitting on top of the pale bed and near the rim, never buried under it.</summary>
        private static void SeatFeathersAboveBed(GameObject fill, Matrix4x4 invRoot, Vector3 center, float bedR, float domeH, float bedEdgeY, float rimY)
        {
            foreach (Transform child in fill.transform)
            {
                if (child == null || child.name != "sb_item_visual") continue;
                if (!TryMeasureItemMesh(child.gameObject, invRoot, out var m)) continue;
                float x = m.Bounds.center.x - center.x;
                float z = m.Bounds.center.z - center.z;
                float q = Mathf.Clamp01((x * x + z * z) / Mathf.Max(bedR * bedR, 0.0001f));
                float surface = bedEdgeY + domeH * (1f - q) + RiceBump(x, z, bedR, domeH);
                float dy = 0f;
                if (m.MinY < surface - 0.004f) dy = (surface - 0.002f) - m.MinY;
                if (m.MaxY + dy < rimY + 0.012f) dy += (rimY + 0.012f) - (m.MaxY + dy);
                if (Mathf.Abs(dy) > 0.001f)
                    child.localPosition += new Vector3(0f, dy, 0f);
            }
        }

        /// <summary>Drop any berry that still floats above the bumpy bed so it nestles into the surface.</summary>
        private static void NestleBerriesIntoBed(GameObject fill, Matrix4x4 invRoot, Vector3 center, float bedR, float domeH, float bedEdgeY)
        {
            foreach (Transform child in fill.transform)
            {
                if (child == null || child.name != "sb_item_visual") continue;
                if (!TryMeasureItemMesh(child.gameObject, invRoot, out var m)) continue;
                float x = m.Bounds.center.x - center.x;
                float z = m.Bounds.center.z - center.z;
                float q = Mathf.Clamp01((x * x + z * z) / Mathf.Max(bedR * bedR, 0.0001f));
                float surface = bedEdgeY + domeH * (1f - q) + RiceBump(x, z, bedR, domeH);
                float height = Mathf.Max(0.008f, m.MaxY - m.MinY);
                float nestle = Mathf.Clamp(height * 0.42f, 0.006f, 0.028f);
                float targetMin = surface - nestle;
                if (m.MinY > targetMin + 0.002f)
                    child.localPosition += new Vector3(0f, targetMin - m.MinY, 0f);
            }
        }

        private static Material FillBedMaterial(GameObject fill, string itemName)
        {
            string key = string.IsNullOrEmpty(itemName) ? "item" : itemName;
            if (FillBedMats.TryGetValue(key, out var cached) && cached != null) return cached;

            Material src = FindFillBedShaderSource(fill);
            Texture2D tex = FillBedTexture(fill, itemName);
            // Beds are opaque discs. Never clone a cutout, emissive or vegetation item shader
            // onto them: Feathers Standard _ALPHATEST_ON and Custom/Vegetation would punch or
            // fade the speckled graphic, and a Custom/Piece cutout swap is not needed here.
            Shader bedShader = Shader.Find("Custom/Piece") ?? Shader.Find("Standard") ?? Shader.Find("Diffuse");
            Material m = bedShader != null ? new Material(bedShader)
                : (src != null ? new Material(src) : new Material(Shader.Find("Diffuse")));
            m.name = "sb_fill_bed_" + key;
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
            m.SetOverrideTag("RenderType", "Opaque");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0f);
            m.renderQueue = (int)RenderQueue.Geometry;

            foreach (var prop in new[] { "_MainTex", "_DiffuseTex", "_BaseMap" })
                if (m.HasProperty(prop)) m.SetTexture(prop, tex != null ? (Texture)tex : Texture2D.whiteTexture);
            // Rice lights cleanly with a white MainTex and a bright _Color. Put the speckled
            // palette in the texture and keep _Color white so the bed is not crushed.
            Color lit = Color.white;
            if (m.HasProperty("_Color")) m.SetColor("_Color", lit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", lit);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", Color.black);
            m.DisableKeyword("_EMISSION");
            foreach (var bump in new[] { "_BumpMap", "_NormalMap", "_BumpTex" })
                if (m.HasProperty(bump)) m.SetTexture(bump, null);
            m.DisableKeyword("_NORMALMAP");
            if (m.HasProperty("_MetallicGlossMap")) m.SetTexture("_MetallicGlossMap", null);
            m.DisableKeyword("_METALLICGLOSSMAP");
            bool metal = IsNailItem(itemName) || NameHas(itemName, "bronze") || NameHas(itemName, "iron")
                || NameHas(itemName, "copper") || NameHas(itemName, "silver") || NameHas(itemName, "blackmetal");
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal ? 0.22f : 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", metal ? 0.28f : 0.18f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", metal ? 0.28f : 0.18f);
            DisableWindAndFade(m);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex != null ? (Texture)tex : Texture2D.whiteTexture);
            if (m.HasProperty("_Color")) m.SetColor("_Color", lit);
            FillBedMats[key] = m;
            return m;
        }

        private static Material FindFillBedShaderSource(GameObject fill)
        {
            Material src = FirstMeshMaterial(fill, skipBeds: true);
            if (src != null && src.shader != null) return src;
            try
            {
                var rice = Plugin.FindItemPrefab("rice");
                src = FirstMeshMaterial(rice, skipBeds: false);
                if (src != null && src.shader != null) return src;
            }
            catch (Exception) { }
            return src;
        }

        private static Material FirstMeshMaterial(GameObject go, bool skipBeds)
        {
            if (go == null) return null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (skipBeds && IsFillBedRenderer(r.transform, go.transform)) continue;
                if ((r is MeshRenderer || r is SkinnedMeshRenderer) && r.sharedMaterial != null)
                    return r.sharedMaterial;
            }
            return null;
        }

        private static Texture2D FillBedTexture(GameObject fill, string itemName)
        {
            string key = string.IsNullOrEmpty(itemName) ? "item" : itemName;
            if (FillBedTextures.TryGetValue(key, out var cached) && cached != null) return cached;
            const int size = 256;
            Color[] tones = SampleFillBedTones(fill, itemName);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "sb_fill_bed_tex_" + key;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 2;
            var pixels = new Color[size * size];
            PaintFillBedTexture(pixels, size, tones, itemName);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            FillBedTextures[key] = tex;
            return tex;
        }

        /// <summary>
        /// Deep crevice, shaded base, midtone body, soft highlight.
        /// Palette comes from the 1 or 2 most dominant visible item colours so the speckled
        /// bed stays in-family: two-colour items keep both hues, single-colour items pair the
        /// main colour with a much darker shadow of itself.
        /// </summary>
        private static Color[] SampleFillBedTones(GameObject fill, string itemName)
        {
            var samples = new List<Color>();
            CollectIconSamples(itemName, samples);
            CollectFillTextureSamples(fill, samples);
            Color primary = FillBedFallback(itemName);
            Color secondary = ScaleRgb(primary, 0.28f);
            bool twoTone = false;
            if (samples.Count > 0)
                twoTone = TryDominantBedColors(samples, out primary, out secondary);
            if (IsFeatherItem(itemName))
            {
                primary = LiftFeatherTone(primary.a > 0f ? primary : FillBedFallback(itemName), 0.72f);
                secondary = LiftFeatherTone(new Color(0.58f, 0.54f, 0.48f, 1f), 0.46f);
                twoTone = true;
            }

            // Shade the bed down so the real 3D items on top stay readable.
            Color body = ScaleRgb(primary, 0.70f);
            Color accent = twoTone ? ScaleRgb(secondary, 0.74f) : ScaleRgb(primary, 0.46f);
            Color shaded = twoTone ? ScaleRgb(Color.Lerp(primary, secondary, 0.35f), 0.42f) : ScaleRgb(primary, 0.32f);
            Color crevice = ScaleRgb(primary, 0.18f);
            if (IsFeatherItem(itemName))
            {
                body = LiftFeatherTone(ScaleRgb(primary, 0.92f), 0.70f);
                accent = LiftFeatherTone(primary, 0.78f);
                shaded = LiftFeatherTone(secondary, 0.48f);
                crevice = LiftFeatherTone(ScaleRgb(secondary, 0.88f), 0.42f);
            }
            body.a = shaded.a = crevice.a = accent.a = 1f;
            return new[] { crevice, shaded, body, accent };
        }

        /// <summary>
        /// Quantize visible samples and return the top one or two colour clusters.
        /// Near-black outlines and transparent pixels are already excluded by the collectors.
        /// </summary>
        private static bool TryDominantBedColors(List<Color> samples, out Color primary, out Color secondary)
        {
            primary = Color.gray;
            secondary = Color.gray;
            if (samples == null || samples.Count == 0) return false;

            var counts = new Dictionary<int, int>();
            var sums = new Dictionary<int, Color>();
            foreach (var c in samples)
            {
                int rq = Mathf.Clamp(Mathf.FloorToInt(c.r * 5f), 0, 4);
                int gq = Mathf.Clamp(Mathf.FloorToInt(c.g * 5f), 0, 4);
                int bq = Mathf.Clamp(Mathf.FloorToInt(c.b * 5f), 0, 4);
                int key = (rq << 8) | (gq << 4) | bq;
                counts[key] = counts.TryGetValue(key, out var n) ? n + 1 : 1;
                sums[key] = sums.TryGetValue(key, out var s) ? s + c : c;
            }

            int bestKey = -1, secondKey = -1, bestN = 0, secondN = 0;
            foreach (var kv in counts)
            {
                if (kv.Value > bestN) { secondN = bestN; secondKey = bestKey; bestN = kv.Value; bestKey = kv.Key; }
                else if (kv.Value > secondN) { secondN = kv.Value; secondKey = kv.Key; }
            }
            if (bestKey < 0) return false;
            primary = sums[bestKey] / Mathf.Max(1, bestN);
            primary.a = 1f;
            if (secondKey < 0)
            {
                secondary = ScaleRgb(primary, 0.28f);
                return false;
            }
            secondary = sums[secondKey] / Mathf.Max(1, secondN);
            secondary.a = 1f;
            float dist = ColorDistance(primary, secondary);
            bool distinct = dist >= 0.22f && secondN >= Mathf.Max(3, Mathf.RoundToInt(bestN * 0.18f));
            if (!distinct)
            {
                secondary = ScaleRgb(primary, 0.28f);
                return false;
            }
            return true;
        }

        private static float ColorDistance(Color a, Color b)
        {
            float dr = a.r - b.r, dg = a.g - b.g, db = a.b - b.b;
            return Mathf.Sqrt(dr * dr + dg * dg + db * db);
        }

        private static void CollectIconSamples(string itemName, List<Color> samples)
        {
            try
            {
                var prefab = Plugin.FindItemPrefab(itemName);
                var drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                Sprite icon = null;
                var icons = drop?.m_itemData?.m_shared?.m_icons;
                if (icons != null && icons.Length > 0) icon = icons[0];
                if (icon == null || icon.texture == null) return;
                Texture2D readable = MakeReadableTexture(icon.texture);
                if (readable == null) return;
                Rect tr = icon.textureRect;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(tr.x), 0, readable.width - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt(tr.y), 0, readable.height - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt(tr.xMax), x0 + 1, readable.width);
                int y1 = Mathf.Clamp(Mathf.CeilToInt(tr.yMax), y0 + 1, readable.height);
                int stepX = Mathf.Max(1, (x1 - x0) / 12);
                int stepY = Mathf.Max(1, (y1 - y0) / 12);
                for (int y = y0; y < y1; y += stepY)
                    for (int x = x0; x < x1; x += stepX)
                    {
                        Color c = readable.GetPixel(x, y);
                        if (c.a < 0.35f) continue;
                        if (Luma(c) < 0.04f) continue;
                        samples.Add(c);
                    }
                if (readable != icon.texture) UnityEngine.Object.DestroyImmediate(readable);
            }
            catch (Exception) { }
        }

        private static void CollectFillTextureSamples(GameObject fill, List<Color> samples)
        {
            if (fill == null) return;
            try
            {
                foreach (var r in fill.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || IsFillBedRenderer(r.transform, fill.transform)) continue;
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    var mat = r.sharedMaterial;
                    if (mat == null) continue;
                    if (mat.HasProperty("_Color"))
                    {
                        Color tint = mat.GetColor("_Color");
                        if (Luma(tint) > 0.08f && Luma(tint) < 0.98f) samples.Add(tint);
                    }
                    Texture tex = null;
                    foreach (var prop in new[] { "_MainTex", "_DiffuseTex", "_BaseMap" })
                        if (mat.HasProperty(prop) && mat.GetTexture(prop) != null) { tex = mat.GetTexture(prop); break; }
                    Texture2D readable = MakeReadableTexture(tex);
                    if (readable == null) continue;
                    int stepX = Mathf.Max(1, readable.width / 12), stepY = Mathf.Max(1, readable.height / 12);
                    for (int y = 0; y < readable.height; y += stepY)
                        for (int x = 0; x < readable.width; x += stepX)
                        {
                            Color c = readable.GetPixel(x, y);
                            if (c.a < 0.25f || Luma(c) < 0.04f) continue;
                            samples.Add(c);
                        }
                    if (readable != tex) UnityEngine.Object.DestroyImmediate(readable);
                    if (samples.Count > 160) break;
                }
            }
            catch (Exception) { }
        }

        private static Texture2D MakeReadableTexture(Texture tex)
        {
            if (tex == null) return null;
            if (tex is Texture2D t2d && t2d.isReadable) return t2d;
            try
            {
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
                int w = Mathf.Clamp(tex.width, 4, 256);
                int h = Mathf.Clamp(tex.height, 4, 256);
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                copy.Apply(false, false);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                return copy;
            }
            catch (Exception) { return tex as Texture2D; }
        }

        private enum SpeckleKind { Berry, Pebble, Metal, Bone, Organic }

        private static SpeckleKind SpeckleKindOf(string itemName)
        {
            if (IsBerryItem(itemName) || NameHas(itemName, "berry")) return SpeckleKind.Berry;
            if (IsNailItem(itemName) || NameHas(itemName, "bronze") || NameHas(itemName, "iron")
                || NameHas(itemName, "copper") || NameHas(itemName, "silver") || NameHas(itemName, "flametal")
                || NameHas(itemName, "blackmetal")) return SpeckleKind.Metal;
            if (IsFeatherItem(itemName)) return SpeckleKind.Organic;
            if (NameHas(itemName, "bone") || ItemIs(itemName, "BoneFragments", "$item_bonefragments")) return SpeckleKind.Bone;
            if (IsFlintItem(itemName) || IsBlackMarbleItem(itemName) || IsLumpItem(itemName) || NameHas(itemName, "stone") || NameHas(itemName, "ore"))
                return SpeckleKind.Pebble;
            return SpeckleKind.Organic;
        }

        private static void PaintFillBedTexture(Color[] pixels, int size, Color[] tones, string itemName)
        {
            Color crevice = tones[0], shaded = tones[1], body = tones[2], highlight = tones[3];
            int seed = (itemName ?? "item").GetHashCode();
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float n = Hash01(x + y * size, seed);
                    Color c = Color.Lerp(shaded, body, 0.35f + n * 0.40f);
                    pixels[y * size + x] = c;
                }

            SpeckleKind kind = SpeckleKindOf(itemName);
            int count = kind == SpeckleKind.Berry ? 420 : (kind == SpeckleKind.Metal ? 280 : 220);
            float minR = kind == SpeckleKind.Berry ? 2.2f : (kind == SpeckleKind.Metal ? 2.6f : 4.0f);
            float maxR = kind == SpeckleKind.Berry ? 5.4f : (kind == SpeckleKind.Metal ? 7.5f : 11.5f);
            for (int i = 0; i < count; i++)
            {
                float cx = Hash01(i, seed + 11) * size;
                float cy = Hash01(i, seed + 19) * size;
                float rx = minR + Hash01(i, seed + 23) * (maxR - minR);
                float ry = rx * (kind == SpeckleKind.Metal || kind == SpeckleKind.Bone
                    ? 0.28f + Hash01(i, seed + 29) * 0.35f
                    : 0.62f + Hash01(i, seed + 29) * 0.50f);
                float yaw = Hash01(i, seed + 31) * Mathf.PI;
                float ca = Mathf.Cos(yaw), sa = Mathf.Sin(yaw);
                int pad = Mathf.CeilToInt(Mathf.Max(rx, ry) + 2f);
                int x0 = Mathf.FloorToInt(cx) - pad, x1 = Mathf.CeilToInt(cx) + pad;
                int y0 = Mathf.FloorToInt(cy) - pad, y1 = Mathf.CeilToInt(cy) + pad;
                Color speckle = Color.Lerp(body, highlight, Hash01(i, seed + 37) * 0.70f);
                if (kind == SpeckleKind.Metal)
                    speckle = Color.Lerp(speckle, new Color(0.42f, 0.44f, 0.48f, 1f), 0.18f);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int px = (x % size + size) % size;
                        int py = (y % size + size) % size;
                        float dx = x - cx, dy = y - cy;
                        float lx = dx * ca + dy * sa;
                        float ly = -dx * sa + dy * ca;
                        float e = (lx * lx) / Mathf.Max(rx * rx, 0.01f) + (ly * ly) / Mathf.Max(ry * ry, 0.01f);
                        if (e > 1.15f) continue;
                        float radial = Mathf.Clamp01(1f - e);
                        float shade = 0.55f + 0.45f * radial;
                        Color lit = ScaleRgb(speckle, shade);
                        int idx = py * size + px;
                        pixels[idx] = Color.Lerp(pixels[idx], lit, 0.55f + 0.35f * radial);
                    }
            }

            // Dark AO crevices between packed pieces.
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int idx = y * size + x;
                    float n = Hash01(x * 3 + y * 7, seed + 41);
                    float pit = Hash01(x * 13 + y * 5, seed + 43);
                    if (pit > 0.78f) pixels[idx] = Color.Lerp(pixels[idx], crevice, 0.35f + n * 0.25f);
                    else pixels[idx] = Color.Lerp(pixels[idx], shaded, 0.08f);
                    pixels[idx].a = 1f;
                }
        }

        private static Color FillBedFallback(string itemName)
        {
            if (IsBerryItem(itemName)) return BerryPalette(itemName);
            if (IsFlintItem(itemName)) return new Color(0.46f, 0.50f, 0.56f, 1f);
            if (ItemIs(itemName, "BronzeNails", "$item_bronzenails") || NameHas(itemName, "bronze")) return new Color(0.34f, 0.20f, 0.10f, 1f);
            if (ItemIs(itemName, "IronNails", "$item_ironnails") || NameHas(itemName, "ironnail")) return new Color(0.26f, 0.28f, 0.32f, 1f);
            if (IsNailItem(itemName)) return new Color(0.28f, 0.29f, 0.32f, 1f);
            if (IsFeatherItem(itemName)) return new Color(0.84f, 0.82f, 0.76f, 1f);
            if (IsTurnipItem(itemName)) return new Color(0.58f, 0.46f, 0.40f, 1f);
            if (IsUprightPlant(itemName)) return new Color(0.34f, 0.36f, 0.22f, 1f);
            if (IsBlackMarbleItem(itemName)) return new Color(0.20f, 0.20f, 0.22f, 1f);
            if (NameHas(itemName, "bone")) return new Color(0.78f, 0.74f, 0.64f, 1f);
            if (ItemIs(itemName, "Resin", "$item_resin") || NameHas(itemName, "resin")) return new Color(0.78f, 0.52f, 0.16f, 1f);
            if (ItemIs(itemName, "Honey", "$item_honey") || NameHas(itemName, "honey")) return new Color(0.86f, 0.64f, 0.18f, 1f);
            if (ItemIs(itemName, "Carrot", "$item_carrot") || NameHas(itemName, "carrot")) return new Color(0.86f, 0.42f, 0.12f, 1f);
            if (ItemIs(itemName, "Onion", "$item_onion")) return new Color(0.78f, 0.70f, 0.42f, 1f);
            if (NameHas(itemName, "tomato")) return new Color(0.74f, 0.16f, 0.12f, 1f);
            if (NameHas(itemName, "pumpkin")) return new Color(0.86f, 0.46f, 0.10f, 1f);
            if (ItemIs(itemName, "GreydwarfEye", "$item_greydwarfeye") || NameHas(itemName, "greydwarfeye")) return new Color(0.16f, 0.22f, 0.38f, 1f);
            if (ItemIs(itemName, "Thistle", "$item_thistle") || NameHas(itemName, "thistle")) return new Color(0.18f, 0.22f, 0.16f, 1f);
            if (NameHas(itemName, "coal")) return new Color(0.22f, 0.22f, 0.24f, 1f);
            if (NameHas(itemName, "stone") && !IsBlackMarbleItem(itemName)) return new Color(0.50f, 0.50f, 0.48f, 1f);
            return new Color(0.58f, 0.50f, 0.40f, 1f);
        }

        private static Color BerryPalette(string itemName)
        {
            if (ItemIs(itemName, "Raspberry", "$item_raspberries") || NameHas(itemName, "raspberr")) return new Color(0.74f, 0.12f, 0.18f, 1f);
            if (ItemIs(itemName, "Blueberries", "$item_blueberries") || NameHas(itemName, "blueberr")) return new Color(0.20f, 0.24f, 0.58f, 1f);
            if (ItemIs(itemName, "Cloudberry", "$item_cloudberries") || NameHas(itemName, "cloudberr")) return new Color(0.93f, 0.64f, 0.18f, 1f);
            if (ItemIs(itemName, "Lingonberry", "$item_lingonberry") || NameHas(itemName, "lingonberr")) return new Color(0.70f, 0.10f, 0.14f, 1f);
            if (ItemIs(itemName, "Vineberry", "$item_vineberry") || NameHas(itemName, "vineberr")) return new Color(0.50f, 0.16f, 0.52f, 1f);
            if (IsPukeberryItem(itemName)) return new Color(0.46f, 0.24f, 0.58f, 1f);
            return new Color(0.62f, 0.16f, 0.20f, 1f);
        }

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        private static Color ScaleRgb(Color c, float s) =>
            new Color(Mathf.Clamp01(c.r * s), Mathf.Clamp01(c.g * s), Mathf.Clamp01(c.b * s), 1f);

        // ---------------------------------------------------------------- rice

        // ---------------------------------------------------------------- rice

        private static Material _riceBedMat, _riceGrainMat;

        /// <summary>
        /// Oats are tiny grains. The 0.50 shrink floor left pebble-sized drops hovering over the bed,
        /// so oats use a rice-style mound: a pale oat bed with dense tiny grains nestled into the surface.
        /// Grain size is about 13% of the previous 0.50-scale oat fill.
        /// </summary>
        public static void AddOatFill(GameObject barrel, GameObject oatPrefab, float scaleMul, bool openTop)
        {
            if (barrel == null || barrel.transform.Find(HolderName) != null) return;
            if (!TryGetWorldBounds(barrel, out var worldBounds))
            {
                Plugin.Log.LogWarning("No renderers on barrel; skipping oat visuals.");
                return;
            }
            var invRoot = barrel.transform.worldToLocalMatrix;
            Bounds lb = TransformBounds(worldBounds, invRoot);
            Vector3 center = lb.center;
            float halfWidth = Mathf.Max(lb.extents.x, lb.extents.z);
            float rimRadius = halfWidth * (openTop ? 0.71f : 0.80f);
            float rimY = lb.max.y;
            if (UniformBarrel.IsUniform(barrel))
            {
                center = new Vector3(0f, center.y, 0f);
                rimY = UniformBarrel.Height;
                rimRadius = UniformBarrel.InnerRadius;
            }
            float mul = Mathf.Clamp(scaleMul, 0.2f, 3f);

            var holder = new GameObject(HolderName);
            holder.transform.SetParent(barrel.transform, false);
            holder.layer = barrel.layer;

            float bedR = rimRadius * 0.99f;
            float domeH = 0.14f * rimRadius * 2f * Mathf.Min(mul, 1.5f);
            float bedEdgeY = openTop ? rimY - 0.048f * rimRadius : rimY + 0.01f;
            var bed = new GameObject("sb_oat_bed");
            bed.transform.SetParent(holder.transform, false);
            bed.layer = barrel.layer;
            bed.AddComponent<MeshFilter>().sharedMesh = MakeDome(bedR, domeH, bedR * 1.2f, true);
            bed.AddComponent<MeshRenderer>().sharedMaterial = FillBedMaterial(holder, "Oat");
            bed.transform.localPosition = new Vector3(center.x, bedEdgeY, center.z);

            float previousLen = MeasureOatGrainLength(oatPrefab, holder.transform);
            // Previous fill sat on the 0.50 floor. Derek asked for 10-15% of that size.
            float grainLen = Mathf.Clamp(previousLen * 0.50f * 0.13f, 0.009f, 0.016f) * mul;
            float grainWid = grainLen * 0.42f;
            float grainH = grainWid * 0.78f;
            var grainMesh = MakeGrain(grainLen, grainWid);
            var gv = grainMesh.vertices;
            var gn = grainMesh.normals;
            var gt = grainMesh.triangles;
            Material grainMat = OatGrainMaterial(oatPrefab);

            const int layers = 3;
            var rng = new System.Random(2048);
            float spacing = grainLen * 0.58f;
            float rowStep = spacing * 0.8660254f;
            float maxCentre = bedR - grainLen * 0.28f;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            int placed = 0;
            for (int layer = 0; layer < layers; layer++)
            {
                float ox = (layer % 2) * spacing * 0.5f + (layer >= 2 ? spacing * 0.25f : 0f);
                float oz = layer >= 2 ? rowStep * 0.5f : 0f;
                float layerYaw = layer * 19f;
                int rows = Mathf.CeilToInt(bedR / rowStep) + 1;
                int cols = Mathf.CeilToInt(bedR / spacing) + 1;
                for (int j = -rows; j <= rows; j++)
                {
                    for (int i = -cols; i <= cols; i++)
                    {
                        float x = i * spacing + ((j & 1) != 0 ? spacing * 0.5f : 0f) + ox - spacing * 0.25f;
                        float z = j * rowStep + oz - rowStep * 0.25f;
                        x += ((float)rng.NextDouble() - 0.5f) * spacing * 0.42f;
                        z += ((float)rng.NextDouble() - 0.5f) * spacing * 0.42f;
                        float d = Mathf.Sqrt(x * x + z * z);
                        if (d > maxCentre) continue;

                        float q = Mathf.Clamp01((x * x + z * z) / (bedR * bedR));
                        float bump = RiceBump(x, z, bedR, domeH);
                        float surface = bedEdgeY + domeH * (1f - q) + bump;
                        // Centre the grain on the bed so the lower half nestles in with no air gap.
                        float y = surface + grainH * (0.02f + 0.38f * layer);
                        Vector3 n = new Vector3(x / (bedR * bedR) * domeH * 2f, 1f, z / (bedR * bedR) * domeH * 2f).normalized;
                        float yaw = layerYaw + (float)rng.NextDouble() * 360f;
                        float tilt = ((float)rng.NextDouble() - 0.5f) * 18f;
                        Quaternion rot = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(tilt, yaw, tilt * 0.4f);
                        float sc = 0.90f + (float)rng.NextDouble() * 0.20f;
                        Vector3 pos = new Vector3(x, y, z);

                        int baseIdx = verts.Count;
                        for (int k = 0; k < gv.Length; k++)
                        {
                            verts.Add(pos + rot * (gv[k] * sc));
                            norms.Add(rot * gn[k]);
                        }
                        for (int k = 0; k < gt.Length; k++) tris.Add(baseIdx + gt[k]);
                        placed++;
                    }
                }
            }
            var combined = new Mesh { name = "sb_oat_grains" };
            if (verts.Count > 65000) combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.SetVertices(verts);
            combined.SetNormals(norms);
            combined.SetTriangles(tris, 0);
            combined.RecalculateBounds();
            var grainsGo = new GameObject("sb_oat_grains");
            grainsGo.transform.SetParent(holder.transform, false);
            grainsGo.layer = barrel.layer;
            grainsGo.transform.localPosition = new Vector3(center.x, 0f, center.z);
            grainsGo.AddComponent<MeshFilter>().sharedMesh = combined;
            grainsGo.AddComponent<MeshRenderer>().sharedMaterial = grainMat;

            Plugin.Log.LogInfo($"SupplyBarrels: {barrel.name} fill: oat bed (radius {bedR:0.###}, dome {domeH:0.###}) with {placed} grains, grain length {grainLen:0.###}.");
        }

        private static float MeasureOatGrainLength(GameObject oatPrefab, Transform parent)
        {
            GameObject sample = null;
            var parts = new List<GameObject>();
            try
            {
                sample = MakeVisual(oatPrefab, parent);
                if (sample == null || !TryGetWorldBounds(sample, out var wb)) return 0.090f;
                Bounds lb = TransformBounds(wb, parent.worldToLocalMatrix);
                float whole = Mathf.Max(lb.size.x, Mathf.Max(lb.size.y, lb.size.z));
                try
                {
                    parts = SplitPile(sample, "Oat", lb, out _);
                }
                catch (Exception) { parts = new List<GameObject>(); }
                if (parts.Count >= 2)
                {
                    var sizes = new List<float>();
                    foreach (var p in parts)
                    {
                        if (p != null && TryGetWorldBounds(p, out var pb))
                        {
                            Bounds pl = TransformBounds(pb, parent.worldToLocalMatrix);
                            sizes.Add(Mathf.Max(pl.size.x, Mathf.Max(pl.size.y, pl.size.z)));
                        }
                    }
                    if (sizes.Count > 0)
                    {
                        sizes.Sort();
                        return sizes[sizes.Count / 2];
                    }
                }
                if (whole > 0.004f) return whole;
            }
            catch (Exception) { }
            finally
            {
                if (sample != null) UnityEngine.Object.DestroyImmediate(sample);
                foreach (var p in parts) if (p != null) UnityEngine.Object.DestroyImmediate(p);
            }
            return 0.090f;
        }

        private static Material _oatGrainMat;

        private static Material OatGrainMaterial(GameObject oatPrefab)
        {
            if (_oatGrainMat != null) return _oatGrainMat;
            Material src = null;
            try
            {
                if (oatPrefab != null)
                    foreach (var r in oatPrefab.GetComponentsInChildren<MeshRenderer>(true))
                        if (r != null && r.sharedMaterial != null) { src = r.sharedMaterial; break; }
            }
            catch (Exception) { }
            Material m = MaterialUtil.NewPieceMaterial(src, "sb_oat_grain");
            Texture main = src != null ? FirstMaterialTexture(src, "_MainTex", "_DiffuseTex", "_BaseMap") : null;
            if (main != null) MaterialUtil.SetIf2D(m, "_MainTex", main);
            MaterialUtil.FinishOpaque(m);
            Color tint = new Color(0.88f, 0.82f, 0.64f, 1f);
            var samples = new List<Color>();
            CollectIconSamples("Oat", samples);
            if (samples.Count == 0) CollectIconSamples("Oats", samples);
            if (samples.Count > 0)
            {
                Color sum = Color.black;
                foreach (var c in samples) sum += c;
                tint = sum / samples.Count;
                tint.a = 1f;
                tint = LiftFeatherTone(tint, 0.62f);
            }
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.22f);
            _oatGrainMat = m;
            return m;
        }

        /// <summary>
        /// Rice Barrel fill: plain white rice instead of Valharvest's rice plant mesh. A warm-white grain bed
        /// (flattened dome with subtle poured-grain bumpiness) fills the open top just under the rim, covered by
        /// 4 dense, overlapping layers of small elongated white grains (jittered hex grids, each layer offset)
        /// that reach the inner barrel rim. All grains are combined into one mesh. The grain material is borrowed
        /// from the rice item when possible so the lighting matches the game.
        /// </summary>
        public static void AddRiceFill(GameObject barrel, GameObject ricePrefab, float scaleMul, bool openTop)
        {
            if (barrel.transform.Find(HolderName) != null) return;
            if (!TryGetWorldBounds(barrel, out var worldBounds))
            {
                Plugin.Log.LogWarning("No renderers on barrel; skipping rice visuals.");
                return;
            }
            var invRoot = barrel.transform.worldToLocalMatrix;
            Bounds lb = TransformBounds(worldBounds, invRoot);
            Vector3 center = lb.center;
            float halfWidth = Mathf.Max(lb.extents.x, lb.extents.z);
            float rimRadius = halfWidth * (openTop ? 0.71f : 0.80f);
            float rimY = lb.max.y;
            if (UniformBarrel.IsUniform(barrel))
            {
                center = new Vector3(0f, center.y, 0f);
                rimY = UniformBarrel.Height;
                rimRadius = UniformBarrel.InnerRadius;
            }
            float mul = Mathf.Clamp(scaleMul, 0.2f, 3f);

            var holder = new GameObject(HolderName);
            holder.transform.SetParent(barrel.transform, false);
            holder.layer = barrel.layer;

            EnsureRiceMaterials(barrel, ricePrefab);

            // Grain bed: a dome whose rim meets the barrel's inner wall just below the rim.
            float bedR = rimRadius * 0.99f;
            float domeH = 0.16f * rimRadius * 2f * Mathf.Min(mul, 1.5f);
            float bedEdgeY = openTop ? rimY - 0.05f * rimRadius : rimY + 0.01f;
            var bed = new GameObject("sb_rice_bed");
            bed.transform.SetParent(holder.transform, false);
            bed.layer = barrel.layer;
            bed.AddComponent<MeshFilter>().sharedMesh = MakeDome(bedR, domeH, bedR * 1.2f, true);
            bed.AddComponent<MeshRenderer>().sharedMaterial = _riceBedMat;
            bed.transform.localPosition = new Vector3(center.x, bedEdgeY, center.z);

            // 4 layers of grains on the dome, lying along the surface.
            const int layers = 4;
            float grainLen = 0.075f * rimRadius * 2f * mul;
            float grainWid = grainLen * 0.34f;
            float grainH = grainWid * 0.76f;
            var grainMesh = MakeGrain(grainLen, grainWid);
            var gv = grainMesh.vertices;
            var gn = grainMesh.normals;
            var gt = grainMesh.triangles;

            var rng = new System.Random(1234);
            float spacing = grainLen * 0.62f;          // closer than a grain length: neighbours overlap
            float rowStep = spacing * 0.8660254f;
            float maxCentre = bedR - grainLen * 0.30f;  // grain ends reach the inner rim
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            int placed = 0;
            for (int layer = 0; layer < layers; layer++)
            {
                // each layer shifted by a fraction of the spacing so gaps of the layer below are covered
                float ox = (layer % 2) * spacing * 0.5f + (layer >= 2 ? spacing * 0.25f : 0f);
                float oz = (layer >= 2 ? rowStep * 0.5f : 0f) + (layer == 3 ? rowStep * 0.25f : 0f);
                float layerYaw = layer * 23f;
                int rows = Mathf.CeilToInt(bedR / rowStep) + 1;
                int cols = Mathf.CeilToInt(bedR / spacing) + 1;
                for (int j = -rows; j <= rows; j++)
                {
                    for (int i = -cols; i <= cols; i++)
                    {
                        float x = i * spacing + ((j & 1) != 0 ? spacing * 0.5f : 0f) + ox - spacing * 0.25f;
                        float z = j * rowStep + oz - rowStep * 0.25f;
                        x += ((float)rng.NextDouble() - 0.5f) * spacing * 0.45f;
                        z += ((float)rng.NextDouble() - 0.5f) * spacing * 0.45f;
                        float d = Mathf.Sqrt(x * x + z * z);
                        if (d > maxCentre) continue;

                        float q = Mathf.Clamp01((x * x + z * z) / (bedR * bedR));
                        // lower layers sink slightly into the bed; each next layer sits about half a grain higher
                        float bump = RiceBump(x, z, bedR, domeH);
                        float y = bedEdgeY + domeH * (1f - q) + bump + grainH * (0.05f + 0.45f * layer);
                        Vector3 n = new Vector3(x / (bedR * bedR) * domeH * 2f, 1f, z / (bedR * bedR) * domeH * 2f).normalized;
                        float yaw = layerYaw + (float)rng.NextDouble() * 360f;
                        float tilt = ((float)rng.NextDouble() - 0.5f) * 24f;
                        Quaternion rot = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(tilt, yaw, tilt * 0.5f);
                        float sc = 0.88f + (float)rng.NextDouble() * 0.24f;
                        Vector3 pos = new Vector3(x, y, z);

                        int baseIdx = verts.Count;
                        for (int k = 0; k < gv.Length; k++)
                        {
                            verts.Add(pos + rot * (gv[k] * sc));
                            norms.Add(rot * gn[k]);
                        }
                        for (int k = 0; k < gt.Length; k++) tris.Add(baseIdx + gt[k]);
                        placed++;
                    }
                }
            }
            var combined = new Mesh { name = "sb_rice_grains" };
            if (verts.Count > 65000) combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.SetVertices(verts);
            combined.SetNormals(norms);
            combined.SetTriangles(tris, 0);
            combined.RecalculateBounds();
            var grainsGo = new GameObject("sb_rice_grains");
            grainsGo.transform.SetParent(holder.transform, false);
            grainsGo.layer = barrel.layer;
            grainsGo.transform.localPosition = new Vector3(center.x, 0f, center.z);
            grainsGo.AddComponent<MeshFilter>().sharedMesh = combined;
            grainsGo.AddComponent<MeshRenderer>().sharedMaterial = _riceGrainMat;

            Plugin.Log.LogInfo($"SupplyBarrels: {barrel.name} fill: white rice bed (radius {bedR:0.###}, dome {domeH:0.###}) with {placed} grains in {layers} layers, grain length {grainLen:0.###}.");
        }

        private static void EnsureRiceMaterials(GameObject barrel, GameObject ricePrefab)
        {
            if (_riceBedMat != null && _riceGrainMat != null) return;
            Material src = null;
            // Prefer the rice item's own material (same shader family as other item drops).
            try
            {
                if (ricePrefab != null)
                    foreach (var r in ricePrefab.GetComponentsInChildren<Renderer>(true))
                        if (r != null && (r is MeshRenderer || r is SkinnedMeshRenderer) && r.sharedMaterial != null) { src = r.sharedMaterial; break; }
            }
            catch (Exception) { }
            if (src == null)
            {
                foreach (var r in barrel.GetComponentsInChildren<MeshRenderer>(true))
                    if (r != null && r.sharedMaterial != null) { src = r.sharedMaterial; break; }
            }
            Material Make(Color c, string name)
            {
                Material m;
                if (src != null) m = new Material(src);
                else m = new Material(Shader.Find("Standard"));
                m.name = name;
                foreach (var prop in new[] { "_MainTex", "_DiffuseTex", "_BaseMap" })
                    if (m.HasProperty(prop)) m.SetTexture(prop, Texture2D.whiteTexture);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", Color.black);
                m.DisableKeyword("_EMISSION");
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f);
                Material sanitized = SanitizeBarrelMaterial(m);
                if (sanitized != null) m = sanitized;
                foreach (var prop in new[] { "_MainTex", "_DiffuseTex", "_BaseMap" })
                    if (m.HasProperty(prop)) m.SetTexture(prop, Texture2D.whiteTexture);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f);
                return m;
            }
            _riceBedMat = Make(new Color(0.90f, 0.88f, 0.80f, 1f), "sb_rice_bed");
            _riceGrainMat = Make(new Color(0.97f, 0.96f, 0.92f, 1f), "sb_rice_grain");
            Plugin.Log.LogInfo($"SupplyBarrels: rice materials based on {(src != null ? src.name + " / " + (src.shader != null ? src.shader.name : "?") : "Standard")}.");
        }

        /// <summary>
        /// Deterministic rice-bed bump: gentle low-frequency mounds plus fine grain irregularity.
        /// Amplitude tapers to zero at the outer rim so the bed still meets the staves with no gap.
        /// </summary>
        private static float RiceBump(float x, float z, float r, float domeH)
        {
            float d = Mathf.Sqrt(x * x + z * z);
            float t = r > 0.0001f ? Mathf.Clamp01(d / r) : 0f;
            float edge = 1f - t;
            edge = edge * edge * (3f - 2f * edge);
            float ang = Mathf.Atan2(z, x);
            float mounds =
                0.110f * Mathf.Sin(ang * 3f + 0.65f) * Mathf.Sin(t * 4.4f + 0.30f) +
                0.070f * Mathf.Sin(ang * 5f - 1.15f) * Mathf.Cos(t * 6.3f + 0.80f) +
                0.045f * Mathf.Sin(x * 9.5f + z * 7.2f) * Mathf.Cos(t * 3.1f);
            float grain =
                0.028f * Mathf.Sin(x * 41f + z * 29f) * Mathf.Cos(z * 47f - x * 33f) +
                0.016f * Mathf.Sin(x * 73f - z * 61f);
            return domeH * (mounds + grain) * edge;
        }

        /// <summary>Dome of radius r and height h, with a skirt going down by 'skirt' so the bed has no open edge.</summary>
        private static Mesh MakeDome(float r, float h, float skirt, bool organic)
        {
            int seg = organic ? 36 : 28, rings = organic ? 10 : 6;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            float centreBump = organic ? RiceBump(0f, 0f, r, h) : 0f;
            v.Add(new Vector3(0f, h + centreBump, 0f));
            uv.Add(new Vector2(0.5f, 0.5f));
            for (int k = 1; k <= rings; k++)
            {
                float t = (float)k / rings;
                float rr = r * t;
                float y = h * (1f - t * t);
                for (int i = 0; i < seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    float x = Mathf.Cos(a) * rr, z = Mathf.Sin(a) * rr;
                    float bump = organic ? RiceBump(x, z, r, h) : 0f;
                    v.Add(new Vector3(x, y + bump, z));
                    uv.Add(DomeUv(x, z, r));
                }
            }
            for (int i = 0; i < seg; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % seg;
                tris.Add(0); tris.Add(b); tris.Add(a);
            }
            for (int k = 1; k < rings; k++)
            {
                int r0 = 1 + (k - 1) * seg, r1 = 1 + k * seg;
                for (int i = 0; i < seg; i++)
                {
                    int j = (i + 1) % seg;
                    tris.Add(r0 + i); tris.Add(r0 + j); tris.Add(r1 + i);
                    tris.Add(r0 + j); tris.Add(r1 + j); tris.Add(r1 + i);
                }
            }
            // Unity front faces wind clockwise: reverse so the outside of the dome faces out.
            for (int t = 0; t < tris.Count; t += 3) { int tmp = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = tmp; }

            int edge = 1 + (rings - 1) * seg;
            int skirtTriStart = tris.Count;
            int skirtStart = v.Count;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                v.Add(new Vector3(x, -skirt, z));
                uv.Add(DomeUv(x, z, r));
            }
            for (int i = 0; i < seg; i++)
            {
                int j = (i + 1) % seg;
                tris.Add(edge + i); tris.Add(edge + j); tris.Add(skirtStart + i);
                tris.Add(edge + j); tris.Add(skirtStart + j); tris.Add(skirtStart + i);
            }
            for (int t = skirtTriStart; t < tris.Count; t += 3) { int tmp = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = tmp; }
            var m = new Mesh { name = "sb_rice_dome" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            EnsureUpwardDomeNormals(m, 1 + rings * seg);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static Vector2 DomeUv(float x, float z, float r)
        {
            float s = r > 0.0001f ? 0.5f / r : 0.5f;
            return new Vector2(0.5f + x * s, 0.5f + z * s);
        }

        /// <summary>Rice's bed lights cleanly because the dome faces up. Flip winding if RecalculateNormals points down.</summary>
        private static void EnsureUpwardDomeNormals(Mesh mesh, int topVertCount)
        {
            if (mesh == null) return;
            var norms = mesh.normals;
            if (norms == null || norms.Length == 0) return;
            int n = Mathf.Min(topVertCount, norms.Length);
            float y = 0f;
            for (int i = 0; i < n; i++) y += norms[i].y;
            if (y >= 0f) return;
            var tris = mesh.triangles;
            for (int t = 0; t < tris.Length; t += 3)
            {
                int tmp = tris[t + 1];
                tris[t + 1] = tris[t + 2];
                tris[t + 2] = tmp;
            }
            mesh.triangles = tris;
            for (int i = 0; i < norms.Length; i++) norms[i] = -norms[i];
            mesh.normals = norms;
        }

        /// <summary>Small elongated grain: stretched octahedron along Z, flattened a bit.</summary>
        private static Mesh MakeGrain(float len, float wid)
        {
            float hl = len * 0.5f, hw = wid * 0.5f, hh = wid * 0.38f;
            var v = new Vector3[]
            {
                new Vector3(0f, 0f, hl), new Vector3(0f, 0f, -hl),
                new Vector3(hw, 0f, 0f), new Vector3(-hw, 0f, 0f),
                new Vector3(0f, hh, 0f), new Vector3(0f, -hh, 0f),
            };
            int[] t =
            {
                0,2,4, 0,4,3, 0,5,2, 0,3,5,
                1,4,2, 1,3,4, 1,2,5, 1,5,3,
            };
            var m = new Mesh { name = "sb_rice_grain" };
            m.vertices = v;
            m.triangles = t;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
