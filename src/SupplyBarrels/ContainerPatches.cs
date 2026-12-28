using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// Valheim 1.0 made Inventory.m_width / m_height private, so writes go through Harmony field refs.
    /// Reads use the public GetWidth()/GetHeight().
    /// </summary>
    internal static class InvFields
    {
        private static AccessTools.FieldRef<Inventory, int> _width;
        private static AccessTools.FieldRef<Inventory, int> _height;
        private static bool _failed;

        private static bool Init()
        {
            if (_failed) return false;
            if (_width != null && _height != null) return true;
            try
            {
                _width = AccessTools.FieldRefAccess<Inventory, int>("m_width");
                _height = AccessTools.FieldRefAccess<Inventory, int>("m_height");
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                Plugin.Log?.LogError($"SupplyBarrels: cannot access Inventory.m_width/m_height: {e.Message}");
                return false;
            }
        }

        public static void SetSize(Inventory inv, int w, int h)
        {
            if (inv == null || !Init()) return;
            _width(inv) = w;
            _height(inv) = h;
        }
    }

    internal static class BarrelLookup
    {
        private static readonly ConditionalWeakTable<Inventory, BarrelRuntime> Known = new ConditionalWeakTable<Inventory, BarrelRuntime>();
        private static readonly ConditionalWeakTable<Inventory, object> NotOurs = new ConditionalWeakTable<Inventory, object>();
        private static readonly object Marker = new object();

        public static string PrefabNameOf(Component c)
        {
            if (c == null) return null;
            var nview = c.GetComponent<ZNetView>();
            if (nview != null)
            {
                try
                {
                    // ZNetView.GetPrefabName() is private in Valheim 1.0; it just returns Utils.GetPrefabName(gameObject).
                    var n = Utils.GetPrefabName(nview.gameObject);
                    if (!string.IsNullOrEmpty(n)) return n;
                }
                catch (Exception) { }
            }
            return c.gameObject.name.Replace("(Clone)", "").Trim();
        }

        public static BarrelRuntime ForContainer(Container container)
        {
            if (container == null) return null;
            var name = PrefabNameOf(container);
            if (name != null && Plugin.BarrelsByPrefab.TryGetValue(name, out var rt)) return rt;
            return null;
        }

        public static void Register(Inventory inv, BarrelRuntime rt)
        {
            if (inv == null || rt == null) return;
            NotOurs.Remove(inv);
            Known.Remove(inv);
            Known.Add(inv, rt);
        }

        public static BarrelRuntime ForInventory(Inventory inv)
        {
            if (inv == null || Plugin.BarrelsByPrefab.Count == 0) return null;
            if (Known.TryGetValue(inv, out var rt)) return rt;
            if (NotOurs.TryGetValue(inv, out _)) return null;

            // Player inventories are never ours. Answer without scanning every Container on each
            // pickup / Craft From Containers pull, and remember it.
            if (IsPlayerInventory(inv))
            {
                NotOurs.Add(inv, Marker);
                return null;
            }

            foreach (var c in UnityEngine.Resources.FindObjectsOfTypeAll<Container>())
            {
                if (c == null) continue;
                Inventory ci;
                try { ci = c.GetInventory(); } catch (Exception) { continue; }
                if (!ReferenceEquals(ci, inv)) continue;
                var name = PrefabNameOf(c);
                if (!string.IsNullOrEmpty(name) && Plugin.BarrelsByPrefab.TryGetValue(name, out var found))
                {
                    Register(inv, found);
                    return found;
                }
                // A named foreign container will not become ours later. An sb_*
                // piece can be registered after the first lookup, and a container
                // that is not in the scene yet must be scanned again, so neither
                // miss is cached.
                if (!string.IsNullOrEmpty(name) && !name.StartsWith("sb_", StringComparison.Ordinal))
                    NotOurs.Add(inv, Marker);
                return null;
            }
            return null;
        }

        private static bool IsPlayerInventory(Inventory inv)
        {
            try
            {
                var local = Player.m_localPlayer;
                if (local != null && ReferenceEquals(local.GetInventory(), inv)) return true;
                var players = Player.GetAllPlayers();
                if (players != null)
                {
                    for (int i = 0; i < players.Count; i++)
                    {
                        var p = players[i];
                        if (p != null && ReferenceEquals(p.GetInventory(), inv)) return true;
                    }
                }
            }
            catch (Exception) { }
            return false;
        }

        /// <summary>Sets container.m_width on the sb_* container that owns this inventory, if it is narrower.</summary>
        public static void WidenContainer(Inventory inv, int w)
        {
            foreach (var c in UnityEngine.Resources.FindObjectsOfTypeAll<Container>())
            {
                if (c == null) continue;
                Inventory ci;
                try { ci = c.GetInventory(); } catch (Exception) { continue; }
                if (!ReferenceEquals(ci, inv)) continue;
                if (ForContainer(c) != null && c.m_width < w) c.m_width = w;
                return;
            }
        }

        public static string ItemPrefabName(ItemDrop.ItemData item)
        {
            if (item == null) return null;
            if (item.m_dropPrefab != null) return item.m_dropPrefab.name;
            if (ObjectDB.instance != null && item.m_shared != null)
            {
                var go = ObjectDB.instance.GetItemPrefab(item.m_shared.m_name);
                if (go != null) return go.name;
            }
            return item.m_shared?.m_name;
        }
    }

    internal static class ContainerSize
    {
        public static int WidthOf(BarrelRuntime rt) => Plugin.ColumnsOf(rt);
        public static int HeightOf(BarrelRuntime rt) => Plugin.RowsOf(rt);

        public static void UpdateLive()
        {
            foreach (var c in UnityEngine.Resources.FindObjectsOfTypeAll<Container>())
            {
                if (c == null) continue;
                var rt = BarrelLookup.ForContainer(c);
                if (rt == null) continue;
                int w = WidthOf(rt), h = HeightOf(rt);
                FitSaved(c, ref w, ref h);
                c.m_width = w;
                c.m_height = h;
                var inv = c.GetInventory();
                InvFields.SetSize(inv, w, h);
            }
        }

        public static void FitSaved(Container c, ref int w, ref int h)
        {
            try
            {
                var inv = c.GetInventory();
                if (inv == null) return;
                foreach (var item in inv.GetAllItems())
                {
                    if (item == null) continue;
                    if (item.m_gridPos.x + 1 > w) w = item.m_gridPos.x + 1;
                    if (item.m_gridPos.y + 1 > h) h = item.m_gridPos.y + 1;
                }
            }
            catch (Exception) { }
        }

        /// <summary>Container.Awake is private in Valheim 1.0. Called from ContainerLifecycle.</summary>
        internal static void ApplyAwakePrefix(Container instance)
        {
            try
            {
                var rt = BarrelLookup.ForContainer(instance);
                if (rt == null) return;
                instance.m_width = WidthOf(rt);
                instance.m_height = HeightOf(rt);
                instance.m_name = rt.Def.DisplayName;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"SupplyBarrels: Container.Awake prefix failed (ignored): {e}");
            }
        }

        /// <summary>Called from ContainerLifecycle after the original Container.Awake.</summary>
        internal static void ApplyAwakePostfix(Container instance)
        {
            try
            {
                var rt = BarrelLookup.ForContainer(instance);
                if (rt == null) return;
                var inv = instance.GetInventory();
                if (inv == null) return;
                BarrelLookup.Register(inv, rt);
                int w = WidthOf(rt), h = HeightOf(rt);
                FitSaved(instance, ref w, ref h);
                if (w != inv.GetWidth() || h != inv.GetHeight())
                {
                    instance.m_width = w;
                    instance.m_height = h;
                    InvFields.SetSize(inv, w, h);
                }
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"SupplyBarrels: Container.Awake postfix failed (ignored): {e}");
            }
        }
    }

    internal static class Restrictions
    {
        private static int _loadingDepth;

        /// <summary>
        /// Returns false when the item is not allowed in one of our barrels.
        /// An error before the barrel is identified still allows the item, so a
        /// check failure cannot block every inventory. An error after the barrel
        /// is identified rejects the item.
        /// </summary>
        public static bool Allowed(Inventory inv, ItemDrop.ItemData item, bool notify)
        {
            BarrelRuntime rt = null;
            try
            {
                if (_loadingDepth > 0 || inv == null || item == null) return true;
                rt = BarrelLookup.ForInventory(inv);
                if (rt == null) return true;
                if (rt.Def.IsSupplyBarrel)
                {
                    Plugin.RefreshAllowed(rt);
                    if (DynamicBarrel.SupplyAllowed(inv, item, out var why)) return true;
                    if (notify) NotifyText(why);
                    return false;
                }
                if (rt.Def.IsEggCrate)
                {
                    if (EggCrate.Allowed(rt, item)) return true;
                    if (notify) Notify(item, rt);
                    return false;
                }
                if (rt.Def.IsIngotPallet)
                {
                    if (IngotPallet.Allowed(rt, item)) return true;
                    if (notify) Notify(item, rt);
                    return false;
                }
                if (rt.Def.IsArrowQuiver)
                {
                    if (WallQuiver.Allowed(rt, item)) return true;
                    if (notify) Notify(item, rt);
                    return false;
                }
                if (rt.Def.IsWeaponRack)
                {
                    if (WeaponRacks.Allowed(rt, item)) return true;
                    if (notify) Notify(item, rt);
                    return false;
                }
                if (rt.Def.IsBanquetTable)
                {
                    if (BanquetTables.Allowed(rt, item)) return true;
                    if (notify) Notify(item, rt);
                    return false;
                }
                Plugin.RefreshAllowed(rt);
                if (rt.AllowedSet.Count == 0) return true;
                var name = BarrelLookup.ItemPrefabName(item);
                if (name != null && rt.AllowedSet.Contains(name)) return true;
                if (notify) Notify(item, rt);
                return false;
            }
            catch (Exception e)
            {
                if (rt != null)
                {
                    Plugin.Log?.LogError($"SupplyBarrels: restriction check failed on {rt.Def.DisplayName}; rejecting item: {e}");
                    return false;
                }
                Plugin.Log?.LogError($"SupplyBarrels: restriction check failed; allowing item: {e}");
                return true;
            }
        }

        /// <summary>
        /// Shows the "cannot be stored" message. Kept in its own method so a missing/changed game method
        /// (e.g. Valheim 1.0's Character.Message signature change) is caught here and never escapes into Inventory.AddItem/Load.
        /// </summary>
        private static void NotifyText(string text)
        {
            try
            {
                if (Player.m_localPlayer == null || MessageHud.instance == null || string.IsNullOrEmpty(text)) return;
                MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, text);
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"SupplyBarrels: could not show restriction message: {e.Message}"); }
        }

        private static void Notify(ItemDrop.ItemData item, BarrelRuntime rt)
        {
            try
            {
                if (Player.m_localPlayer == null) return;
                var hud = MessageHud.instance;
                if (hud == null) return;
                string itemName = item.m_shared?.m_name ?? "";
                if (Localization.instance != null) itemName = Localization.instance.Localize(itemName);
                // Valheim 1.0: MessageHud.ShowMessage(MessageType type, string text, int amount = 0, Sprite icon = null, bool showDespiteHiddenHUD = false, bool log = true)
                string text = rt.Def.IsEggCrate
                    ? "Egg Crate only accepts eggs"
                    : rt.Def.IsIngotPallet
                    ? "Ingot Pallet only accepts metal ingots"
                    : rt.Def.IsArrowQuiver
                    ? $"{rt.Def.DisplayName} only accepts arrows and bolts"
                    : rt.Def.IsWeaponRack
                    ? $"{rt.Def.DisplayName} only accepts weapons and tools"
                    : rt.Def.Prefab == StoneRoundTable.Prefab
                    ? $"{rt.Def.DisplayName} only accepts weapons"
                    : rt.Def.IsBanquetTable
                    ? $"{itemName} cannot be placed on the {rt.Def.DisplayName}"
                    : $"{itemName} cannot be stored in the {rt.Def.DisplayName}";
                hud.ShowMessage(MessageHud.MessageType.Center, text);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"SupplyBarrels: could not show restriction message: {e.Message}");
            }
        }

        [HarmonyPatch]
        private static class Inventory_Load
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                return AccessTools.GetDeclaredMethods(typeof(Inventory))
                    .Where(m => m.Name == nameof(Inventory.Load));
            }
            private static void Prefix() { try { _loadingDepth++; } catch (Exception) { } }
            private static void Finalizer() { try { if (_loadingDepth > 0) _loadingDepth--; } catch (Exception) { } }
        }

        /// <summary>
        /// Safe column load: Valheim 1.0's Inventory.Load adds each saved item through the private
        /// AddItem(ItemDrop.ItemData, int amount, int x, int y, bool skipValidPositionCheck), which rejects
        /// x >= m_width (rows past m_height are kept because Load passes skipValidPositionCheck = true).
        /// If a peer's synced Columns value is narrower than the one the items were stored with, widen our
        /// sb_* container to fit the saved item before that check, so nothing stored is dropped.
        /// </summary>
        [HarmonyPatch]
        private static class Inventory_AddItemAtPosition_Load
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                return AccessTools.GetDeclaredMethods(typeof(Inventory))
                    .Where(m => m.Name == nameof(Inventory.AddItem)
                             && m.GetParameters().Any(p => p.ParameterType == typeof(bool))
                             && m.GetParameters()[0].ParameterType == typeof(ItemDrop.ItemData)
                             && m.GetParameters()[2].ParameterType == typeof(int)
                             && m.GetParameters()[4].ParameterType == typeof(bool));
            }
            // Valheim 1.0: private bool AddItem(ItemDrop.ItemData item, int amount, int x, int y, bool skipValidPositionCheck = false)
            private static void Prefix(Inventory __instance, int x)
            {
                try
                {
                    if (_loadingDepth <= 0 || __instance == null || x < 0) return;
                    if (x < __instance.GetWidth()) return;
                    if (BarrelLookup.ForInventory(__instance) == null) return;
                    int w = x + 1;
                    InvFields.SetSize(__instance, w, __instance.GetHeight());
                    BarrelLookup.WidenContainer(__instance, w);
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogError($"SupplyBarrels: saved-item column widen failed (ignored): {e}");
                }
            }
        }

        [HarmonyPatch]
        private static class Inventory_CanAddItem
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                return AccessTools.GetDeclaredMethods(typeof(Inventory))
                    .Where(m => m.Name == nameof(Inventory.CanAddItem)
                             && m.ReturnType == typeof(bool)
                             && m.GetParameters().Length >= 1
                             && m.GetParameters()[0].ParameterType == typeof(ItemDrop.ItemData));
            }
            private static void Postfix(Inventory __instance, [HarmonyArgument(0)] ItemDrop.ItemData item, ref bool __result)
            {
                try
                {
                    if (__result && !Allowed(__instance, item, false)) __result = false;
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogError($"SupplyBarrels: Inventory.CanAddItem postfix failed (ignored): {e}");
                }
            }
        }

        [HarmonyPatch]
        private static class Inventory_AddItem
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                return AccessTools.GetDeclaredMethods(typeof(Inventory))
                    .Where(m => m.Name == nameof(Inventory.AddItem)
                             && m.ReturnType == typeof(bool)
                             && m.GetParameters().Length >= 1
                             && m.GetParameters()[0].ParameterType == typeof(ItemDrop.ItemData));
            }
            private static bool Prefix(Inventory __instance, [HarmonyArgument(0)] ItemDrop.ItemData item, ref bool __result)
            {
                try
                {
                    if (Allowed(__instance, item, true)) return true;
                    __result = false;
                    return false;
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogError($"SupplyBarrels: Inventory.AddItem prefix failed; running original: {e}");
                    return true;
                }
            }
        }

        [HarmonyPatch]
        private static class Inventory_MoveItemToThis
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                return AccessTools.GetDeclaredMethods(typeof(Inventory))
                    .Where(m => m.Name == nameof(Inventory.MoveItemToThis)
                             && m.GetParameters().Length >= 2
                             && m.GetParameters()[0].ParameterType == typeof(Inventory)
                             && m.GetParameters()[1].ParameterType == typeof(ItemDrop.ItemData));
            }
            private static bool Prefix(Inventory __instance, [HarmonyArgument(1)] ItemDrop.ItemData item)
            {
                try
                {
                    return Allowed(__instance, item, true);
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogError($"SupplyBarrels: Inventory.MoveItemToThis prefix failed; running original: {e}");
                    return true;
                }
            }
        }

        [HarmonyPatch]
        private static class InventoryGrid_DropItem
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                return AccessTools.GetDeclaredMethods(typeof(InventoryGrid))
                    .Where(m => m.Name == nameof(InventoryGrid.DropItem)
                             && m.GetParameters().Any(p => p.ParameterType == typeof(Inventory))
                             && m.GetParameters().Any(p => p.ParameterType == typeof(ItemDrop.ItemData))
                             && m.GetParameters().Any(p => p.ParameterType == typeof(Vector2i)));
            }
            // Valheim 1.0: public bool InventoryGrid.DropItem(Inventory fromInventory, ItemDrop.ItemData item, int amount, Vector2i pos)
            // Parameters bind by name; 'amount' is intentionally not used.
            private static bool Prefix(InventoryGrid __instance, Inventory fromInventory, ItemDrop.ItemData item, Vector2i pos)
            {
                try
                {
                    if (__instance == null) return true;
                    var target = __instance.GetInventory(); // m_inventory is private in Valheim 1.0
                    if (target == null || item == null) return true;
                    if (!Allowed(target, item, true)) return false;
                    var itemAt = target.GetItemAt(pos.x, pos.y);
                    bool swap = itemAt != null && itemAt != item && itemAt.m_shared != null && item.m_shared != null &&
                                (itemAt.m_shared.m_name != item.m_shared.m_name ||
                                 (item.m_shared.m_maxQuality > 1 && itemAt.m_quality != item.m_quality) ||
                                 itemAt.m_shared.m_maxStackSize == 1) &&
                                item.m_stack > 0;
                    if (swap && fromInventory != null && !Allowed(fromInventory, itemAt, true)) return false;
                    return true;
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogError($"SupplyBarrels: InventoryGrid.DropItem prefix failed; running original: {e}");
                    return true;
                }
            }
        }
    }
}
