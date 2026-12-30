using System;
using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace SupplyBarrels
{
    /// <summary>One of the two weapon/tool racks: prefab name, display name, grid, recipe and wall/standing kind.</summary>
    internal sealed class WeaponRackDef
    {
        public string Prefab;
        public string DisplayName;
        public bool Wall;
        public int Columns;
        public int Rows;
        public string Costs;
        public string Description;
        public int Slots => Columns * Rows;
    }

    /// <summary>
    /// Weapon &amp; Tool Racks:
    ///  - Wall Weapon Rack (sb_weapon_rack_wall): wall-mounted Norse timber rack with forged-iron straps and pegs,
    ///    6 upright slots (6x1). Wall backplate at local z = 0, the rack projects toward local -Z (the room side when
    ///    the player faces the wall while placing).
    ///  - Standing Weapon Rack (sb_weapon_rack_standing): freestanding double-sided Norse A-frame, 8 slots (4x2):
    ///    slots 0-3 on the front (+Z), slots 4-7 on the back (-Z).
    /// Both store any normal weapon, torch or tool and show each stored item's real model in its own slot
    /// (inventory slot i -> rack slot i; stacked duplicates spill into open slots from the last slot backwards).
    /// Built on a stripped piece_chest_wood clone so they keep Piece, WearNTear, ZNetView and Container. Comfort 0.
    /// </summary>
    internal static class WeaponRacks
    {
        public const string WallPrefab = "sb_weapon_rack_wall";
        public const string StandingPrefab = "sb_weapon_rack_standing";
        public const string AutoAllowed = "auto";

        public const string FrameName = "sb_weapon_rack_frame";
        public const string ColliderName = "sb_weapon_rack_colliders";
        public const string HolderName = "sb_weapon_rack_display";

        public static readonly List<WeaponRackDef> Defs = new List<WeaponRackDef>
        {
            new WeaponRackDef
            {
                Prefab = WallPrefab, DisplayName = "Wall Weapon Rack", Wall = true, Columns = 6, Rows = 1,
                Costs = "FineWood:6:True,Wood:4:True",
                Description = "A wall-mounted timber and forged-iron slotted rack with 6 head-rest slots for weapons and tools.",
            },
            new WeaponRackDef
            {
                Prefab = StandingPrefab, DisplayName = "Standing Weapon Rack", Wall = false, Columns = 4, Rows = 2,
                Costs = "FineWood:8:True,Wood:6:True",
                Description = "A freestanding two-sided timber and forged-iron A-frame slotted rack with 4 staggered head-rest slots on each side for weapons and tools.",
            },
        };

        public static WeaponRackDef DefOf(string prefab)
        {
            foreach (var d in Defs) if (d.Prefab == prefab) return d;
            return null;
        }

        public static WeaponRackDef DefOf(BarrelRuntime rt) => rt?.Def != null ? DefOf(rt.Def.Prefab) : null;
        public static bool IsRack(BarrelRuntime rt) => DefOf(rt) != null;

        public static List<BarrelDef> MakeDefs()
        {
            var list = new List<BarrelDef>();
            foreach (var d in Defs)
                list.Add(new BarrelDef
                {
                    Prefab = d.Prefab, DisplayName = d.DisplayName, Item = AutoAllowed, ItemAmount = 0,
                    Kind = PieceKind.WeaponRack, DefaultCosts = d.Costs, DefaultColumns = d.Columns, DefaultRows = d.Rows,
                });
            return list;
        }

        // ------------------------------------------------------------------ allowed items

        private static readonly string[] NameWords =
        {
            "pickaxe", "hammer", "hoe", "cultivator", "knife", "butcher", "scythe", "sickle", "pitchfork", "fishingrod",
            "fishing_rod", "spear", "atgeir", "polearm", "halberd", "bow", "crossbow", "staff", "sword", "axe",
            "mace", "club", "torch", "dagger", "sledge", "battleaxe",
        };

        public static bool IsAuto(string raw)
        {
            var t = (raw ?? "").Trim();
            return t.Length == 0 || t == "*" || t.Equals(AutoAllowed, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Any normal weapon, torch or tool by item type (incl. atgeirs), plus name-matched tools/weapons. Excludes shields.</summary>
        public static bool IsWeaponOrTool(ItemDrop.ItemData item)
        {
            if (item?.m_shared == null) return false;
            var t = item.m_shared.m_itemType;
            if (t == ItemDrop.ItemData.ItemType.Shield) return false;
            if (t == ItemDrop.ItemData.ItemType.OneHandedWeapon || t == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                || t == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft || t == ItemDrop.ItemData.ItemType.Bow
                || t == ItemDrop.ItemData.ItemType.Torch
                || t == ItemDrop.ItemData.ItemType.Tool || t == ItemDrop.ItemData.ItemType.Attach_Atgeir)
                return true;
            if (t == ItemDrop.ItemData.ItemType.Ammo || t == ItemDrop.ItemData.ItemType.AmmoNonEquipable
                || t == ItemDrop.ItemData.ItemType.Material || t == ItemDrop.ItemData.ItemType.Consumable
                || t == ItemDrop.ItemData.ItemType.Trophy || t == ItemDrop.ItemData.ItemType.Fish)
                return false;
            string prefab = BarrelLookup.ItemPrefabName(item) ?? "";
            string shared = item.m_shared.m_name ?? "";
            foreach (var k in NameWords)
                if (prefab.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0 || shared.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        /// <summary>"auto" (or empty / "*"): any weapon/tool; otherwise a comma-separated list of item prefab names.</summary>
        public static bool Allowed(BarrelRuntime rt, ItemDrop.ItemData item)
        {
            string raw = rt?.AllowedItems?.Value ?? AutoAllowed;
            if (IsAuto(raw)) return IsWeaponOrTool(item);
            string name = BarrelLookup.ItemPrefabName(item) ?? "";
            string shared = item?.m_shared?.m_name ?? "";
            foreach (var part in raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string p = part.Trim();
                if (p.Equals(name, StringComparison.OrdinalIgnoreCase) || p.Equals(shared, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ registration

        private static GameObject FindPrefabAsset(string name) => PrefabUtil.FindPrefabAsset(name, true, true);

        public static bool Register(BarrelRuntime rt, bool inMainScene)
        {
            var def = DefOf(rt);
            if (def == null) return false;
            string baseName = "piece_chest_wood";
            GameObject basePrefab = FindPrefabAsset(baseName);
            if (basePrefab == null) { baseName = "piece_chest"; basePrefab = FindPrefabAsset(baseName); }
            if (basePrefab == null)
            {
                if (inMainScene) Plugin.Log?.LogError($"{def.DisplayName}: neither piece_chest_wood nor piece_chest found.");
                return false;
            }

            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(def.Prefab, basePrefab);
            if (clone == null) return false;
            var container = clone.GetComponent<Container>();
            if (container == null)
            {
                Plugin.Log?.LogError($"{baseName} has no Container component; cannot build {def.DisplayName}.");
                return false;
            }
            container.m_width = Plugin.ColumnsOf(rt);
            container.m_height = Plugin.RowsOf(rt);
            container.m_name = def.DisplayName;
            container.m_defaultItems = new DropTable();
            container.m_autoDestroyEmpty = false;

            var piece = clone.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_craftingStation = null;
                piece.m_name = def.DisplayName;
                piece.m_description = def.Description;
                piece.m_enabled = rt.Enabled.Value;
                piece.m_comfort = 0;
                ApplyPlacement(piece, def);
            }

            try { BuildRack(clone, container, def); }
            catch (Exception e) { Plugin.Log?.LogError($"{def.DisplayName}: modelling failed: {e}"); }

            Sprite icon = null;
            try { icon = BarrelIcons.Render(clone, def.DisplayName, def.Wall); }
            catch (Exception e) { Plugin.Log?.LogWarning($"{def.DisplayName}: icon render failed: {e.Message}"); }
            if (icon == null && piece != null) icon = piece.m_icon;
            if (icon != null && piece != null) piece.m_icon = icon;

            if (clone.GetComponent<WeaponRackDisplay>() == null) clone.AddComponent<WeaponRackDisplay>();

            var cfg = new PieceConfig
            {
                Name = def.DisplayName,
                Description = def.Description,
                PieceTable = PieceTables.Hammer,
                Category = Plugin.CategoryOf(rt.Def),
                Icon = icon,
                Enabled = rt.Enabled.Value,
                CraftingStation = CraftingStations.Workbench,
            };
            foreach (var part in def.Costs.Split(','))
            {
                var bits = part.Split(':');
                cfg.AddRequirement(bits[0].Trim(), int.Parse(bits[1].Trim()), true);
            }

            if (!PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg)))
            {
                Plugin.Log?.LogError($"Jotunn refused to add piece {def.Prefab}.");
                return false;
            }
            rt.PrefabObject = clone;
            Plugin.ApplyPieceSettingsSafe(rt);
            var built = clone.GetComponent<Piece>();
            if (built != null)
            {
                var station = FindStation("piece_workbench");
                if (station != null) built.m_craftingStation = station;
                built.m_comfort = 0;
                ApplyPlacement(built, def);
            }

            if (inMainScene)
            {
                try { PieceManager.Instance.RegisterPieceInPieceTable(clone, PieceTables.Hammer, Plugin.CategoryOf(rt.Def)); }
                catch (Exception e) { Plugin.Log?.LogWarning($"Late PieceTable registration note for {def.Prefab}: {e.Message}"); }
            }
            Plugin.Log?.LogInfo($"{def.DisplayName} registered (base: {baseName}, {container.m_width}x{container.m_height}, station piece_workbench, cost {def.Costs}, icon {(icon != null ? "rendered" : "missing")}).");
            return true;
        }

        /// <summary>Wall rack: same wall-placement flags as the Potion Shelf (OdinsFoodBarrels' Spice Shelf). Standing: floor piece.</summary>
        private static void ApplyPlacement(Piece piece, WeaponRackDef def)
        {
            piece.m_groundPiece = false;
            piece.m_groundOnly = false;
            piece.m_cultivatedGroundOnly = false;
            piece.m_inCeilingOnly = false;
            if (def.Wall)
            {
                piece.m_notOnFloor = true;
                piece.m_notOnTiltingSurface = false; // piece_chest_wood sets this; with m_notOnFloor it would reject walls too
                piece.m_noClipping = true;
                piece.m_noInWater = true;
            }
            else
            {
                piece.m_notOnFloor = false;
            }
        }

        private static CraftingStation FindStation(string prefabName) => PrefabUtil.FindStation(prefabName);

        // ------------------------------------------------------------------ prefab build

        private static void BuildRack(GameObject clone, Container container, WeaponRackDef def)
        {
            var root = clone.transform;
            Material src = null, fallback = null;
            int layer = clone.layer;
            string tag = clone.tag;
            bool haveLayer = false;
            foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var mm in r.sharedMaterials ?? new Material[0])
                {
                    if (mm == null || mm.shader == null) continue;
                    if (fallback == null && !mm.shader.name.Contains("Snow")) fallback = mm;
                    if (src == null && mm.shader.name == "Custom/Piece") src = mm;
                }
            }
            if (src == null) src = fallback;
            foreach (var c in clone.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || c.isTrigger) continue;
                layer = c.gameObject.layer;
                tag = c.gameObject.tag;
                haveLayer = true;
                break;
            }
            if (!haveLayer)
            {
                int pieceLayer = LayerMask.NameToLayer("piece");
                if (pieceLayer >= 0) layer = pieceLayer;
            }

            // Strip the wooden chest (same approach as the Wood Holders).
            int hidden = 0;
            foreach (var lg in clone.GetComponentsInChildren<LODGroup>(true)) if (lg != null) lg.enabled = false;
            foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                r.forceRenderingOff = true;
                r.enabled = false;
                hidden++;
            }
            // Destroy (not just disable) the chest's inherited colliders, before our ColliderName boxes are added,
            // so ghost-clipping checks cannot hit them.
            int disabledCols = 0;
            foreach (var c in clone.GetComponentsInChildren<Collider>(true))
            {
                if (c == null) continue;
                UnityEngine.Object.DestroyImmediate(c);
                disabledCols++;
            }
            container.m_open = null;
            container.m_closed = null;
            foreach (var bh in clone.GetComponentsInChildren<Behaviour>(true))
            {
                if (bh == null) continue;
                string tn = bh.GetType().Name;
                if (tn == "Animation" || tn == "Animator") bh.enabled = false;
            }

            var wood = MakeMaterial(src, "wood", "sb_weapon_rack_wood");
            var iron = MakeMaterial(src, "iron", "sb_weapon_rack_iron");

            var frameMesh = def.Wall ? BuildWallMesh() : BuildStandingMesh();
            _meshes.Add(frameMesh);
            var frame = new GameObject(FrameName);
            frame.transform.SetParent(root, false);
            frame.layer = layer;
            frame.AddComponent<MeshFilter>().sharedMesh = frameMesh;
            frame.AddComponent<MeshRenderer>().sharedMaterials = new[] { wood, iron };
            try { frame.tag = tag; } catch (Exception) { }

            var cols = new GameObject(ColliderName);
            cols.transform.SetParent(root, false);
            cols.layer = layer;
            try { cols.tag = tag; } catch (Exception) { }
            if (def.Wall)
            {
                AddBox(cols, new Vector3(0f, WallHeight * 0.5f, -0.035f), new Vector3(WallWidth, WallHeight, 0.07f));   // backplate / rails
                AddBox(cols, new Vector3(0f, 0.66f, -0.15f), new Vector3(WallWidth, 0.10f, 0.20f));                     // upper slotted bar
            }
            else
            {
                AddBox(cols, new Vector3(0f, 0.05f, 0f), new Vector3(StandingWidth, 0.10f, StandingDepth));             // runners
                AddBox(cols, new Vector3(-0.75f, StandingHeight * 0.5f, 0f), new Vector3(0.10f, StandingHeight, 0.56f));
                AddBox(cols, new Vector3(0.75f, StandingHeight * 0.5f, 0f), new Vector3(0.10f, StandingHeight, 0.56f));
                AddBox(cols, new Vector3(0f, 0.93f, 0f), new Vector3(StandingWidth, 0.14f, 0.44f));                     // upper two-sided slotted bar
            }

            var oldHolder = root.Find(HolderName);
            if (oldHolder != null) UnityEngine.Object.DestroyImmediate(oldHolder.gameObject);
            var holder = new GameObject(HolderName);
            holder.layer = layer;
            holder.transform.SetParent(root, false);

            try
            {
                var wnt = clone.GetComponent<WearNTear>();
                if (wnt != null)
                {
                    wnt.m_materialType = WearNTear.MaterialType.Wood;
                    wnt.m_burnable = true;
                    if (def.Wall) wnt.m_noSupportWear = true;
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"{def.DisplayName}: could not set wear type: {e.Message}"); }

            Plugin.Log?.LogInfo($"{def.DisplayName}: hid {hidden} chest renderers, removed {disabledCols} chest colliders; " +
                                $"frame {frameMesh.vertexCount} verts; layer {layer}({LayerMask.LayerToName(layer)}); " +
                                $"wood {(wood != null && wood.shader != null ? wood.shader.name : "none")}.");
        }

        private static void AddBox(GameObject parent, Vector3 center, Vector3 size)
        {
            var bc = parent.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
            bc.isTrigger = false;
        }

        // ------------------------------------------------------------------ dimensions

        public const float WallWidth = 1.55f;
        public const float WallHeight = 0.78f;
        public const float WallDepth = 0.24f;
        public const float WallSlotSpacing = 0.24f;
        public const float StandingWidth = 1.60f;
        public const float StandingDepth = 0.60f;
        public const float StandingHeight = 1.12f;
        // Staggered front (+Z) and back (-Z) slots: pitch 0.28 m, shifted +/- 0.07 m (0.14 m total stagger = half pitch)
        // so opposite spears/polearms pass cleanly beside each other without clashing.
        public const float StandingSlotSpacing = 0.28f;
        public const float StandingSlotOffset = 0.07f;

        // Wall rack: top surface of the upper slotted wooden bar where weapon heads/crossguards rest.
        public const float WallSlotTopY = 0.695f;
        public const float WallSlotZ = -0.15f;
        // Standing rack: top surface & Z center of the two-sided angled slotted bars.
        public const float StandingSlotTopY = 0.945f;
        public const float StandingSlotZ = 0.135f;

        private static readonly List<Mesh> _meshes = new List<Mesh>();

        // ------------------------------------------------------------------ mesh building

        private sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T0 = new List<int>();
            public readonly List<int> T1 = new List<int>();

            public int Add(Vector3 p, Vector3 n, Vector2 uv) { V.Add(p); N.Add(n.normalized); UV.Add(uv); return V.Count - 1; }

            public void Tri(List<int> t, int a, int b, int c, Vector3 want)
            {
                Vector3 fn = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (Vector3.Dot(fn, want) < 0f) { int s = b; b = c; c = s; }
                t.Add(a); t.Add(b); t.Add(c);
            }

            public void Quad(List<int> t, int a, int b, int c, int d, Vector3 want)
            {
                Tri(t, a, b, c, want);
                Tri(t, a, c, d, want);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(V);
                m.SetNormals(N);
                m.SetUVs(0, UV);
                var cols = new Color[V.Count];
                for (int k = 0; k < cols.Length; k++) cols[k] = Color.white;
                m.colors = cols;
                m.subMeshCount = 2;
                m.SetTriangles(T0, 0);
                m.SetTriangles(T1, 1);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        private const float UvScale = 1.6f;

        private static Vector2 UVProj(Vector3 p, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az) return new Vector2(p.z, p.y) * UvScale;
            if (ay >= az) return new Vector2(p.x, p.z) * UvScale;
            return new Vector2(p.x, p.y) * UvScale;
        }

        /// <summary>Box beam from a to b with a chamfered (octagonal) cross-section; w along u, h along v.</summary>
        private static void AddBeam(MB mb, List<int> tris, Vector3 a, Vector3 b, float w, float h, Vector3 uAxisHint, float chamfer = 0.18f, float extend = 0f)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-10f) return;
            d.Normalize();
            Vector3 u = uAxisHint - d * Vector3.Dot(uAxisHint, d);
            if (u.sqrMagnitude < 1e-8f) u = Vector3.Cross(d, Vector3.up);
            if (u.sqrMagnitude < 1e-8f) u = Vector3.Cross(d, Vector3.right);
            u.Normalize();
            Vector3 v = Vector3.Cross(d, u).normalized;
            Vector3 a2 = a - d * extend, b2 = b + d * extend;
            float hw = w * 0.5f, hh = h * 0.5f;
            float c = Mathf.Clamp01(chamfer) * Mathf.Min(hw, hh);
            // octagon in (u, v)
            Vector2[] oct =
            {
                new Vector2(-hw + c, -hh), new Vector2(hw - c, -hh), new Vector2(hw, -hh + c), new Vector2(hw, hh - c),
                new Vector2(hw - c, hh), new Vector2(-hw + c, hh), new Vector2(-hw, hh - c), new Vector2(-hw, -hh + c),
            };
            Vector3 P(Vector3 o, Vector2 q) => o + u * q.x + v * q.y;
            for (int k = 0; k < 8; k++)
            {
                int k2 = (k + 1) % 8;
                Vector2 mid = (oct[k] + oct[k2]) * 0.5f;
                Vector3 n = (u * mid.x / Mathf.Max(hw, 1e-4f) + v * mid.y / Mathf.Max(hh, 1e-4f)).normalized;
                Vector3 p0 = P(a2, oct[k]), p1 = P(a2, oct[k2]), p2 = P(b2, oct[k2]), p3 = P(b2, oct[k]);
                int i0 = mb.Add(p0, n, UVProj(p0, n));
                int i1 = mb.Add(p1, n, UVProj(p1, n));
                int i2 = mb.Add(p2, n, UVProj(p2, n));
                int i3 = mb.Add(p3, n, UVProj(p3, n));
                mb.Quad(tris, i0, i1, i2, i3, n);
            }
            for (int e = 0; e < 2; e++)
            {
                Vector3 n = e == 0 ? -d : d;
                Vector3 o = e == 0 ? a2 : b2;
                int cIdx = mb.Add(o, n, UVProj(o, n));
                var ring = new int[8];
                for (int k = 0; k < 8; k++) { var p = P(o, oct[k]); ring[k] = mb.Add(p, n, UVProj(p, n)); }
                for (int k = 0; k < 8; k++) mb.Tri(tris, cIdx, ring[k], ring[(k + 1) % 8], n);
            }
        }

        private static void AddBoxBeam(MB mb, List<int> tris, Vector3 center, Vector3 size, Quaternion rot, float chamfer = 0.18f)
        {
            Vector3 ax = rot * Vector3.right;
            AddBeam(mb, tris, center - ax * size.x * 0.5f, center + ax * size.x * 0.5f, size.z, size.y, rot * Vector3.forward, chamfer);
        }

        /// <summary>Small forged rivet: a short squat cylinder along axis.</summary>
        private static void AddRivet(MB mb, Vector3 center, Vector3 axis, float size)
        {
            axis = axis.normalized;
            Vector3 hint = Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up;
            AddBeam(mb, mb.T1, center - axis * size * 0.25f, center + axis * size * 0.35f, size, size, hint, 0.4f);
        }

        private static Mesh BuildWallMesh()
        {
            var mb = new MB();
            float hw = WallWidth * 0.5f;           // 0.775
            float railD = 0.07f;
            float zc = -railD * 0.5f;              // rails occupy z -0.07..0
            // Upper and lower horizontal mounting rails (chamfered timber)
            AddBeam(mb, mb.T0, new Vector3(-hw, 0.66f, zc), new Vector3(hw, 0.66f, zc), railD, 0.15f, Vector3.forward, 0.22f);
            AddBeam(mb, mb.T0, new Vector3(-hw, 0.15f, zc), new Vector3(hw, 0.15f, zc), railD, 0.15f, Vector3.forward, 0.22f);
            // Two vertical wall-mount stiles and two inner stiles
            foreach (float x in new[] { -hw + 0.06f, hw - 0.06f })
                AddBeam(mb, mb.T0, new Vector3(x, 0.0f, zc), new Vector3(x, WallHeight, zc), 0.11f, 0.06f, Vector3.right, 0.2f);
            foreach (float x in new[] { -0.26f, 0.26f })
                AddBeam(mb, mb.T0, new Vector3(x, 0.08f, zc + 0.005f), new Vector3(x, 0.73f, zc + 0.005f), 0.07f, 0.05f, Vector3.right, 0.2f);
            // Carved end caps on the rails
            foreach (float x in new[] { -hw + 0.015f, hw - 0.015f })
            {
                AddBoxBeam(mb, mb.T0, new Vector3(x, 0.66f, zc - 0.004f), new Vector3(0.03f, 0.17f, railD + 0.008f), Quaternion.identity, 0.3f);
                AddBoxBeam(mb, mb.T0, new Vector3(x, 0.15f, zc - 0.004f), new Vector3(0.03f, 0.17f, railD + 0.008f), Quaternion.identity, 0.3f);
            }
            // Upper slotted wooden bar: 7 projecting timber teeth leaving 6 U-shaped 0.11 m slot gaps
            // (slots at x = -0.60, -0.36, -0.12, +0.12, +0.36, +0.60) so weapon shafts hang through the gaps
            // and weapon heads / crossguards rest on top of the teeth (y = 0.695 m).
            float toothW = 0.13f;
            float toothH = 0.07f;
            float toothCy = WallSlotTopY - toothH * 0.5f;   // 0.660 m (aligned with upper rail)
            for (int k = 0; k < 7; k++)
            {
                float tx = (k - 3.0f) * WallSlotSpacing;    // -0.72, -0.48, -0.24, 0, +0.24, +0.48, +0.72
                AddBeam(mb, mb.T0, new Vector3(tx, toothCy, -0.06f), new Vector3(tx, toothCy, -0.24f), toothW, toothH, Vector3.right, 0.18f);
            }
            // Forged-iron under-brackets supporting the outer teeth
            foreach (float sx in new[] { -1f, 1f })
            {
                float bx = sx * 0.72f;
                AddBeam(mb, mb.T1, new Vector3(bx, 0.54f, -0.068f), new Vector3(bx, 0.628f, -0.21f), 0.028f, 0.022f, Vector3.right, 0.15f);
            }
            // Forged-iron straps on the outer stiles, with rivets; corner brackets where stiles meet rails.
            foreach (float x in new[] { -hw + 0.06f, hw - 0.06f })
            {
                foreach (float y in new[] { 0.15f, 0.66f })
                {
                    AddBoxBeam(mb, mb.T1, new Vector3(x, y, -0.073f), new Vector3(0.125f, 0.05f, 0.008f), Quaternion.identity, 0.1f);
                    AddRivet(mb, new Vector3(x - 0.04f, y, -0.077f), Vector3.back, 0.018f);
                    AddRivet(mb, new Vector3(x + 0.04f, y, -0.077f), Vector3.back, 0.018f);
                }
                // vertical strap plate on the stile front between the rails
                AddBoxBeam(mb, mb.T1, new Vector3(x, 0.405f, -0.072f), new Vector3(0.05f, 0.34f, 0.006f), Quaternion.identity, 0.1f);
            }
            // Iron bands on the rail ends
            foreach (float sx in new[] { -1f, 1f })
                foreach (float y in new[] { 0.15f, 0.66f })
                    AddBoxBeam(mb, mb.T1, new Vector3(sx * (hw - 0.16f), y, zc - 0.002f), new Vector3(0.035f, 0.158f, railD + 0.006f), Quaternion.identity, 0.1f);
            return mb.Build("sb_weapon_rack_wall_frame");
        }

        private static Mesh BuildStandingMesh()
        {
            var mb = new MB();
            float ex = 0.75f;                      // end upright plane
            float hd = StandingDepth * 0.5f;       // 0.30
            // Floor runners along Z at each end, with slightly raised carved feet
            foreach (float sx in new[] { -1f, 1f })
            {
                AddBeam(mb, mb.T0, new Vector3(sx * ex, 0.035f, -hd), new Vector3(sx * ex, 0.035f, hd), 0.09f, 0.07f, Vector3.right, 0.22f);
                foreach (float sz in new[] { -1f, 1f })
                    AddBoxBeam(mb, mb.T0, new Vector3(sx * ex, 0.045f, sz * (hd - 0.04f)), new Vector3(0.10f, 0.09f, 0.08f), Quaternion.identity, 0.3f);
                // A-frame legs: from each runner end up to the top joint
                foreach (float sz in new[] { -1f, 1f })
                    AddBeam(mb, mb.T0, new Vector3(sx * ex, 0.06f, sz * (hd - 0.05f)), new Vector3(sx * ex, StandingHeight - 0.04f, 0f), 0.075f, 0.065f, Vector3.right, 0.22f, 0.01f);
                // cross tie between the legs at trough height
                AddBeam(mb, mb.T0, new Vector3(sx * ex, 0.30f, -(hd - 0.10f)), new Vector3(sx * ex, 0.30f, hd - 0.10f), 0.06f, 0.05f, Vector3.right, 0.2f);
                // carved top cap block
                AddBoxBeam(mb, mb.T0, new Vector3(sx * ex, StandingHeight - 0.03f, 0f), new Vector3(0.10f, 0.06f, 0.17f), Quaternion.identity, 0.3f);
                // iron strap at the apex and feet
                AddBoxBeam(mb, mb.T1, new Vector3(sx * (ex + 0.04f), StandingHeight - 0.12f, 0f), new Vector3(0.008f, 0.14f, 0.13f), Quaternion.identity, 0.1f);
                AddRivet(mb, new Vector3(sx * (ex + 0.045f), StandingHeight - 0.08f, 0f), Vector3.right * sx, 0.018f);
                AddRivet(mb, new Vector3(sx * (ex + 0.045f), StandingHeight - 0.16f, 0f), Vector3.right * sx, 0.018f);
                foreach (float sz in new[] { -1f, 1f })
                    AddBoxBeam(mb, mb.T1, new Vector3(sx * (ex + 0.047f), 0.10f, sz * (hd - 0.09f)), new Vector3(0.007f, 0.07f, 0.06f), Quaternion.identity, 0.1f);
            }
            // Central upper spine rail
            AddBeam(mb, mb.T0, new Vector3(-ex - 0.05f, 0.945f, 0f), new Vector3(ex + 0.05f, 0.945f, 0f), 0.11f, 0.09f, Vector3.forward, 0.22f);
            // Two-sided angled slotted wooden bars: 5 projecting teeth per side leaving 4 U-shaped 0.13 m slot gaps.
            // Front (+Z) and back (-Z) are staggered by +/- StandingSlotOffset (0.14 m total = half pitch) so opposite
            // spears/polearms never clash at the apex. Each tooth tilts perpendicular to the 13 deg A-frame lean.
            float toothW = 0.15f;
            float toothH = 0.065f;
            float sinL = Mathf.Sin(13f * Mathf.Deg2Rad);
            float cosL = Mathf.Cos(13f * Mathf.Deg2Rad);
            foreach (float sz in new[] { -1f, 1f })
            {
                float xOff = sz * StandingSlotOffset;
                for (int k = 0; k < 5; k++)
                {
                    float tx = (k - 2.0f) * StandingSlotSpacing + xOff;
                    Vector3 p0 = new Vector3(tx, 0.935f, sz * 0.045f);
                    Vector3 p1 = p0 + new Vector3(0f, -0.175f * sinL, sz * 0.175f * cosL);
                    AddBeam(mb, mb.T0, p0, p1, toothW, toothH, Vector3.right, 0.18f);
                }
                // Iron reinforcement bands near the ends of the spine
                foreach (float sx in new[] { -1f, 1f })
                    AddBoxBeam(mb, mb.T1, new Vector3(sx * (ex - 0.06f), 0.945f, sz * 0.058f), new Vector3(0.035f, 0.095f, 0.008f), Quaternion.identity, 0.1f);
            }
            // Lower stretcher between the end frames under the troughs
            AddBeam(mb, mb.T0, new Vector3(-ex, 0.07f, 0f), new Vector3(ex, 0.07f, 0f), 0.06f, 0.05f, Vector3.up, 0.2f);
            return mb.Build("sb_weapon_rack_standing_frame");
        }

        // ------------------------------------------------------------------ materials & textures

        private static bool Is2DShaderProperty(Material m, string slot)
        {
            try
            {
                var sh = m.shader;
                if (sh == null) return true;
                int n = sh.GetPropertyCount();
                for (int i = 0; i < n; i++)
                {
                    if (sh.GetPropertyName(i) != slot) continue;
                    if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture) return false;
                    return sh.GetPropertyTextureDimension(i) == UnityEngine.Rendering.TextureDimension.Tex2D;
                }
                return true;
            }
            catch (Exception) { return true; }
        }

        private static void SetIf2D(Material m, string slot, Texture tex)
        {
            if (!m.HasProperty(slot)) return;
            if (!Is2DShaderProperty(m, slot)) return;
            m.SetTexture(slot, tex);
            m.SetTextureScale(slot, Vector2.one);
            m.SetTextureOffset(slot, Vector2.zero);
        }

        private static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>(StringComparer.Ordinal);

        private static Material MakeMaterial(Material src, string style, string name)
        {
            if (_mats.TryGetValue(style, out var cached) && cached != null) return cached;
            Material m = null;
            if (src != null && src.shader != null && src.shader.name == "Custom/Piece") m = new Material(src);
            if (m == null)
            {
                var sh = Shader.Find("Custom/Piece");
                if (sh == null && src != null) m = new Material(src);
                else if (sh != null) m = new Material(sh);
            }
            if (m == null) m = new Material(Shader.Find("Standard"));
            m.name = name;
            BuildPixels(style, out var alb, out var hgt, out float nstr);
            SetIf2D(m, "_MainTex", MakeTex(name, alb, false));
            SetIf2D(m, "_BumpMap", MakeTex(name + "_normal", NormalFromHeight(hgt, nstr), true));
            foreach (var s in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_MetallicTex" }) SetIf2D(m, s, null);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            bool iron = style == "iron";
            float gloss = iron ? 0.30f : 0.16f;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", iron ? 0.55f : 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", iron ? 0.6f : 0.7f);
            if (m.HasProperty("_BumpMap")) m.EnableKeyword("_NORMALMAP");
            foreach (var p in new[] { "_Cutoff", "_Moss", "_MossAmount", "_Wear", "_Snow", "_SnowAmount" })
                if (m.HasProperty(p)) m.SetFloat(p, 0f);
            foreach (var k in new[] { "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON", "_METALLICGLOSSMAP", "_SPECGLOSSMAP" }) m.DisableKeyword(k);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            _mats[style] = m;
            return m;
        }

        private const int TexSize = 64;

        private static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private static float VNoise(float u, float v, int px, int py, int seed)
        {
            float x = u * px, y = v * py;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Fade(x - x0), fy = Fade(y - y0);
            float a = Mathf.Lerp(Hash01(Mod(x0, px), Mod(y0, py), seed), Hash01(Mod(x0 + 1, px), Mod(y0, py), seed), fx);
            float b = Mathf.Lerp(Hash01(Mod(x0, px), Mod(y0 + 1, py), seed), Hash01(Mod(x0 + 1, px), Mod(y0 + 1, py), seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        private static Texture2D MakeTex(string name, Color32[] px, bool linear)
        {
            var t = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 1,
            };
            t.SetPixels32(px);
            t.Apply(true, false);
            return t;
        }

        /// <summary>Height-derived tangent-space normal map encoded (nx, ny, nz, nx), safe for DXT5nm and RGB unpacking on DX11.</summary>
        private static Color32[] NormalFromHeight(float[] h, float strength)
        {
            int n = TexSize;
            var o = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float hl = h[y * n + Mod(x - 1, n)], hr = h[y * n + Mod(x + 1, n)];
                    float hd = h[Mod(y - 1, n) * n + x], hu = h[Mod(y + 1, n) * n + x];
                    var nv = new Vector3(-(hr - hl) * 0.5f * strength, -(hu - hd) * 0.5f * strength, 1f).normalized;
                    byte r = (byte)Mathf.RoundToInt((nv.x * 0.5f + 0.5f) * 255f);
                    byte g = (byte)Mathf.RoundToInt((nv.y * 0.5f + 0.5f) * 255f);
                    byte b = (byte)Mathf.RoundToInt((nv.z * 0.5f + 0.5f) * 255f);
                    o[y * n + x] = new Color32(r, g, b, r);
                }
            return o;
        }

        private static Color32 C(float r, float g, float b) =>
            new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255), 255);

        /// <summary>wood: dark aged Norse timber with long grain, cracks and grey weathering. iron: dark forged iron with hammer dents and forge scale.</summary>
        private static void BuildPixels(string style, out Color32[] albedo, out float[] height, out float normalStrength)
        {
            int n = TexSize;
            albedo = new Color32[n * n];
            height = new float[n * n];
            normalStrength = style == "iron" ? 2.2f : 1.8f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float grain = Hash01(x, y, 77);
                    float broad = VNoise(u, v, 4, 4, 5) * 0.6f + VNoise(u, v, 8, 8, 9) * 0.4f;
                    float r, g, b, h;
                    if (style == "iron")
                    {
                        float dent = VNoise(u, v, 8, 8, 51);
                        float shade = 0.85f + (broad - 0.5f) * 0.3f - Mathf.Clamp01(0.5f - dent) * 0.35f + (grain - 0.5f) * 0.08f;
                        r = 62f * shade; g = 62f * shade; b = 66f * shade;
                        float rust = Mathf.Clamp01((VNoise(u, v, 6, 6, 57) - 0.62f) * 3f) * 0.35f;
                        r = Mathf.Lerp(r, 92f, rust); g = Mathf.Lerp(g, 58f, rust); b = Mathf.Lerp(b, 38f, rust);
                        h = 0.6f + (dent - 0.5f) * 0.5f;
                    }
                    else
                    {
                        float warp = (VNoise(u, v, 3, 2, 31) - 0.5f) * 0.15f;
                        float lines = 0.5f + 0.5f * Mathf.Sin((v + warp) * 2f * Mathf.PI * 9f + VNoise(u, v, 6, 3, 33) * 3f);
                        float streak = VNoise(u, v, 2, 12, 35);
                        float crack = Mathf.Clamp01(1f - Mathf.Abs(VNoise(u + warp, v, 3, 10, 37) - 0.5f) * 12f);
                        float shade = 0.95f - Mathf.Pow(lines, 4f) * 0.24f + (streak - 0.5f) * 0.18f + (grain - 0.5f) * 0.08f - crack * 0.28f;
                        float weather = Mathf.Clamp01((broad - 0.5f) * 2.2f) * 0.5f;
                        r = 112f * shade; g = 80f * shade; b = 50f * shade;
                        r = Mathf.Lerp(r, 104f * shade, weather); g = Mathf.Lerp(g, 96f * shade, weather); b = Mathf.Lerp(b, 84f * shade, weather);
                        h = 0.7f - Mathf.Pow(lines, 4f) * 0.2f - crack * 0.35f + (grain - 0.5f) * 0.06f;
                    }
                    albedo[idx] = C(r, g, b);
                    height[idx] = h;
                }
        }
    }
    /// <summary>
    /// Per placed Weapon &amp; Tool Rack: shows each stored weapon/tool's real model in its slot. Inventory slot i maps to
    /// rack slot i (open inventory slots stay empty on the rack); extra copies of stacked duplicates (m_stack &gt; 1) spill
    /// into open rack slots from the last slot backwards. Refreshes on inventory change/load and every 0.5 s.
    /// </summary>
    public class WeaponRackDisplay : MonoBehaviour
    {
        private static readonly List<WeaponRackDisplay> Live = new List<WeaponRackDisplay>();
        private static readonly HashSet<string> OrientLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private const float WallLean = 0f;        // degrees: hangs straight vertically through the wall slot
        private const float StandingLean = 13f;   // degrees: hangs parallel to the A-frame lean through the angled slot
        private const float MaxLenWall = 1.75f;   // gentle shrink only for extremely long items
        private const float MaxLenStanding = 1.95f;

        private enum Kind { Long, Shield, Bow }

        private Container _container;
        private Inventory _inventory;
        private Action _handler;
        private Transform _holder;
        private string _signature;
        private float _pollTimer;
        private bool _ghost;
        private ZNetView _nview;
        private WeaponRackDef _def;

        private bool IsPreview()
        {
            try { return _nview == null || !_nview.IsValid() || _nview.GetZDO() == null; }
            catch (Exception) { return false; }
        }

        private void Awake()
        {
            try
            {
                _container = GetComponent<Container>();
                _nview = GetComponent<ZNetView>();
                _ghost = IsPreview();
                if (_ghost) { Clear(Holder()); return; }
                Live.Add(this);
                Hook();
                Refresh();
            }
            catch (Exception e) { Plugin.Log?.LogError($"Weapon rack display Awake failed (ignored): {e}"); }
        }

        private void Start()
        {
            if (_ghost && !Recheck()) return;
            try { Hook(); Refresh(); } catch (Exception) { }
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

        private bool Recheck()
        {
            if (!_ghost || IsPreview()) return false;
            _ghost = false;
            if (!Live.Contains(this)) Live.Add(this);
            _signature = null;
            return true;
        }

        private void Update()
        {
            if (_ghost && !Recheck()) return;
            _pollTimer += Time.deltaTime;
            if (_pollTimer < 0.5f) return;
            _pollTimer = 0f;
            OnChanged();
        }

        private void Hook()
        {
            if (_container == null) _container = GetComponent<Container>();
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
            catch (Exception e) { Plugin.Log?.LogWarning($"Weapon rack display refresh failed: {e.Message}"); }
        }

        internal void RefreshFromLoad()
        {
            if (_ghost && !Recheck()) return;
            try { Hook(); _signature = null; Refresh(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"Weapon rack display load refresh failed: {e.Message}"); }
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
            _holder = transform.Find(WeaponRacks.HolderName);
            if (_holder == null)
            {
                var h = new GameObject(WeaponRacks.HolderName);
                h.layer = gameObject.layer;
                h.transform.SetParent(transform, false);
                _holder = h.transform;
            }
            return _holder;
        }

        private static void Clear(Transform holder)
        {
            if (holder == null) return;
            for (int i = holder.childCount - 1; i >= 0; i--)
            {
                var c = holder.GetChild(i);
                c.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(c.gameObject);
            }
        }

        private sealed class Entry
        {
            public ItemDrop.ItemData Item;
            public GameObject Prefab;
            public int Slot;
        }

        private void Refresh()
        {
            if (_ghost) return;
            if (_container == null) _container = GetComponent<Container>();
            if (_container == null) return;
            if (_def == null)
            {
                var rt = BarrelLookup.ForContainer(_container);
                _def = WeaponRacks.DefOf(rt);
                if (_def == null) _def = WeaponRacks.DefOf(BarrelLookup.PrefabNameOf(_container));
                if (_def == null) return;
            }
            Hook();
            var holder = Holder();
            if (holder == null) return;

            bool show = Plugin.ShowVisualItems == null || Plugin.ShowVisualItems.Value;
            float mul = Plugin.VisualScale != null ? Mathf.Clamp(Plugin.VisualScale.Value, 0.2f, 3f) : 1f;
            int cols = _inventory != null ? Mathf.Max(1, _inventory.GetWidth()) : _def.Columns;
            var stacks = new List<ItemDrop.ItemData>();
            if (show && _inventory != null)
                foreach (var it in _inventory.GetAllItems()) if (it != null) stacks.Add(it);
            stacks.Sort((a, b) => (a.m_gridPos.y * cols + a.m_gridPos.x).CompareTo(b.m_gridPos.y * cols + b.m_gridPos.x));

            string sig = mul.ToString("0.###") + "|" + cols + "|" +
                         string.Join(",", stacks.ConvertAll(s => s.m_gridPos.x + ":" + s.m_gridPos.y + ":" + (BarrelLookup.ItemPrefabName(s) ?? "?") + "#" + s.m_stack).ToArray());
            if (sig == _signature) return;
            _signature = sig;
            try
            {
                Clear(holder);
                if (stacks.Count == 0) return;

                int n = _def.Slots;
                var slotItem = new Entry[n];
                var overflow = new List<Entry>();
                foreach (var it in stacks)
                {
                    var prefab = it.m_dropPrefab;
                    if (prefab == null && ObjectDB.instance != null)
                        prefab = ObjectDB.instance.GetItemPrefab(BarrelLookup.ItemPrefabName(it) ?? "");
                    if (prefab == null) continue;
                    int slot = it.m_gridPos.y * cols + it.m_gridPos.x;
                    int copies = Mathf.Max(1, it.m_stack);
                    var e = new Entry { Item = it, Prefab = prefab, Slot = slot };
                    if (slot >= 0 && slot < n && slotItem[slot] == null) { slotItem[slot] = e; copies--; }
                    for (int c = 0; c < copies; c++) overflow.Add(e);
                }
                // Stacked duplicates spill into open slots from the last slot backwards.
                int oi = 0;
                for (int p = n - 1; p >= 0 && oi < overflow.Count; p--)
                {
                    if (slotItem[p] != null) continue;
                    slotItem[p] = overflow[oi++];
                }

                var toHolder = holder.worldToLocalMatrix;
                for (int p = 0; p < n; p++)
                {
                    if (slotItem[p] == null) continue;
                    try { Place(slotItem[p], p, holder, toHolder, mul); }
                    catch (Exception e) { Plugin.Log?.LogWarning($"Weapon rack: could not show {slotItem[p].Prefab.name}: {e.Message}"); }
                }
            }
            finally { WearGuard.Sync(gameObject); }
        }

        // ------------------------------------------------------------------ orientation helpers

        private static bool ContainsAny(string s, params string[] words)
        {
            foreach (var w in words) if (s.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static Kind KindOf(ItemDrop.ItemData it, string prefabName)
        {
            string n = (prefabName ?? "") + " " + (it?.m_shared?.m_name ?? "");
            var t = it?.m_shared != null ? it.m_shared.m_itemType : ItemDrop.ItemData.ItemType.None;
            if (t == ItemDrop.ItemData.ItemType.Shield || ContainsAny(n, "shield")) return Kind.Shield;
            if (ContainsAny(n, "crossbow")) return Kind.Bow;
            if (t == ItemDrop.ItemData.ItemType.Bow || ContainsAny(n, "bow")) return Kind.Bow;
            return Kind.Long;
        }

        /// <summary>Collects mesh vertices of a visual in holder space. False if any mesh is unreadable.</summary>
        private static bool CollectPoints(GameObject vis, Matrix4x4 toHolder, List<Vector3> pts)
        {
            pts.Clear();
            try
            {
                foreach (var mf in vis.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null && !mr.enabled) continue;
                    var mesh = mf.sharedMesh;
                    if (!mesh.isReadable) return false;
                    var m = toHolder * mf.transform.localToWorldMatrix;
                    foreach (var v in mesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
                }
                foreach (var smr in vis.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr != null && smr.sharedMesh != null) return false;
                return pts.Count >= 8;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// Principal axes (in holder space) of the vertex cloud, longest first, via Jacobi eigen-decomposition of the
        /// covariance matrix. Falls back to the bounds axes.
        /// </summary>
        private static void PrincipalAxes(List<Vector3> pts, Bounds b, out Vector3 a0, out Vector3 a1, out Vector3 a2)
        {
            a0 = Vector3.right; a1 = Vector3.up; a2 = Vector3.forward;
            if (pts == null || pts.Count < 8)
            {
                var s = b.size;
                int l = Largest(s), sm = Smallest(s);
                a0 = Axis(l); a2 = Axis(sm == l ? (l + 1) % 3 : sm); a1 = Axis(3 - Index(a0) - Index(a2));
                return;
            }
            Vector3 mean = Vector3.zero;
            foreach (var p in pts) mean += p;
            mean /= pts.Count;
            double[,] c = new double[3, 3];
            foreach (var p in pts)
            {
                Vector3 d = p - mean;
                c[0, 0] += d.x * d.x; c[0, 1] += d.x * d.y; c[0, 2] += d.x * d.z;
                c[1, 1] += d.y * d.y; c[1, 2] += d.y * d.z; c[2, 2] += d.z * d.z;
            }
            c[1, 0] = c[0, 1]; c[2, 0] = c[0, 2]; c[2, 1] = c[1, 2];
            double[,] v = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int iter = 0; iter < 32; iter++)
            {
                int p = 0, q = 1;
                double mx = Math.Abs(c[0, 1]);
                if (Math.Abs(c[0, 2]) > mx) { mx = Math.Abs(c[0, 2]); p = 0; q = 2; }
                if (Math.Abs(c[1, 2]) > mx) { mx = Math.Abs(c[1, 2]); p = 1; q = 2; }
                if (mx < 1e-12) break;
                double theta = 0.5 * Math.Atan2(2 * c[p, q], c[q, q] - c[p, p]);
                double cs = Math.Cos(theta), sn = Math.Sin(theta);
                for (int k = 0; k < 3; k++)
                {
                    double ckp = c[k, p], ckq = c[k, q];
                    c[k, p] = cs * ckp - sn * ckq;
                    c[k, q] = sn * ckp + cs * ckq;
                }
                for (int k = 0; k < 3; k++)
                {
                    double cpk = c[p, k], cqk = c[q, k];
                    c[p, k] = cs * cpk - sn * cqk;
                    c[q, k] = sn * cpk + cs * cqk;
                    double vkp = v[k, p], vkq = v[k, q];
                    v[k, p] = cs * vkp - sn * vkq;
                    v[k, q] = sn * vkp + cs * vkq;
                }
            }
            var order = new[] { 0, 1, 2 };
            Array.Sort(order, (x, y) => c[y, y].CompareTo(c[x, x]));
            Vector3 Col(int j) => new Vector3((float)v[0, j], (float)v[1, j], (float)v[2, j]).normalized;
            a0 = Col(order[0]); a1 = Col(order[1]); a2 = Col(order[2]);
        }

        private static int Largest(Vector3 s) => s.x >= s.y && s.x >= s.z ? 0 : (s.y >= s.z ? 1 : 2);
        private static int Smallest(Vector3 s) => s.x <= s.y && s.x <= s.z ? 0 : (s.y <= s.z ? 1 : 2);
        private static Vector3 Axis(int i) => i == 0 ? Vector3.right : (i == 1 ? Vector3.up : Vector3.forward);
        private static int Index(Vector3 a) => a == Vector3.right ? 0 : (a == Vector3.up ? 1 : 2);

        /// <summary>Rotation taking orthonormal frame (f, u, r) onto (Vector3.forward? no) target axes.</summary>
        private static Quaternion FrameRotation(Vector3 srcLong, Vector3 srcWide, Vector3 dstLong, Vector3 dstWide)
        {
            // Build rotations from basis matrices via LookRotation.
            Vector3 sL = srcLong.normalized;
            Vector3 sW = (srcWide - sL * Vector3.Dot(srcWide, sL)).normalized;
            Quaternion src = Quaternion.LookRotation(sL, sW);      // forward = long, up = wide
            Vector3 dL = dstLong.normalized;
            Vector3 dW = (dstWide - dL * Vector3.Dot(dstWide, dL)).normalized;
            Quaternion dst = Quaternion.LookRotation(dL, dW);
            return dst * Quaternion.Inverse(src);
        }

        private static void RotateAround(Transform t, Quaternion q)
        {
            t.localRotation = q * t.localRotation;
        }

        private static readonly string[] WideTopWords =
        {
            "axe", "hammer", "mace", "club", "sledge", "pickaxe", "hoe", "cultivator", "torch", "stagbreaker", "frostner", "porcupine",
        };
        private static readonly string[] NarrowTopWords =
        {
            "sword", "knife", "dagger", "spear", "atgeir", "scythe", "pitchfork", "fishing", "staff", "polearm", "halberd", "battleaxe",
        };
        // Swords, knives and daggers hang blade-down through the slot with their crossguard/hilt resting on top of the bar.
        private static readonly string[] BladeDownWords = { "sword", "knife", "dagger" };

        /// <summary>
        /// Locate the underside Y of the weapon's head or crossguard in the upper half of its rotated bounds
        /// so the head/guard rests cleanly on top of the slotted bar while the shaft/blade hangs through the gap.
        /// </summary>
        private static float FindHeadRestY(List<Vector3> pts, Bounds b)
        {
            float fallback = Mathf.Lerp(b.min.y, b.max.y, 0.76f);
            if (pts == null || pts.Count < 8 || b.size.y < 0.08f) return fallback;
            const int bins = 16;
            float[] minX = new float[bins];
            float[] maxX = new float[bins];
            int[] cnt = new int[bins];
            for (int i = 0; i < bins; i++) { minX[i] = float.MaxValue; maxX[i] = float.MinValue; }
            float minY = b.min.y, len = b.size.y;
            foreach (var p in pts)
            {
                int bi = Mathf.Clamp((int)(((p.y - minY) / len) * bins), 0, bins - 1);
                cnt[bi]++;
                if (p.x < minX[bi]) minX[bi] = p.x;
                if (p.x > maxX[bi]) maxX[bi] = p.x;
            }
            float[] wid = new float[bins];
            for (int i = 0; i < bins; i++) wid[i] = cnt[i] >= 2 ? (maxX[i] - minX[i]) : 0f;
            // Find the widest band in the upper half (bins 7..15).
            int peak = -1;
            float peakW = 0f;
            for (int i = bins / 2 - 1; i < bins; i++)
                if (wid[i] > peakW) { peakW = wid[i]; peak = i; }
            if (peak < 0 || peakW < 0.04f) return fallback;
            // Walk downward from peak until horizontal width drops to shaft/blade thickness (< 55% of head width).
            float thresh = peakW * 0.55f;
            int restBin = peak;
            for (int i = peak - 1; i >= bins / 3; i--)
            {
                if (cnt[i] >= 2 && wid[i] < thresh) break;
                restBin = i;
            }
            float y = minY + (restBin / (float)bins) * len;
            return Mathf.Clamp(y, Mathf.Lerp(b.min.y, b.max.y, 0.55f), Mathf.Lerp(b.min.y, b.max.y, 0.92f));
        }

        /// <summary>
        /// +1 if the top end (+Y) of an upright item is its head/blade end, -1 if it is the butt, 0 if unknown.
        /// Uses the horizontal spread of vertices near each end: heads (axes, hammers, maces...) are wide and butts
        /// narrow; blades/points (swords, spears, knives...) taper, and the guard/grip end is wider. Without a name
        /// hint, a clearly tapering top means the point is up; otherwise the wider end is taken as the head.
        /// </summary>
        private static int TopEndSign(List<Vector3> pts, string name, out string detail)
        {
            detail = "no vertices";
            if (pts == null || pts.Count < 8) return 0;
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in pts) { if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y; }
            float len = maxY - minY;
            if (len < 1e-4f) return 0;
            float Spread(float lo, float hi)
            {
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                int cnt = 0;
                foreach (var p in pts)
                {
                    float f = (p.y - minY) / len;
                    if (f < lo || f > hi) continue;
                    cnt++;
                    if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
                }
                if (cnt < 2) return 0f;
                return Mathf.Max(maxX - minX, maxZ - minZ);
            }
            float top = Spread(0.78f, 1.0f), bot = Spread(0.0f, 0.22f);
            float topMid = Spread(0.60f, 0.80f), botMid = Spread(0.20f, 0.40f);
            detail = $"top={top:0.###} bot={bot:0.###} topMid={topMid:0.###} botMid={botMid:0.###}";
            bool wideTop = ContainsAny(name, WideTopWords) && !ContainsAny(name, "battleaxe");
            bool narrowTop = ContainsAny(name, NarrowTopWords);
            if (wideTop && !narrowTop)
            {
                if (Mathf.Abs(top - bot) < 0.01f) return 0;
                return top >= bot ? 1 : -1;
            }
            if (narrowTop)
            {
                // Pointed end: end spread clearly smaller than the spread just inside it, or than the other end.
                bool topTapers = top < topMid * 0.75f;
                bool botTapers = bot < botMid * 0.75f;
                if (topTapers && !botTapers) return 1;
                if (botTapers && !topTapers) return -1;
                if (Mathf.Abs(top - bot) < 0.008f) return 0;
                return top <= bot ? 1 : -1;
            }
            bool tT = top < topMid * 0.7f, bT = bot < botMid * 0.7f;
            if (tT && !bT) return 1;
            if (bT && !tT) return -1;
            if (Mathf.Abs(top - bot) < 0.015f) return 0;
            return top >= bot ? 1 : -1;
        }

        // ------------------------------------------------------------------ placement

        private void Place(Entry e, int slot, Transform holder, Matrix4x4 toHolder, float mul)
        {
            var vis = Visuals.MakeVisual(e.Prefab, holder);
            if (vis == null) return;
            vis.name = "sb_rack_item_" + slot;
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;
            vis.transform.localScale = vis.transform.localScale * mul;

            string pname = (e.Prefab.name ?? "").Replace("(Clone)", "").Trim();
            Kind kind = KindOf(e.Item, pname);
            var pts = new List<Vector3>();
            bool havePts = CollectPoints(vis, toHolder, pts);
            if (!Visuals.TryGetLocalBounds(vis, toHolder, out var b0)) { UnityEngine.Object.Destroy(vis); return; }
            PrincipalAxes(havePts ? pts : null, b0, out var a0, out var a1, out var a2);

            // Slot geometry
            bool wall = _def.Wall;
            bool back = !wall && slot >= 4;
            float side = wall ? -1f : (back ? -1f : 1f);   // outward direction of this slot's face along Z
            int col = wall ? slot : slot % 4;
            float x = wall
                ? (col - 2.5f) * WeaponRacks.WallSlotSpacing
                : (col - 1.5f) * WeaponRacks.StandingSlotSpacing + side * WeaponRacks.StandingSlotOffset;

            string detail = "";
            if (kind == Kind.Shield)
            {
                // Flat against the rack face: shield face (thinnest axis) points outward along side*Z, upright.
                Vector3 face = side * Vector3.forward;
                Vector3 up = a0; // longest axis up if the shield is taller than wide; choose the longer of the two in-plane axes
                RotateAround(vis.transform, FrameRotation(a2, up, face, Vector3.up));
            }
            else
            {
                // Long axis vertical, wide horizontal axis across the rack (X): blades/bow faces toward the viewer.
                RotateAround(vis.transform, FrameRotation(a0, a1, Vector3.up, Vector3.right));
            }
            toHolder = holder.worldToLocalMatrix;
            havePts = CollectPoints(vis, toHolder, pts);

            if (kind != Kind.Shield)
            {
                string fullName = pname + " " + (e.Item?.m_shared?.m_name ?? "");
                int sign = TopEndSign(havePts ? pts : null, fullName, out detail);
                if (kind == Kind.Bow) sign = 0; // bows are symmetric enough; keep as is
                // Swords, knives and daggers hang blade-down with the crossguard resting on the slotted bar.
                if (ContainsAny(fullName, BladeDownWords) && sign != 0) sign = -sign;
                if (sign < 0) RotateAround(vis.transform, Quaternion.Euler(0f, 0f, 180f));
                // Bows / crossbows: make sure the wide (limb) span runs across the rack, face aligned to the rack.
                if (Visuals.TryGetLocalBounds(vis, holder.worldToLocalMatrix, out var bb) && bb.size.z > bb.size.x * 1.15f)
                    RotateAround(vis.transform, Quaternion.Euler(0f, 90f, 0f));
            }
            else
            {
                // Shields: keep the longer in-plane axis vertical.
                if (Visuals.TryGetLocalBounds(vis, holder.worldToLocalMatrix, out var sb) && sb.size.x > sb.size.y * 1.05f)
                    RotateAround(vis.transform, Quaternion.Euler(0f, 0f, 90f));
            }

            // Lean: top toward the wall (wall rack) or toward the central rail (standing rack).
            float lean = wall ? WallLean : StandingLean;
            if (kind == Kind.Shield) lean *= 0.35f;
            // Unity: rotation about X by +angle tips +Y toward +Z (and -angle tips +Y toward -Z).
            // Items on the -Z side (wall rack room side; standing rack back side) lean their tops toward +Z;
            // items on the +Z side (standing rack front side) lean their tops toward -Z. Either way, toward the support.
            float about = side < 0f ? lean : -lean;
            RotateAround(vis.transform, Quaternion.Euler(about, 0f, 0f));

            toHolder = holder.worldToLocalMatrix;
            if (!Visuals.TryGetLocalBounds(vis, toHolder, out var b)) { UnityEngine.Object.Destroy(vis); return; }

            // Gentle shrink only for extremely long items.
            float maxLen = wall ? MaxLenWall : MaxLenStanding;
            if (b.size.y > maxLen)
            {
                vis.transform.localScale = vis.transform.localScale * (maxLen / b.size.y);
                if (!Visuals.TryGetLocalBounds(vis, toHolder, out b)) { UnityEngine.Object.Destroy(vis); return; }
            }

            // Re-collect rotated & scaled vertices to locate the head/crossguard underside accurately.
            toHolder = holder.worldToLocalMatrix;
            havePts = CollectPoints(vis, toHolder, pts);
            float headY = FindHeadRestY(havePts ? pts : null, b);

            float slotTopY = wall ? WeaponRacks.WallSlotTopY : WeaponRacks.StandingSlotTopY;
            float zTarget = wall ? WeaponRacks.WallSlotZ : side * WeaponRacks.StandingSlotZ;

            Vector3 delta;
            if (kind == Kind.Shield)
            {
                float cy = wall ? 0.42f : 0.62f;
                delta = new Vector3(x - b.center.x, cy - b.center.y, 0f);
                if (side < 0f) delta.z = zTarget - b.max.z; else delta.z = zTarget - b.min.z;
                if (b.min.y + delta.y < 0.03f) delta.y = 0.03f - b.min.y;
            }
            else
            {
                float dy = slotTopY - headY;
                // On the freestanding rack, keep the bottom of extra-long shafts above the floor.
                if (!wall && b.min.y + dy < 0.04f) dy = 0.04f - b.min.y;
                // Align the shaft's Z at headY directly into the center of the slot gap.
                float zAtHead = wall
                    ? b.center.z
                    : b.center.z - side * (headY - b.center.y) * Mathf.Tan(StandingLean * Mathf.Deg2Rad);
                delta = new Vector3(x - b.center.x, dy, zTarget - zAtHead);
            }
            vis.transform.localPosition += delta;

            if (OrientLogged.Add(pname))
                Plugin.Log?.LogInfo($"Weapon rack item: prefab={pname} kind={kind} natural.size={b0.size} verts={(havePts ? pts.Count : 0)} {detail}");
        }
    }

}
