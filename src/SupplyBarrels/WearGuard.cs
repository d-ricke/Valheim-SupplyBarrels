using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>
    /// Valheim 1.0 WearNTear caches child MeshRenderer / SkinnedMeshRenderer instances in Awake
    /// (<c>m_renderers</c>). <c>UpdateBiome</c> then reads <c>renderer.bounds</c> with no destroyed-object
    /// check. SupplyBarrels rebuilds fills, stencil labels, liquid surfaces and display children on
    /// placed pieces, which can destroy those cached Renderers and leave stale references.
    /// </summary>
    internal static class WearGuard
    {
        private static readonly AccessTools.FieldRef<WearNTear, List<Renderer>> RenderersRef = BindRenderers();
        private static readonly AccessTools.FieldRef<WearNTear, List<Renderer>> NonSolidRef = BindNonSolid();

        private static AccessTools.FieldRef<WearNTear, List<Renderer>> BindRenderers()
        {
            try { return AccessTools.FieldRefAccess<WearNTear, List<Renderer>>("m_renderers"); }
            catch (Exception) { return null; }
        }

        private static AccessTools.FieldRef<WearNTear, List<Renderer>> BindNonSolid()
        {
            try { return AccessTools.FieldRefAccess<WearNTear, List<Renderer>>("m_nonSolidRenderers"); }
            catch (Exception) { return null; }
        }

        private static List<Renderer> GetRenderers(WearNTear wnt)
        {
            if (wnt == null) return null;
            try
            {
                if (RenderersRef != null) return RenderersRef(wnt);
                return wnt.m_renderers;
            }
            catch (Exception) { return null; }
        }

        private static void SetRenderers(WearNTear wnt, List<Renderer> list)
        {
            if (wnt == null) return;
            if (RenderersRef != null) { RenderersRef(wnt) = list; return; }
            wnt.m_renderers = list;
        }

        private static List<Renderer> GetNonSolid(WearNTear wnt)
        {
            if (wnt == null) return null;
            try
            {
                if (NonSolidRef != null) return NonSolidRef(wnt);
                return wnt.m_nonSolidRenderers;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Rebuilds WearNTear's renderer cache from the current child Mesh/SkinnedMesh renderers.
        /// No-op on prefabs whose WearNTear.Awake has not cached yet.
        /// </summary>
        internal static void Sync(GameObject go)
        {
            if (go == null) return;
            try
            {
                var wnt = go.GetComponent<WearNTear>();
                if (wnt == null) wnt = go.GetComponentInParent<WearNTear>();
                Sync(wnt);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogDebug($"SupplyBarrels: WearNTear renderer sync failed on {go.name}: {e.Message}");
            }
        }

        internal static void Sync(WearNTear wnt)
        {
            if (wnt == null) return;
            try
            {
                var current = GetRenderers(wnt);
                // Prefab clones have not run Awake yet; leave the cache unset so Awake collects the final children.
                if (current == null) return;
                SetRenderers(wnt, Collect(wnt.gameObject));
                PruneDestroyed(GetNonSolid(wnt));
            }
            catch (Exception e)
            {
                Plugin.Log?.LogDebug($"SupplyBarrels: WearNTear renderer sync failed: {e.Message}");
            }
        }

        /// <summary>True when the cached list still holds a destroyed Unity Renderer.</summary>
        internal static bool HasDestroyedRenderers(WearNTear wnt)
        {
            var list = GetRenderers(wnt);
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
                if (list[i] == null) return true;
            return false;
        }

        internal static void PruneDestroyed(WearNTear wnt)
        {
            PruneDestroyed(GetRenderers(wnt));
            PruneDestroyed(GetNonSolid(wnt));
        }

        private static void PruneDestroyed(List<Renderer> list)
        {
            if (list == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] == null) list.RemoveAt(i);
        }

        /// <summary>Same set WearNTear.GetHighlightRenderers collects: MeshRenderer + SkinnedMeshRenderer, including inactive.</summary>
        private static List<Renderer> Collect(GameObject go)
        {
            var list = new List<Renderer>();
            if (go == null) return list;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                if (r != null) list.Add(r);
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r != null) list.Add(r);
            return list;
        }
    }

    /// <summary>
    /// Safety net: if a WearNTear cache still holds destroyed Renderers when UpdateBiome runs,
    /// rebuild the cache from the live children before vanilla reads renderer.bounds.
    /// </summary>
    [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.UpdateBiome))]
    internal static class WearNTear_UpdateBiome_Patch
    {
        private static void Prefix(WearNTear __instance)
        {
            try
            {
                if (__instance == null) return;
                if (WearGuard.HasDestroyedRenderers(__instance))
                    WearGuard.Sync(__instance);
                else
                    WearGuard.PruneDestroyed(__instance);
            }
            catch (Exception) { }
        }
    }
}
