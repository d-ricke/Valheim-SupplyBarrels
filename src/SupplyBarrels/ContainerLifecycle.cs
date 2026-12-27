using System;
using HarmonyLib;

namespace SupplyBarrels
{
    /// <summary>
    /// Single Container.Awake / Container.Load dispatcher. Size is applied first, then every display
    /// piece refreshes from the loaded inventory. Replaces the previous seven patch pairs.
    /// </summary>
    internal static class ContainerLifecycle
    {
        internal static void RefreshDisplays(Container container)
        {
            if (container == null) return;
            try { container.GetComponent<PotionShelfDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Potion Shelf display refresh failed (ignored): {e}"); }
            try { container.GetComponent<BanquetTableVisuals>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Banquet table display refresh failed (ignored): {e}"); }
            try { container.GetComponent<BronzeWoodHolderDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Wood Holder display refresh failed (ignored): {e}"); }
            try { container.GetComponent<WeaponRackDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Weapon rack display refresh failed (ignored): {e}"); }
            try { container.GetComponent<WallQuiverDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Wall Arrow Rack display refresh failed (ignored): {e}"); }
            try { container.GetComponent<IngotPalletDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Ingot Pallet display refresh failed (ignored): {e}"); }
            try { container.GetComponent<EggCrateDisplay>()?.RefreshFromLoad(); }
            catch (Exception e) { Plugin.Log?.LogError($"Egg Crate display refresh failed (ignored): {e}"); }
        }

        [HarmonyPatch(typeof(Container), "Awake")]
        private static class Container_Awake
        {
            private static void Prefix(Container __instance)
            {
                ContainerSize.ApplyAwakePrefix(__instance);
            }

            private static void Postfix(Container __instance)
            {
                ContainerSize.ApplyAwakePostfix(__instance);
                RefreshDisplays(__instance);
            }
        }

        [HarmonyPatch(typeof(Container), "Load")]
        private static class Container_Load
        {
            private static void Postfix(Container __instance)
            {
                RefreshDisplays(__instance);
            }
        }
    }
}
