# Changelog

All notable changes to SupplyBarrels are listed here. Versions follow the `0.0.x` scheme.

## 0.0.17

Quality, performance, packaging, balance and structure pass.

### Performance and config
- Player inventories are cached as not-ours so pickup, craft and move no longer scan every `Container` on each call. PR #1 filter safety is unchanged: uninitialized and `sb_*` containers are still not cached as foreign, and a restriction error after a barrel is identified still fails closed.
- Wood Holders honour `Show Items On Top` and `Visual Item Scale`, and refresh immediately when those settings change.
- Egg Crate is excluded from the legacy global `Container Width` / `Container Height` migration so an old 6x2 barrel size cannot overwrite its 4x2 default.
- Barrel fills and the Water Barrel water surface refresh immediately when `Show Items On Top` or `Visual Item Scale` change.
- Valharvest is declared as a soft BepInEx dependency. Produce barrels, the Water Barrel and the Egg Crate still skip or fall back when Valharvest prefabs are missing.

### Hammer tabs
Pieces are split across four Hammer categories:
- **Supply Barrels**: item barrels and the Water Barrel
- **Supply Stacks**: hide, fur and leather stacks, Ingot Pallet, Egg Crate
- **Display Tables**: Banquet Tables and the Stone Round Table
- **Racks & Holders**: Wood Holders, Weapon Racks, Wall Arrow Rack, Potion Shelf

A one-time migration moves pieces whose Custom Build Category is still `Supply Barrels` onto the new tabs. Custom category names are kept.

### Balance
- Banquet Tables accept food, fish, meads and feasts by default. Slot counts stay configurable. Saved contents still load.
- Wood Holder capacities and costs now sit with their biome tier:
  - Wood Holder: 2x2, 8 Wood
  - Copper: 3x2, 6 Copper
  - Bronze: 4x2, 6 Bronze
  - Iron: 4x3, 8 Iron
  - Black Metal: 5x3, 8 Black Metal
  - Black Marble: 6x3, 8 Black Marble
  - Crystal: 6x4, 8 Crystal
- Flint Barrel: 10 Wood + 4 Flint. Feathers Barrel: 10 Wood + 6 Feathers. Resin Barrel: 12 Wood + 10 Resin. Other barrels stay 15 Bronze Nails + 6 Fine Wood.
- Existing configs that still have the old Wood Holder sizes or the old bronze recipe on Flint, Feathers or Resin barrels are migrated once.

### Packaging
- Fresh clones build from public NuGet reference packs. A local Valheim install can still be used through `VALHEIM_INSTALL` or MSBuild properties.
- GitHub Actions builds the mod and uploads a Thunderstore / r2modman zip.

### Structure
- Shared prefab, station, material and display helpers.
- One `Container.Awake` / `Container.Load` dispatcher.
- `BarrelDef` uses a `PieceKind` enum.
- Banquet table, weapon rack and Potion Shelf displays destroy rebuilt children immediately.

Prefab names are unchanged, so existing worlds keep placed pieces and stored items.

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
