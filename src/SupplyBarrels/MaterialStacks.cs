using System;
using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    internal sealed class StackDef
    {
        public string Prefab;
        public string DisplayName;
        public string Item;
        public bool Mound;
    }

    /// <summary>
    /// Vanilla-style 50-item material stacks for hides, pelts, leather and serpent scales (added Dec 23, 2026).
    /// Each stack is a clone of wood_stack (fallbacks stone_pile, piece_chest_wood) with the original visuals
    /// removed and a layered pile of the item's own mesh added. Not a container: costs 50 of the item, no
    /// crafting station, fully refunded when removed.
    /// </summary>
    internal static class MaterialStacks
    {
        public const int Amount = 50;
        private const string HolderName = "sb_stack_visuals";

        public static readonly List<StackDef> Definitions = new List<StackDef>
        {
            new StackDef { Prefab = "sb_stack_leatherscraps",  DisplayName = "Leather Scraps Stack", Item = "LeatherScraps" },
            new StackDef { Prefab = "sb_stack_deerhide",      DisplayName = "Deer Hide Stack",      Item = "DeerHide" },
            new StackDef { Prefab = "sb_stack_trollhide",     DisplayName = "Troll Hide Stack",     Item = "TrollHide" },
            new StackDef { Prefab = "sb_stack_bjornhide",     DisplayName = "Bear Hide Stack",      Item = "BjornHide" },
            new StackDef { Prefab = "sb_stack_wolfpelt",      DisplayName = "Wolf Pelt Stack",      Item = "WolfPelt" },
            new StackDef { Prefab = "sb_stack_loxpelt",       DisplayName = "Lox Pelt Stack",       Item = "LoxPelt" },
            new StackDef { Prefab = "sb_stack_scalehide",     DisplayName = "Scale Hide Stack",     Item = "ScaleHide" },
            new StackDef { Prefab = "sb_stack_askhide",       DisplayName = "Asksvin Hide Stack",   Item = "AskHide" },
            new StackDef { Prefab = "sb_stack_moosehide",     DisplayName = "Moose Hide Stack",     Item = "MooseHide" },
            new StackDef { Prefab = "sb_stack_sealhide",      DisplayName = "Seal Pelt Stack",      Item = "SealHide" },
            new StackDef { Prefab = "sb_stack_leatherstraps", DisplayName = "Leather Straps Stack", Item = "LeatherStraps" },
            new StackDef { Prefab = "sb_stack_serpentscale",  DisplayName = "Serpent Scale Stack",  Item = "SerpentScale", Mound = true },
        };

        public static readonly Dictionary<string, BarrelRuntime> StacksByPrefab =
            new Dictionary<string, BarrelRuntime>(StringComparer.Ordinal);

        public static string DefaultCosts(string itemPrefabName) => itemPrefabName + ":" + Amount + ":True";

        // ---------------------------------------------------------------- lookup

        /// <summary>
        /// Finds an item prefab in ObjectDB.instance.m_items: exact name first, then case-insensitive
        /// (Deep North items may be spelled Moosehide / Sealhide / Leatherstraps). Returns the real prefab.
        /// </summary>
        public static GameObject ResolveItem(string name)
        {
            if (string.IsNullOrEmpty(name) || ObjectDB.instance == null || ObjectDB.instance.m_items == null) return null;
            GameObject ci = null;
            foreach (var go in ObjectDB.instance.m_items)
            {
                if (go == null) continue;
                if (string.Equals(go.name, name, StringComparison.Ordinal)) return go;
                if (ci == null && string.Equals(go.name, name, StringComparison.OrdinalIgnoreCase)) ci = go;
            }
            if (ci != null) return ci;
            // Some items may only be reachable through the hash lookup.
            try
            {
                var g = ObjectDB.instance.GetItemPrefab(name);
                if (g != null) return g;
            }
            catch (Exception) { }
            return null;
        }

        private static bool ObjectDbReady()
        {
            try { return ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab("Wood") != null; }
            catch (Exception) { return false; }
        }

        // ---------------------------------------------------------------- registration

        public static void RegisterAll(HashSet<string> registered, bool inMainScene)
        {
            if (registered.Count >= Definitions.Count)
            {
                TryUpgradeFlatSources();
                return;
            }
            if (!ObjectDbReady()) return; // items not in ObjectDB yet; try again at the next registration event

            string baseName = null;
            GameObject basePrefab = null;
            foreach (var candidate in new[] { "wood_stack", "stone_pile", "piece_chest_wood" })
            {
                var go = PrefabManager.Instance.GetPrefab(candidate);
                if (go == null) continue;
                if (go.GetComponent<ZNetView>() == null || go.GetComponent<Piece>() == null) continue;
                baseName = candidate;
                basePrefab = go;
                break;
            }
            if (basePrefab == null)
            {
                if (inMainScene) Plugin.Log?.LogError("SupplyBarrels: none of wood_stack, stone_pile or piece_chest_wood found; no material stacks registered.");
                return;
            }

            int made = 0;
            foreach (var def in Definitions)
            {
                if (registered.Contains(def.Prefab)) continue;
                var item = ResolveItem(def.Item);
                var drop = item != null ? item.GetComponent<ItemDrop>() : null;
                if (drop == null)
                {
                    if (inMainScene)
                    {
                        Plugin.Log?.LogWarning($"SupplyBarrels: skipping {def.DisplayName}: item prefab '{def.Item}' not found in ObjectDB.");
                        registered.Add(def.Prefab); // don't retry every scene load
                    }
                    continue;
                }
                try
                {
                    if (Build(def, item, drop, baseName, basePrefab, inMainScene))
                    {
                        registered.Add(def.Prefab);
                        builtItems[def.Prefab] = item;
                        made++;
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogError($"SupplyBarrels: failed to create {def.DisplayName}: {e}");
                }
            }
            if (made > 0)
                Plugin.Log?.LogInfo($"SupplyBarrels registered {made} material stacks (base: {baseName}, main={inMainScene}).");
        }

        private static bool Build(StackDef def, GameObject item, ItemDrop drop, string baseName, GameObject basePrefab, bool inMainScene)
        {
            if (!StacksByPrefab.TryGetValue(def.Prefab, out var rt)) return false;
            string realItem = item.name;

            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(def.Prefab, basePrefab);
            if (clone == null) return false;

            // Never a container.
            foreach (var c in clone.GetComponentsInChildren<Container>(true))
                if (c != null) UnityEngine.Object.DestroyImmediate(c);

            if (clone.GetComponent<ZNetView>() == null || clone.GetComponent<Piece>() == null)
            {
                Plugin.Log?.LogError($"SupplyBarrels: {baseName} clone lacks ZNetView or Piece; cannot build {def.DisplayName}.");
                return false;
            }
            if (clone.GetComponent<WearNTear>() == null)
                Plugin.Log?.LogWarning($"SupplyBarrels: {def.DisplayName} base {baseName} has no WearNTear.");

            try { StripBaseVisuals(clone); }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: could not strip {baseName} visuals for {def.DisplayName}: {e.Message}"); }

            Bounds pile = new Bounds();
            bool havePile = false;
            try { havePile = BuildPile(clone, item, def, out pile); }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: could not build the pile for {def.DisplayName}: {e.Message}"); }

            try { FitCollider(clone, havePile ? pile : (Bounds?)null); }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: could not fit the collider for {def.DisplayName}: {e.Message}"); }

            Sprite icon = null;
            var icons = drop.m_itemData?.m_shared?.m_icons;
            if (icons != null && icons.Length > 0) icon = icons[0];
            string itemName = drop.m_itemData?.m_shared?.m_name ?? realItem;

            var piece = clone.GetComponent<Piece>();
            piece.m_craftingStation = null;
            piece.m_name = def.DisplayName;
            piece.m_description = $"A stack of {Amount} {itemName}.";
            if (icon != null) piece.m_icon = icon;
            piece.m_enabled = rt.Enabled.Value;

            // Default cost uses the REAL prefab name so crafting and refunds resolve even if the casing differs.
            string costs = DefaultCosts(realItem);
            if (rt.CraftingCosts != null && rt.CraftingCosts.Value == rt.Def.DefaultCosts && realItem != def.Item)
                rt.CraftingCosts.Value = costs;

            var cfg = new PieceConfig
            {
                Name = def.DisplayName,
                Description = piece.m_description,
                PieceTable = PieceTables.Hammer,
                Category = Plugin.CategoryOf(rt.Def),
                Icon = icon ?? piece.m_icon,
                Enabled = rt.Enabled.Value,
                CraftingStation = "",
            };
            cfg.AddRequirement(realItem, Amount, true);

            if (!PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg)))
            {
                Plugin.Log?.LogError($"SupplyBarrels: Jotunn refused to add piece {def.Prefab}.");
                return false;
            }
            piece.m_craftingStation = null;
            rt.PrefabObject = clone;
            Plugin.ApplyPieceSettingsSafe(rt);
            // Make sure the requirement points at the resolved item even if the config still names it differently.
            if (piece.m_resources == null || piece.m_resources.Length == 0 || Array.TrueForAll(piece.m_resources, r => r == null || r.m_resItem == null))
                piece.m_resources = new[] { new Piece.Requirement { m_resItem = drop, m_amount = Amount, m_recover = true } };

            if (inMainScene)
            {
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.CategoryOf(rt.Def)); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Late PieceTable registration note for {def.Prefab}: {e.Message}"); }
            }
            Plugin.Log?.LogInfo($"SupplyBarrels: {def.DisplayName} ({def.Prefab}) registered, item '{realItem}', base {baseName}.");
            return true;
        }

        // ---------------------------------------------------------------- base cleanup

        /// <summary>
        /// Hides the cloned base piece's own meshes (kept as objects so WearNTear's new/worn/broken references stay
        /// valid), removes LODGroups that would switch them back on, and drops fragment roots.
        /// </summary>
        private static void StripBaseVisuals(GameObject clone)
        {
            foreach (var lod in clone.GetComponentsInChildren<LODGroup>(true))
                if (lod != null) UnityEngine.Object.DestroyImmediate(lod);

            var wnt = clone.GetComponent<WearNTear>();
            if (wnt != null)
            {
                if (wnt.m_fragmentRoots != null)
                {
                    foreach (var f in wnt.m_fragmentRoots)
                        if (f != null && f != clone) f.SetActive(false);
                }
                wnt.m_autoCreateFragments = false;
                foreach (var snow in new[] { wnt.m_snow, wnt.m_snowWorn, wnt.m_snowBroken })
                    if (snow != null) snow.enabled = false;
            }

            foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r is MeshRenderer || r is SkinnedMeshRenderer) r.enabled = false;
            }
        }

        private static void FitCollider(GameObject clone, Bounds? pileRootLocal)
        {
            var boxes = new List<BoxCollider>();
            foreach (var col in clone.GetComponentsInChildren<Collider>(true))
            {
                if (col == null) continue;
                if (col is BoxCollider bc && col.gameObject == clone) { boxes.Add(bc); continue; }
                col.enabled = false;
            }
            BoxCollider box = boxes.Count > 0 ? boxes[0] : clone.AddComponent<BoxCollider>();
            for (int i = 1; i < boxes.Count; i++) boxes[i].enabled = false;
            box.enabled = true;
            box.isTrigger = false;

            if (pileRootLocal.HasValue)
            {
                var b = pileRootLocal.Value;
                float sx = Mathf.Max(b.size.x, 0.3f), sz = Mathf.Max(b.size.z, 0.3f);
                float sy = Mathf.Max(b.size.y, 0.1f);
                box.center = new Vector3(b.center.x, b.min.y + sy * 0.5f, b.center.z);
                box.size = new Vector3(sx, sy, sz);
            }
        }

        // ---------------------------------------------------------------- pile

        private struct Piece3
        {
            public float X, Z, Yaw, Tilt;
            public int Layer;
        }

        private static readonly int[] HideYawSign = { 1, -1, 1, -1, -1, 1, -1, 1, 1, -1 };
        private static readonly float[] HideYawMag = { 14f, 20f, 17f, 12f, 23f, 16f, 25f, 13f, 19f, 15f };
        private static readonly float[] HideJX = { 0.000f, 0.015f, -0.012f, 0.008f, -0.018f, 0.010f, -0.006f, 0.017f, -0.014f, 0.005f };
        private static readonly float[] HideJZ = { 0.000f, -0.010f, 0.014f, -0.016f, 0.006f, 0.012f, -0.018f, -0.004f, 0.009f, 0.015f };
        private static readonly float[] HideTilt = { 0f, 2f, -1.5f, 1f, -2f, 1.5f, -1f, 2f, -1.5f, 1f };

        /// <summary>Layered mound of serpent scales: 5 + 4 + 3 + 2 = 14 pieces.</summary>
        private static readonly Piece3[] MoundLayout =
        {
            new Piece3 { X =  0.00f, Z =  0.00f, Layer = 0, Yaw =   0f, Tilt = 0f },
            new Piece3 { X =  0.62f, Z =  0.10f, Layer = 0, Yaw =  35f, Tilt = 6f },
            new Piece3 { X =  0.15f, Z =  0.64f, Layer = 0, Yaw = 110f, Tilt = 5f },
            new Piece3 { X = -0.55f, Z =  0.38f, Layer = 0, Yaw = 200f, Tilt = 7f },
            new Piece3 { X = -0.30f, Z = -0.58f, Layer = 0, Yaw = 290f, Tilt = 5f },
            new Piece3 { X =  0.34f, Z =  0.30f, Layer = 1, Yaw =  60f, Tilt = 9f },
            new Piece3 { X = -0.36f, Z =  0.26f, Layer = 1, Yaw = 150f, Tilt = 8f },
            new Piece3 { X = -0.10f, Z = -0.34f, Layer = 1, Yaw = 240f, Tilt = 9f },
            new Piece3 { X =  0.40f, Z = -0.28f, Layer = 1, Yaw = 330f, Tilt = 8f },
            new Piece3 { X =  0.00f, Z =  0.22f, Layer = 2, Yaw =  20f, Tilt = 12f },
            new Piece3 { X =  0.20f, Z = -0.14f, Layer = 2, Yaw = 140f, Tilt = 11f },
            new Piece3 { X = -0.22f, Z = -0.10f, Layer = 2, Yaw = 260f, Tilt = 12f },
            new Piece3 { X =  0.08f, Z =  0.02f, Layer = 3, Yaw =  80f, Tilt = 15f },
            new Piece3 { X = -0.08f, Z = -0.06f, Layer = 3, Yaw = 210f, Tilt = 14f },
        };

        private const float HideFootprint = 0.88f;   // largest horizontal size of each hide, metres
        private const float HideStackHeight = 0.65f; // wanted total stack height
        private const float MoundFootprint = 1.00f;  // wanted mound width
        private const float MoundPiece = 0.36f;      // largest size of one scale in the mound

        private static bool BuildPile(GameObject clone, GameObject item, StackDef def, out Bounds pileRootLocal)
        {
            pileRootLocal = new Bounds();
            var root = clone.transform;
            var old = root.Find(HolderName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            var holder = new GameObject(HolderName);
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;
            holder.layer = clone.layer;

            bool mound = def.Mound;
            // Rolled-up hide drops: use a flat rug mesh if one exists, else flatten the rolled mesh.
            GameObject source = item;
            string rugName = null;
            bool flatRug = false, flatten = false;
            if (!mound && IsRolledHide(def.Item))
            {
                var rug = FindFlatRug(def.Item, out rugName);
                if (rug != null) { source = rug; flatRug = true; }
                rolledStacks[def.Prefab] = def;
            }

            // Measure the item in its rest pose.
            var sample = MakeSourceVisual(source, holder.transform, flatRug);
            if (flatRug && (sample == null || !Visuals.TryGetLocalBounds(sample, root.worldToLocalMatrix, out _)))
            {
                Plugin.Log?.LogDebug($"SupplyBarrels: {clone.name}: rug prefab {rugName} has no visible mesh; using the item mesh instead.");
                unusableRugs.Add(def.Prefab);
                flatRug = false; source = item; rugName = null;
                sample = MakeSourceVisual(source, holder.transform, false);
            }
            if (sample == null || !Visuals.TryGetLocalBounds(sample, root.worldToLocalMatrix, out var ib))
            {
                if (sample != null) UnityEngine.Object.DestroyImmediate(sample);
                UnityEngine.Object.DestroyImmediate(holder);
                Plugin.Log?.LogWarning($"SupplyBarrels: item prefab {item.name} has no visible mesh; stack left empty.");
                return false;
            }
            UnityEngine.Object.DestroyImmediate(sample);

            Vector3 size = ib.size;
            int thin = SmallestAxis(size);
            Quaternion align = thin != 1 ? Quaternion.FromToRotation(Axis(thin), Vector3.up) : Quaternion.identity;

            Vector3 alignedSize = size;
            if (thin != 1)
            {
                // size after laying the thin axis up
                alignedSize = thin == 0 ? new Vector3(size.y, size.x, size.z) : new Vector3(size.x, size.z, size.y);
            }
            if (!mound && !flatRug && IsRolledHide(def.Item))
            {
                float longH = Mathf.Max(alignedSize.x, alignedSize.z), shortH = Mathf.Min(alignedSize.x, alignedSize.z);
                flatten = longH > 2.2f * shortH && alignedSize.y > 0.5f * shortH;
                if (!flatten)
                    Plugin.Log?.LogInfo($"SupplyBarrels: {clone.name}: no flat rug found and item mesh {alignedSize.x:0.###}x{alignedSize.y:0.###}x{alignedSize.z:0.###} is not rolled-up; keeping the normal layout.");
            }
            bool flatStack = flatRug || flatten;

            var layout = new List<Piece3>();
            if (mound) layout.AddRange(MoundLayout);
            else
            {
                for (int i = 0; i < 10; i++)
                {
                    // Flat hides: alternate head/tail (180 degrees) with a small turn, so the pile stays neat.
                    float yaw = flatStack
                        ? (i % 2 == 1 ? 180f : 0f) + HideYawSign[i] * HideYawMag[i]
                        : HideYawSign[i] * HideYawMag[i] + (i % 2 == 1 ? 90f : 0f);
                    layout.Add(new Piece3 { X = HideJX[i], Z = HideJZ[i], Layer = i, Yaw = yaw, Tilt = HideTilt[i] });
                }
            }

            // First pass: orient, scale, centre on X/Z.
            var placed = new List<GameObject>();
            var layers = new List<int>();
            float scale = 0f;
            Vector3 flatFactors = Vector3.one;
            for (int i = 0; i < layout.Count; i++)
            {
                // Wrapper carries the pose and any non-uniform flattening; the visual inside only carries the alignment.
                var wrap = new GameObject("sb_stack_item");
                wrap.transform.SetParent(holder.transform, false);
                wrap.layer = holder.layer;
                var vis = MakeSourceVisual(source, wrap.transform, flatRug);
                if (vis == null) { UnityEngine.Object.DestroyImmediate(wrap); continue; }
                vis.transform.localRotation = align * vis.transform.localRotation;
                if (!Visuals.TryGetLocalBounds(wrap, root.worldToLocalMatrix, out var b0)) { UnityEngine.Object.DestroyImmediate(wrap); continue; }

                if (scale <= 0f)
                {
                    if (mound)
                    {
                        float biggest = Mathf.Max(b0.size.x, Mathf.Max(b0.size.y, b0.size.z));
                        scale = MoundPiece / Mathf.Max(biggest, 0.0001f);
                    }
                    else if (flatRug)
                    {
                        float horiz = Mathf.Max(b0.size.x, b0.size.z);
                        scale = FlatRugFootprint / Mathf.Max(horiz, 0.0001f);
                    }
                    else if (flatten)
                    {
                        // Lay flat and widen: length -> FlatLength, width -> FlatWidth, thickness -> FlatThickness.
                        float lx = b0.size.x, lz = b0.size.z;
                        float longH = Mathf.Max(lx, lz), shortH = Mathf.Min(lx, lz);
                        float fLong = FlatLength / Mathf.Max(longH, 0.0001f);
                        float fShort = FlatWidth / Mathf.Max(shortH, 0.0001f);
                        float fY = FlatThickness / Mathf.Max(b0.size.y, 0.0001f);
                        flatFactors = new Vector3(lx >= lz ? fLong : fShort, fY, lz > lx ? fLong : fShort);
                        scale = 1f;
                    }
                    else
                    {
                        float horiz = Mathf.Max(b0.size.x, b0.size.z);
                        scale = HideFootprint / Mathf.Max(horiz, 0.0001f);
                    }
                }
                if (flatten) wrap.transform.localScale = Vector3.Scale(wrap.transform.localScale, flatFactors);
                else wrap.transform.localScale = wrap.transform.localScale * scale;

                var L = layout[i];
                Quaternion pose = Quaternion.Euler(0f, L.Yaw, 0f);
                if (L.Tilt != 0f) pose = Quaternion.AngleAxis(L.Tilt, new Vector3(Mathf.Cos(L.Yaw * Mathf.Deg2Rad), 0f, Mathf.Sin(L.Yaw * Mathf.Deg2Rad))) * pose;
                wrap.transform.localRotation = pose * wrap.transform.localRotation;

                if (!Visuals.TryGetLocalBounds(wrap, root.worldToLocalMatrix, out var b1)) { UnityEngine.Object.DestroyImmediate(wrap); continue; }
                wrap.transform.localPosition += new Vector3(L.X - b1.center.x, -b1.center.y, L.Z - b1.center.z);
                placed.Add(wrap);
                layers.Add(L.Layer);
            }
            if (placed.Count == 0) { UnityEngine.Object.DestroyImmediate(holder); return false; }

            // Mound: rescale so the whole mound is about MoundFootprint wide.
            if (mound && TryHolderBounds(placed, root, out var mb))
            {
                float w = Mathf.Max(mb.size.x, mb.size.z);
                if (w > 0.0001f)
                {
                    float f = MoundFootprint / w;
                    for (int i = 0; i < placed.Count; i++)
                    {
                        var t = placed[i].transform;
                        t.localScale = t.localScale * f;
                        t.localPosition = new Vector3(t.localPosition.x * f, t.localPosition.y * f, t.localPosition.z * f);
                    }
                }
            }

            // Heights.
            var bs = new List<Bounds>();
            foreach (var p in placed)
            {
                Visuals.TryGetLocalBounds(p, root.worldToLocalMatrix, out var b);
                bs.Add(b);
            }
            int layerCount = 0;
            foreach (var l in layers) layerCount = Mathf.Max(layerCount, l + 1);
            var layerH = new float[layerCount];
            for (int i = 0; i < placed.Count; i++) layerH[layers[i]] = Mathf.Max(layerH[layers[i]], bs[i].size.y);

            var layerBottom = new float[layerCount];
            if (mound)
            {
                float y = 0f;
                for (int l = 0; l < layerCount; l++)
                {
                    layerBottom[l] = y;
                    y += Mathf.Max(layerH[l] * 0.55f, 0.015f); // scales nestle into each other
                }
            }
            else if (flatStack)
            {
                float thick = Mathf.Max(layerH[0], 0.0001f);
                // About 0.05 m per layer; thicker hides get a little more so layers do not cut into each other.
                float step = Mathf.Clamp(thick * 0.9f, FlatLayerStep, 0.075f);
                for (int l = 0; l < layerCount; l++) layerBottom[l] = l * step;
            }
            else
            {
                float thick = Mathf.Max(layerH[0], 0.0001f);
                float step = (HideStackHeight - thick) / Mathf.Max(1, layerCount - 1);
                // Keep neighbouring hides touching: never more than ~90% of a hide's thickness apart,
                // never less than a small visible gap.
                step = Mathf.Clamp(step, 0.008f, Mathf.Max(0.012f, thick * 0.9f));
                for (int l = 0; l < layerCount; l++) layerBottom[l] = l * step;
            }
            for (int i = 0; i < placed.Count; i++)
            {
                float dy = layerBottom[layers[i]] - bs[i].min.y;
                placed[i].transform.localPosition += new Vector3(0f, dy, 0f);
            }

            if (!TryHolderBounds(placed, root, out var total)) { UnityEngine.Object.DestroyImmediate(holder); return false; }

            // Too tall (chunky items): squash vertically into the wanted height range.
            float maxH = mound ? 0.60f : 0.75f;
            if (total.size.y > maxH)
            {
                float f = maxH / total.size.y;
                var hs = holder.transform.localScale;
                holder.transform.localScale = new Vector3(hs.x, hs.y * f, hs.z);
                TryHolderBounds(placed, root, out total);
            }

            // Rest on the ground: bottom at y = 0, centred on the root.
            holder.transform.localPosition += new Vector3(-total.center.x, -total.min.y, -total.center.z);
            TryHolderBounds(placed, root, out total);
            pileRootLocal = total;

            string how = flatRug ? $"flat rug mesh '{rugName}'"
                : flatten ? $"flattened item mesh (factors x{flatFactors.x:0.###} y{flatFactors.y:0.###} z{flatFactors.z:0.###})"
                : "item mesh";
            stackSource[def.Prefab] = flatRug ? "rug" : (flatten ? "flat" : "item");
            Plugin.Log?.LogInfo($"SupplyBarrels: {clone.name} pile: {placed.Count} pieces, source {how}, item size {size.x:0.###}x{size.y:0.###}x{size.z:0.###}, scale {scale:0.###}, pile {total.size.x:0.##}x{total.size.y:0.##}x{total.size.z:0.##} m.");
            WearGuard.Sync(clone);
            return true;
        }

        private static bool TryHolderBounds(List<GameObject> objs, Transform root, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            foreach (var o in objs)
            {
                if (o == null) continue;
                if (!Visuals.TryGetLocalBounds(o, root.worldToLocalMatrix, out var b)) continue;
                if (!any) { bounds = b; any = true; }
                else bounds.Encapsulate(b);
            }
            return any;
        }

        private static int SmallestAxis(Vector3 s)
        {
            if (s.x <= s.y && s.x <= s.z) return 0;
            if (s.y <= s.z) return 1;
            return 2;
        }

        private static Vector3 Axis(int i) => i == 0 ? Vector3.right : (i == 1 ? Vector3.up : Vector3.forward);

        // ---------------------------------------------------------------- flat hides

        private const float FlatRugFootprint = 1.00f; // largest horizontal size of one flat rug layer, metres
        private const float FlatLength = 0.90f;       // fallback: flattened rolled hide length
        private const float FlatWidth = 0.72f;        // fallback: flattened rolled hide width
        private const float FlatThickness = 0.05f;    // fallback: flattened rolled hide thickness
        private const float FlatLayerStep = 0.05f;    // vertical spacing between flat layers

        /// <summary>Hide/pelt items whose dropped mesh is a rolled-up tube (from LogOutput.log, Dec 23, 2026).</summary>
        private static readonly Dictionary<string, string[]> FlatRugCandidates = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "DeerHide",  new[] { "rug_deer" } },
            { "WolfPelt",  new[] { "rug_wolf" } },
            { "LoxPelt",   new[] { "rug_fur", "rug_lox" } },
            { "ScaleHide", new[] { "rug_hare" } },
            { "AskHide",   new[] { "rug_asksvin", "rug_ask" } },
            { "BjornHide", new[] { "rug_Bjorn", "rug_bear" } },
            { "MooseHide", new[] { "rug_moose" } },
            { "SealHide",  new[] { "rug_seal" } },
        };

        /// <summary>Name fragments for a loose rug_* search when none of the exact names exist.</summary>
        private static readonly Dictionary<string, string[]> FlatRugFragments = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "DeerHide",  new[] { "deer" } },
            { "WolfPelt",  new[] { "wolf" } },
            { "LoxPelt",   new[] { "lox" } },
            { "ScaleHide", new[] { "hare", "scale" } },
            { "AskHide",   new[] { "ask" } },
            { "BjornHide", new[] { "bjorn", "bear" } },
            { "MooseHide", new[] { "moose" } },
            { "SealHide",  new[] { "seal" } },
        };

        private static readonly Dictionary<string, string> stackSource = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, StackDef> rolledStacks = new Dictionary<string, StackDef>(StringComparer.Ordinal);
        private static readonly Dictionary<string, GameObject> builtItems = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        /// <summary>Rug prefabs that exist but have no visible mesh; skip later upgrade retries so the fallback is not logged twice.</summary>
        private static readonly HashSet<string> unusableRugs = new HashSet<string>(StringComparer.Ordinal);

        private static bool IsRolledHide(string item) => item != null && FlatRugCandidates.ContainsKey(item);

        private static bool HasMesh(GameObject go)
        {
            if (go == null) return false;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                if (mf != null && mf.sharedMesh != null) return true;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr != null && smr.sharedMesh != null) return true;
            return false;
        }

        private static List<GameObject> AllScenePrefabs()
        {
            var list = new List<GameObject>();
            try
            {
                var zns = ZNetScene.instance;
                if (zns != null)
                {
                    if (zns.m_prefabs != null) list.AddRange(zns.m_prefabs);
                    if (zns.m_nonNetViewPrefabs != null) list.AddRange(zns.m_nonNetViewPrefabs);
                }
            }
            catch (Exception) { }
            return list;
        }

        private static GameObject FindPrefabByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            try { var g = PrefabManager.Instance.GetPrefab(name); if (g != null) return g; } catch (Exception) { }
            try { if (ZNetScene.instance != null) { var g = ZNetScene.instance.GetPrefab(name); if (g != null) return g; } } catch (Exception) { }
            GameObject ci = null;
            foreach (var g in AllScenePrefabs())
            {
                if (g == null) continue;
                if (string.Equals(g.name, name, StringComparison.Ordinal)) return g;
                if (ci == null && string.Equals(g.name, name, StringComparison.OrdinalIgnoreCase)) ci = g;
            }
            if (ci != null) return ci;
            // Prefab assets not (yet) in ZNetScene, e.g. on the main menu.
            try
            {
                foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (g == null || g.scene.IsValid()) continue;
                    if (string.Equals(g.name, name, StringComparison.OrdinalIgnoreCase) && g.GetComponent<Piece>() != null) return g;
                }
            }
            catch (Exception) { }
            return null;
        }

        private static GameObject FindFlatRug(string item, out string rugName)
        {
            rugName = null;
            if (!FlatRugCandidates.TryGetValue(item, out var names)) return null;
            foreach (var n in names)
            {
                var g = FindPrefabByName(n);
                if (HasMesh(g)) { rugName = g.name; return g; }
            }
            if (!FlatRugFragments.TryGetValue(item, out var frags)) return null;
            var pool = AllScenePrefabs();
            foreach (var g in pool)
            {
                if (g == null || !g.name.StartsWith("rug", StringComparison.OrdinalIgnoreCase)) continue;
                string lower = g.name.ToLowerInvariant();
                foreach (var f in frags)
                {
                    if (lower.Contains(f) && HasMesh(g)) { rugName = g.name; return g; }
                }
            }
            return null;
        }

        /// <summary>Stripped visual copy; for rug pieces only the undamaged ("new") wear state is kept.</summary>
        private static GameObject MakeSourceVisual(GameObject source, Transform parent, bool rug)
        {
            if (!rug) return Visuals.MakeVisual(source, parent);

            // Rug pieces: instantiate an inactive copy, drop the worn/broken states while WearNTear still exists
            // (Visuals.MakeVisual strips all scripts), then strip the rest the same way MakeVisual does.
            bool wasActive = source.activeSelf;
            GameObject vis;
            if (wasActive) source.SetActive(false);
            try { vis = UnityEngine.Object.Instantiate(source, parent, false); }
            finally { if (wasActive) source.SetActive(true); }
            if (vis == null) return null;
            vis.name = "sb_item_visual";
            try { KeepUndamagedOnly(vis); }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: could not trim rug visual {source.name}: {e.Message}"); }
            foreach (var c in vis.GetComponentsInChildren<Component>(true))
                if (c is MonoBehaviour) { try { UnityEngine.Object.DestroyImmediate(c); } catch (Exception) { } }
            foreach (var c in vis.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer) continue;
                try { UnityEngine.Object.DestroyImmediate(c); } catch (Exception) { }
            }
            SetLayerRecursive(vis.transform, parent.gameObject.layer);
            vis.SetActive(true);
            return vis;
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
        }

        private static bool IsDamageStateName(string n)
        {
            if (n == null) return false;
            string l = n.ToLowerInvariant();
            return l == "worn" || l == "broken" || l.StartsWith("worn") || l.StartsWith("broken") || l.Contains("destroyed");
        }

        private static void KeepUndamagedOnly(GameObject vis)
        {
            var wnt = vis.GetComponent<WearNTear>();
            var drop = new List<GameObject>();
            if (wnt != null)
            {
                if (wnt.m_worn != null) drop.Add(wnt.m_worn);
                if (wnt.m_broken != null) drop.Add(wnt.m_broken);
                if (wnt.m_fragmentRoots != null)
                    foreach (var f in wnt.m_fragmentRoots) if (f != null) drop.Add(f);
            }
            foreach (var t in vis.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == vis.transform) continue;
                if (IsDamageStateName(t.name)) drop.Add(t.gameObject);
            }
            foreach (var lod in vis.GetComponentsInChildren<LODGroup>(true))
                if (lod != null) UnityEngine.Object.DestroyImmediate(lod);
            foreach (var d in drop)
            {
                if (d == null || d == vis) continue;
                d.SetActive(false);
                UnityEngine.Object.DestroyImmediate(d);
            }
            // Wear states are normally switched by WearNTear at runtime; on a prefab copy the "new" state can be
            // inactive. If nothing visible is left, switch on the undamaged state.
            if (!Visuals.TryGetBounds(vis, out _))
            {
                GameObject nw = wnt != null ? wnt.m_new : null;
                if (nw == null)
                {
                    foreach (var t in vis.GetComponentsInChildren<Transform>(true))
                        if (t != null && t != vis.transform && t.name.Equals("new", StringComparison.OrdinalIgnoreCase)) { nw = t.gameObject; break; }
                }
                if (nw != null)
                {
                    for (var t = nw.transform; t != null && t != vis.transform; t = t.parent) t.gameObject.SetActive(true);
                }
                else
                {
                    foreach (var t in vis.GetComponentsInChildren<Transform>(true))
                        if (t != null) t.gameObject.SetActive(true);
                }
                foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
                    if (r != null) r.enabled = true;
            }
        }

        /// <summary>
        /// If a rolled-hide stack was built before its rug prefab could be found (e.g. on the main menu) and the rug
        /// is available now, rebuild that stack's pile from the rug mesh.
        /// </summary>
        private static void TryUpgradeFlatSources()
        {
            // Snapshot first: BuildPile writes rolledStacks[def.Prefab] = def, and on Mono overwriting an existing key
            // bumps the dictionary version, so iterating the live dictionary throws "Collection was modified".
            foreach (var kv in new List<KeyValuePair<string, StackDef>>(rolledStacks))
            {
                var def = kv.Value;
                if (!stackSource.TryGetValue(def.Prefab, out var src) || src == "rug") continue;
                if (unusableRugs.Contains(def.Prefab)) continue;
                if (!StacksByPrefab.TryGetValue(def.Prefab, out var rt) || rt.PrefabObject == null) continue;
                if (!builtItems.TryGetValue(def.Prefab, out var item) || item == null) continue;
                if (FindFlatRug(def.Item, out _) == null) continue;
                try
                {
                    if (BuildPile(rt.PrefabObject, item, def, out var pile))
                    {
                        FitCollider(rt.PrefabObject, pile);
                        Plugin.Log?.LogInfo($"SupplyBarrels: {def.Prefab} pile rebuilt with its flat rug mesh.");
                    }
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: could not rebuild {def.Prefab} pile: {e.Message}"); }
            }
        }
    }
}
