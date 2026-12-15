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
            if (registered.Count >= Definitions.Count) return;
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
            try { havePile = BuildPile(clone, item, def.Mound, out pile); }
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
                Category = Plugin.Category,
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
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.Category); }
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

        private static bool BuildPile(GameObject clone, GameObject item, bool mound, out Bounds pileRootLocal)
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

            // Measure the item in its rest pose.
            var sample = Visuals.MakeVisual(item, holder.transform);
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

            var layout = new List<Piece3>();
            if (mound) layout.AddRange(MoundLayout);
            else
            {
                for (int i = 0; i < 10; i++)
                {
                    float yaw = HideYawSign[i] * HideYawMag[i] + (i % 2 == 1 ? 90f : 0f);
                    layout.Add(new Piece3 { X = HideJX[i], Z = HideJZ[i], Layer = i, Yaw = yaw, Tilt = HideTilt[i] });
                }
            }

            // First pass: orient, scale, centre on X/Z.
            var placed = new List<GameObject>();
            var layers = new List<int>();
            float scale = 0f;
            for (int i = 0; i < layout.Count; i++)
            {
                var vis = Visuals.MakeVisual(item, holder.transform);
                if (vis == null) continue;
                vis.name = "sb_stack_item";
                vis.transform.localRotation = align * vis.transform.localRotation;
                if (!Visuals.TryGetLocalBounds(vis, root.worldToLocalMatrix, out var b0)) { UnityEngine.Object.DestroyImmediate(vis); continue; }

                if (scale <= 0f)
                {
                    if (mound)
                    {
                        float biggest = Mathf.Max(b0.size.x, Mathf.Max(b0.size.y, b0.size.z));
                        scale = MoundPiece / Mathf.Max(biggest, 0.0001f);
                    }
                    else
                    {
                        float horiz = Mathf.Max(b0.size.x, b0.size.z);
                        scale = HideFootprint / Mathf.Max(horiz, 0.0001f);
                    }
                }
                vis.transform.localScale = vis.transform.localScale * scale;

                var L = layout[i];
                Quaternion pose = Quaternion.Euler(0f, L.Yaw, 0f);
                if (L.Tilt != 0f) pose = Quaternion.AngleAxis(L.Tilt, new Vector3(Mathf.Cos(L.Yaw * Mathf.Deg2Rad), 0f, Mathf.Sin(L.Yaw * Mathf.Deg2Rad))) * pose;
                vis.transform.localRotation = pose * vis.transform.localRotation;

                if (!Visuals.TryGetLocalBounds(vis, root.worldToLocalMatrix, out var b1)) { UnityEngine.Object.DestroyImmediate(vis); continue; }
                vis.transform.localPosition += new Vector3(L.X - b1.center.x, -b1.center.y, L.Z - b1.center.z);
                placed.Add(vis);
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

            Plugin.Log?.LogInfo($"SupplyBarrels: {clone.name} pile: {placed.Count} pieces, item size {size.x:0.###}x{size.y:0.###}x{size.z:0.###}, scale {scale:0.###}, pile {total.size.x:0.##}x{total.size.y:0.##}x{total.size.z:0.##} m.");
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
    }
}
