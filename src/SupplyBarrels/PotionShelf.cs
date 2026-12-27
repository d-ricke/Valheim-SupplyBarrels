using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// Potion Shelf (sb_potion_shelf): a clone of OdinsFoodBarrels' wall-mounted OH_Spice_Shelf with the 9 spice /
    /// ingredient objects removed. It shows up to 8 bottles of the potions actually stored in it, one per stack,
    /// standing on the bottom shelf board. Recipe matches OH_Spice_Shelf: 10 Elder Bark, no crafting station.
    /// </summary>
    internal static class PotionShelf
    {
        public const string Prefab = "sb_potion_shelf";
        public const string DisplayName = "Potion Shelf";
        public const string DefaultCraftingCosts = "ElderBark:10:True";
        public const string AutoAllowed = "auto";
        private const string OdinSpiceShelf = "OH_Spice_Shelf";
        private static string _autoWritten;

        private static readonly string[] SpiceChildren =
        {
            "Spice_Fiery_Spice_Powder", "Spice_Grasslands_Herbalist_Harvest", "Spice_Herbs_Of_The_Hidden_Hills",
            "Spice_Mountain_Peak_Pepper_Powder", "Spice_Powdered_Dragon_Eggshells", "Spice_Woodland_Herb_Blend",
            "CuredSquirrelHamstring", "PungentPebbles", "FreshSeaweed",
        };

        // ---- allowed items ----

        public static bool IsAuto(string raw)
        {
            var t = (raw ?? "").Trim();
            return t.Length == 0 || t == "*" || t.Equals(AutoAllowed, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>All ObjectDB item prefabs named Mead* (not MeadBase* fermenter bases) plus BarleyWine.</summary>
        public static List<string> DetectPotions()
        {
            var found = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (ObjectDB.instance == null) return new List<string>();
                foreach (var go in ObjectDB.instance.m_items)
                {
                    if (go == null || go.GetComponent<ItemDrop>() == null) continue;
                    string n = go.name;
                    if (n.StartsWith("MeadBase", StringComparison.OrdinalIgnoreCase)) continue;
                    if (n.StartsWith("Mead", StringComparison.OrdinalIgnoreCase) ||
                        n.Equals("BarleyWine", StringComparison.OrdinalIgnoreCase))
                        found.Add(n);
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: potion detection failed: {e.Message}"); }
            return found.ToList();
        }

        /// <summary>Resolves the shelf's allowed set; "auto" (or empty / "*") means the detected potion list.</summary>
        public static void RefreshAllowed(BarrelRuntime rt)
        {
            var raw = rt.AllowedItems.Value ?? "";
            if (IsAuto(raw))
            {
                if (rt.DetectedPotions == null || rt.DetectedPotions.Count == 0)
                {
                    var d = DetectPotions();
                    if (d.Count > 0) rt.DetectedPotions = d;
                }
                rt.AllowedRaw = raw;
                rt.AllowedSet = new HashSet<string>(rt.DetectedPotions ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
                return;
            }
            if (raw == rt.AllowedRaw) return;
            rt.AllowedRaw = raw;
            rt.AllowedSet = new HashSet<string>(
                raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()),
                StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Called at item registration: detect potions and, while the setting is "auto", write the list into the cfg so it is visible and editable.</summary>
        public static void PopulateAllowed()
        {
            if (!Plugin.BarrelsByPrefab.TryGetValue(Prefab, out var rt) || rt.AllowedItems == null) return;
            var d = DetectPotions();
            if (d.Count == 0) return;
            rt.DetectedPotions = d;
            string joined = string.Join(",", d);
            // Write the detected list while still "auto", and refresh a list we wrote earlier (e.g. on the main menu
            // before mod items were registered). A list the player edited is left alone.
            if (IsAuto(rt.AllowedItems.Value) || (_autoWritten != null && rt.AllowedItems.Value == _autoWritten))
            {
                rt.AllowedRaw = null;
                rt.AllowedItems.Value = joined;
                _autoWritten = joined;
            }
            rt.AllowedRaw = null;
            RefreshAllowed(rt);
            Plugin.Log?.LogInfo($"Potion Shelf allowed items: {rt.AllowedSet.Count} ({string.Join(",", rt.AllowedSet.OrderBy(s => s, StringComparer.Ordinal))})");
        }

        // ---- prefab ----

        private static GameObject FindPrefabAsset(string name)
        {
            var go = PrefabManager.Instance.GetPrefab(name);
            if (go != null) return go;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (c == null || c.name != name || c.scene.IsValid()) continue;
                    if (c.GetComponent<Container>() == null || c.GetComponent<Piece>() == null) continue;
                    return c;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: search for {name} failed: {e.Message}"); }
            return null;
        }

        public static bool Register(BarrelRuntime rt, bool inMainScene)
        {
            string baseName = OdinSpiceShelf;
            GameObject basePrefab = FindPrefabAsset(OdinSpiceShelf);
            bool odin = basePrefab != null;
            if (!odin)
            {
                baseName = "piece_chest_wood";
                basePrefab = PrefabManager.Instance.GetPrefab(baseName);
                if (basePrefab == null)
                {
                    if (inMainScene) Log_Missing();
                    return false;
                }
                if (inMainScene) Plugin.Log?.LogWarning($"{OdinSpiceShelf} not found; Potion Shelf uses {baseName}.");
            }

            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(Prefab, basePrefab);
            if (clone == null) return false;
            var container = clone.GetComponent<Container>();
            if (container == null) { Plugin.Log?.LogError($"{baseName} has no Container; cannot build Potion Shelf."); return false; }
            container.m_width = Plugin.ColumnsOf(rt);
            container.m_height = Plugin.RowsOf(rt);
            container.m_name = DisplayName;

            var piece = clone.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_craftingStation = null; // same as OH_Spice_Shelf: no station
                piece.m_name = DisplayName;
                piece.m_description = "A wall shelf for potions and meads.";
                piece.m_enabled = rt.Enabled.Value;
                if (!odin)
                {
                    // Chest fallback: apply the same wall-placement flags as OH_Spice_Shelf.
                    piece.m_groundPiece = false;
                    piece.m_groundOnly = false;
                    piece.m_cultivatedGroundOnly = false;
                    piece.m_inCeilingOnly = false;
                    piece.m_notOnFloor = true;
                    piece.m_notOnTiltingSurface = false;
                    piece.m_noClipping = true;
                    piece.m_noInWater = true;
                }
            }

            if (odin)
            {
                try
                {
                    int removed = RemoveSpices(clone);
                    if (removed != SpiceChildren.Length)
                        Plugin.Log?.LogWarning($"Potion Shelf: removed {removed}/{SpiceChildren.Length} spice objects from {OdinSpiceShelf}.");
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"Potion Shelf: could not remove spices: {e.Message}"); }
            }
            try { PotionShelfDisplay.PreparePrefab(clone, odin); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Potion Shelf: display setup failed: {e.Message}"); }

            var cfg = new PieceConfig
            {
                Name = DisplayName,
                Description = piece != null ? piece.m_description : "",
                PieceTable = PieceTables.Hammer,
                Category = Plugin.Category,
                Icon = piece != null ? piece.m_icon : null,
                Enabled = rt.Enabled.Value,
            };
            // Same recipe as OdinsFoodBarrels' Spice Shelf: 10 Elder Bark, no crafting station, refunded on removal.
            cfg.AddRequirement("ElderBark", 10, true);

            if (!PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg)))
            {
                Plugin.Log?.LogError($"Jotunn refused to add piece {Prefab}.");
                return false;
            }
            if (piece != null) piece.m_craftingStation = null;
            rt.PrefabObject = clone;
            Plugin.ApplyPieceSettingsSafe(rt);

            if (inMainScene)
            {
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.Category); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Late PieceTable registration note for {Prefab}: {e.Message}"); }
            }
            Plugin.Log?.LogInfo($"Potion Shelf registered (base: {baseName}).");
            return true;
        }

        private static void Log_Missing() => Plugin.Log?.LogError($"Neither {OdinSpiceShelf} nor piece_chest_wood found; Potion Shelf not registered.");

        /// <summary>Removes the spice jars and ingredients under New/Closed (and anywhere else by name), then prunes LODGroups.</summary>
        public static int RemoveSpices(GameObject shelf)
        {
            var names = new HashSet<string>(SpiceChildren, StringComparer.Ordinal);
            var remove = new List<GameObject>();
            foreach (var t in shelf.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.gameObject == shelf) continue;
                string n = t.name;
                int p = n.IndexOf(" (", StringComparison.Ordinal);
                if (p > 0) n = n.Substring(0, p);
                if (names.Contains(n)) remove.Add(t.gameObject);
            }
            foreach (var go in remove)
            {
                if (go == null) continue;
                go.SetActive(false);
                UnityEngine.Object.DestroyImmediate(go);
            }
            Visuals.PruneLodGroups(shelf);
            return remove.Count;
        }
    }

    /// <summary>Per placed shelf: rebuilds the displayed bottles when the inventory changes or loads.</summary>
    public class PotionShelfDisplay : MonoBehaviour
    {
        public const string HolderName = "sb_potion_display";
        private const int MaxBottles = 8;

        // Measured on OH_Spice_Shelf, in the shelf root's space (metres):
        // bottom shelf board top y ~0.095 (spice jars rest at 0.086-0.094), board depth z ~-0.075..0.146,
        // side posts inner faces at about x = -0.73 / +0.73. New is rotated ~74 deg and scaled 0.9.
        private const float ShelfY = 0.095f;
        private const float ShelfZ = 0.035f;
        private const float HalfSpan = 0.66f;
        private const float MaxWidth = 0.17f;
        private const float MaxHeight = 0.42f;

        private static bool _odinFrame;
        private static readonly List<PotionShelfDisplay> Live = new List<PotionShelfDisplay>();

        private Container _container;
        private Inventory _inventory;
        private Action _handler;
        private Transform _holder;
        private string _signature;

        /// <summary>Adds the display holder (under New, not under Closed, so it stays visible while open) and the component to the prefab.</summary>
        public static void PreparePrefab(GameObject clone, bool odin)
        {
            _odinFrame = odin;
            var neu = odin ? clone.transform.Find("New") : null;
            var parent = neu != null ? neu : clone.transform;
            var old = parent.Find(HolderName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            var holder = new GameObject(HolderName);
            holder.layer = clone.layer;
            holder.transform.SetParent(parent, false);
            if (neu != null)
            {
                // Make the holder's axes match the shelf root and its units metres, undoing New's rotation and 0.9 scale.
                holder.transform.localRotation = Quaternion.Inverse(neu.localRotation);
                var s = neu.localScale;
                holder.transform.localScale = new Vector3(Inv(s.x), Inv(s.y), Inv(s.z));
                holder.transform.localPosition = Vector3.zero;
            }
            if (clone.GetComponent<PotionShelfDisplay>() == null) clone.AddComponent<PotionShelfDisplay>();
        }

        private static float Inv(float s) => Mathf.Abs(s) < 1e-5f ? 1f : 1f / s;

        private void Awake()
        {
            try
            {
                _container = GetComponent<Container>();
                Live.Add(this);
                Hook();
                Refresh();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Potion Shelf display Awake failed (ignored): {e}"); }
        }

        private void OnDestroy()
        {
            try
            {
                Live.Remove(this);
                if (_inventory != null && _handler != null) _inventory.m_onChanged -= _handler;
            }
            catch (Exception) { }
        }

        private void Hook()
        {
            if (_container == null) return;
            var inv = _container.GetInventory();
            if (inv == null || ReferenceEquals(inv, _inventory)) return;
            if (_inventory != null && _handler != null) _inventory.m_onChanged -= _handler;
            _inventory = inv;
            _handler = OnChanged;
            inv.m_onChanged += _handler;
        }

        private void OnChanged()
        {
            try { Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Potion Shelf display refresh failed: {e.Message}"); }
        }

        internal void RefreshFromLoad()
        {
            try { Hook(); Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Potion Shelf display load refresh failed: {e.Message}"); }
        }

        internal static void RefreshAll()
        {
            foreach (var d in Live.ToArray())
            {
                if (d == null) continue;
                d._signature = null;
                d.OnChanged();
            }
        }

        private Transform Holder()
        {
            if (_holder != null) return _holder;
            var neu = transform.Find("New");
            var parent = neu != null ? neu : transform;
            _holder = parent.Find(HolderName);
            if (_holder == null)
            {
                var h = new GameObject(HolderName);
                h.layer = gameObject.layer;
                h.transform.SetParent(parent, false);
                if (neu != null)
                {
                    h.transform.localRotation = Quaternion.Inverse(neu.localRotation);
                    var s = neu.localScale;
                    h.transform.localScale = new Vector3(Inv(s.x), Inv(s.y), Inv(s.z));
                }
                _holder = h.transform;
            }
            return _holder;
        }

        private void Clear(Transform holder)
        {
            for (int i = holder.childCount - 1; i >= 0; i--)
            {
                var c = holder.GetChild(i);
                c.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(c.gameObject);
            }
        }

        private void Refresh()
        {
            if (_container == null) _container = GetComponent<Container>();
            if (_container == null) return;
            Hook();
            var holder = Holder();
            if (holder == null) return;

            bool show = Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value;
            float mul = Plugin.VisualScale != null ? Mathf.Clamp(Plugin.VisualScale.Value, 0.2f, 3f) : 1f;
            var stacks = new List<ItemDrop.ItemData>();
            if (show && _inventory != null)
            {
                foreach (var it in _inventory.GetAllItems()) if (it != null) stacks.Add(it);
                stacks.Sort((a, b) => a.m_gridPos.y != b.m_gridPos.y ? a.m_gridPos.y.CompareTo(b.m_gridPos.y) : a.m_gridPos.x.CompareTo(b.m_gridPos.x));
                if (stacks.Count > MaxBottles) stacks.RemoveRange(MaxBottles, stacks.Count - MaxBottles);
            }
            string sig = mul.ToString("0.###") + "|" + string.Join(",", stacks.Select(s => BarrelLookup.ItemPrefabName(s) ?? "?"));
            if (sig == _signature) return;
            _signature = sig;
            Clear(holder);
            if (stacks.Count == 0) return;

            // Surface: Odin frame uses measured values; fallback chest puts bottles on top of its bounds.
            float shelfY = ShelfY, shelfZ = ShelfZ;
            if (!_odinFrame && Visuals.TryGetBounds(gameObject, out var wb))
            {
                var lb = transform.InverseTransformPoint(wb.center);
                shelfY = transform.InverseTransformPoint(new Vector3(wb.center.x, wb.max.y, wb.center.z)).y;
                shelfZ = lb.z;
            }

            float spacing = (HalfSpan * 2f) / MaxBottles;
            for (int i = 0; i < stacks.Count; i++)
            {
                try
                {
                    var prefab = stacks[i].m_dropPrefab;
                    if (prefab == null && ObjectDB.instance != null)
                        prefab = ObjectDB.instance.GetItemPrefab(BarrelLookup.ItemPrefabName(stacks[i]) ?? "");
                    if (prefab == null) continue;
                    PlaceBottle(prefab, holder, -HalfSpan + spacing * (i + 0.5f), shelfY, shelfZ, mul, i);
                }
                catch (Exception e) { Plugin.Log?.LogWarning($"Potion Shelf: could not show bottle {i}: {e.Message}"); }
            }
        }

        private void PlaceBottle(GameObject prefab, Transform holder, float x, float shelfY, float z, float mul, int index)
        {
            var vis = Visuals.MakeVisual(prefab, holder);
            if (vis == null) return;
            vis.name = "sb_potion_visual";
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;
            var toHolder = holder.worldToLocalMatrix;
            if (!Visuals.TryGetLocalBounds(vis, toHolder, out var b))
            {
                UnityEngine.Object.Destroy(vis);
                return;
            }
            // Stand it up if the prefab lies on its side: put the longest axis vertical.
            int tall = b.size.y >= b.size.x && b.size.y >= b.size.z ? 1 : (b.size.x >= b.size.z ? 0 : 2);
            if (tall == 0) vis.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            else if (tall == 2) vis.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            if (tall != 1 && !Visuals.TryGetLocalBounds(vis, toHolder, out b)) { UnityEngine.Object.Destroy(vis); return; }

            float width = Mathf.Max(b.size.x, b.size.z);
            float scale = 1f;
            if (width > 1e-4f) scale = Mathf.Min(scale, MaxWidth / width);
            if (b.size.y > 1e-4f) scale = Mathf.Min(scale, MaxHeight / b.size.y);
            scale *= mul;
            vis.transform.localScale = vis.transform.localScale * scale;

            float yaw = ((index * 47) % 23) - 11; // -11..+11 degrees, fixed per slot so it doesn't jump on refresh
            vis.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * vis.transform.localRotation;

            if (!Visuals.TryGetLocalBounds(vis, toHolder, out b)) { UnityEngine.Object.Destroy(vis); return; }
            vis.transform.localPosition += new Vector3(x - b.center.x, shelfY - b.min.y, z - b.center.z);
        }
    }

    [HarmonyPatch(typeof(Container), "Awake")]
    internal static class PotionShelf_Container_Awake
    {
        private static void Postfix(Container __instance)
        {
            try
            {
                var d = __instance != null ? __instance.GetComponent<PotionShelfDisplay>() : null;
                if (d != null) d.RefreshFromLoad();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Potion Shelf Container.Awake postfix failed (ignored): {e}"); }
        }
    }

    [HarmonyPatch(typeof(Container), "Load")] // private bool Container.Load() in Valheim 1.0
    internal static class PotionShelf_Container_Load
    {
        private static void Postfix(Container __instance)
        {
            try
            {
                var d = __instance != null ? __instance.GetComponent<PotionShelfDisplay>() : null;
                if (d != null) d.RefreshFromLoad();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Potion Shelf Container.Load postfix failed (ignored): {e}"); }
        }
    }
}
