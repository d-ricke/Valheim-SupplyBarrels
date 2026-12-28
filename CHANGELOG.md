# Changelog

All notable changes to SupplyBarrels are listed here. Versions follow the `0.0.x` scheme.

## 0.0.23

Reconciles the 0.0.17 quality pass with 0.0.18–0.0.22. Prefab names are unchanged, so existing worlds keep placed pieces and stored items.

### Kept from 0.0.18–0.0.22
- Wall placement for the Wall Arrow Rack, Wall Weapon Rack and Potion Shelf chest fallback, including `m_notOnTiltingSurface = false` and destroyed inherited chest colliders.
- Multiplayer and dedicated-server readiness: server-synced admin gameplay settings, safe saved-item column load, and skipped icon rendering when there is no graphics device.
- Fine-wood backing plank on the Wall Arrow Rack.
- Wood Holder logs and rack matched to vanilla wood, compact rack, tight log packing, 20%/80% supports, and quartered log orientation/nesting.
- Ingot Pallet scaled to about one 2x2 wood floor panel, with 1:1 vanilla ingot visuals.

### Performance, config and structure from 0.0.17
- Player inventories are cached as not-ours so pickup, craft and move no longer scan every `Container` on each call. PR #1 filter safety is unchanged: uninitialized and `sb_*` containers are still not cached as foreign, and a restriction error after a barrel is identified still fails closed.
- Wood Holders, barrel fills and the Water Barrel honour `Show Items On Top` and `Visual Item Scale`, and refresh immediately when those settings change. Wood Holder refresh uses the 0.0.20–0.0.22 log rendering.
- Egg Crate is excluded from the legacy global `Container Width` / `Container Height` migration so an old 6x2 barrel size cannot overwrite its 4x2 default.
- Valharvest remains a soft BepInEx dependency.
- Hammer tabs: **Supply Barrels**, **Supply Stacks**, **Display Tables**, **Racks & Holders**. A one-time migration moves pieces whose Custom Build Category is still `Supply Barrels` onto the new tabs.
- Shared prefab, station, material and display helpers.
- One `Container.Awake` / `Container.Load` dispatcher, with top-level try/catch on each patch method.
- `BarrelDef` uses a `PieceKind` enum.
- Fresh clones build from public NuGet reference packs. GitHub Actions builds the mod and uploads a Thunderstore / r2modman zip.

## 0.0.22
- Wood Holder log quarters face and nest correctly.
- Ingot Pallet scaled to about one 2x2 wood floor panel, with 1:1 vanilla dropped-ingot visuals.

## 0.0.21
- Compact Wood Holder rack, tight log packing, and supports at 20% and 80% of the cradle.

## 0.0.20
- Wood Holder logs and rack matched to vanilla wood.

## 0.0.19
- Fine-wood backing plank on the Wall Arrow Rack.

## 0.0.18
- Wall placement fix for the Wall Arrow Rack, Wall Weapon Rack and Potion Shelf chest fallback.
- Multiplayer and dedicated-server readiness: server-synced admin settings, safe saved-item column load, and skipped icon rendering without a graphics device.

## 0.0.17
- Quality, performance, packaging and structure pass. Wood Holder sizes, barrel recipes and Banquet Table `auto` behaviour stayed as in 0.0.16.

## 0.0.16
- Egg Crate, Ingot Pallet, Wall Arrow Rack, Weapon Racks, Water Barrel and seven Wood Holders.
- PR #1: barrel item filters no longer stick open after an early inventory lookup.

## 0.0.14
- Pickaxe alignment, non-early axe trim, and hammers, pitchforks, hoes and cultivators on the Stone Round Table.

## Earlier history
- Stone Round Table with a carved stone slab and clock-face weapon display.
- Banquet Tables: regular, round, long and black marble.
- Rice Barrel, nail barrels, split pile visuals and rendered barrel icons.
- Twelve 50-item hide, fur, leather and serpent-scale stacks.
- Initial release: storage barrels and the Potion Shelf.
