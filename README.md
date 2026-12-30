# SupplyBarrels

Storage and display pieces for Valheim, built with BepInEx and Jotunn. Version **0.0.31**.

Pieces appear in the Hammer under four tabs:

- **Supply Barrels** — the Supply Barrel, specialized item barrels and the Water Barrel
- **Supply Stacks** — hide, fur and leather stacks, Ingot Pallet, Egg Crate
- **Display Tables** — Banquet Tables and the Stone Round Table
- **Racks & Holders** — Wood Holders, Weapon Racks, Wall Arrow Rack, Potion Shelf

Each piece keeps a stable prefab name (`sb_*`), so existing worlds keep placed pieces and stored items.

## Dependencies

Required:

- BepInExPack Valheim
- Jotunn

Optional (soft dependencies; vanilla or built-in fallbacks stay in place):

- **OdinsFoodBarrels** — open-top barrel models, the larger Cloudberry Barrel, and the Spice Shelf. Without it, barrels clone `piece_chest_barrel` or `piece_chest_wood`, and the Potion Shelf clones a wooden chest.
- **Valharvest** — produce items (`apple`, `tomato`, `potato`, `corn`, `pumpkin`, `garlic`, `pepper`, `rice`), `water_bucket`, and `vh_piece_food_crate`. Without those prefabs, the matching produce barrels and the Water Barrel are skipped, and the Egg Crate falls back to OdinsFoodBarrels' potato crate or a procedural crate.

Ooze and Guck barrels are omitted because OdinsFoodBarrels already provides them.

## Supply Barrel

| Piece | Prefab | Build cost | Station |
|---|---|---|---|
| Supply Barrel | `sb_barrel_supply` | 15 Bronze Nails + 6 Fine Wood | Workbench |

The Supply Barrel starts empty and locks to the first item type stored in it. It shows a mound of that item above the rim and a charcoal stencil icon and name on all four sides. By default it refuses weapons, tools and armor (`Allow Weapons Tools And Armor` turns that off). Default grid is 6x2 (12 slots). Empty the barrel to store a different item.

The 23 older specialized `sb_barrel_*` barrels stay registered so placed pieces and stored items keep working. They use the same uniform 1x1 barrel, mound and stencil, and are hidden from the Hammer by default (`Hide Legacy Specialized Barrels`). When OdinsFoodBarrels is installed, `Override OdinsFoodBarrels Barrels` gives its food barrels the same look and hides them from the Hammer.

## Barrels

Open-top storage barrels. Default grid is 6x2 (12 slots). Each specialized barrel accepts only its own item unless **Allowed Items** is changed. Every barrel costs 15 Bronze Nails + 6 Fine Wood at a Workbench and refunds in full. Each uses the uniform 1x1 barrel with weathered oak staves, shows its stored item as a heaped mound that fills the opening, and carries the stencil icon and name on all four sides. Barley and Flax stand as upright sheaves when those items are stored in a Supply Barrel.

| Barrel | Prefab | Item | Default build cost |
|---|---|---|---|
| Apple Barrel | `sb_barrel_apple` | `apple` (Valharvest) | 15 Bronze Nails + 6 Fine Wood |
| Tomato Barrel | `sb_barrel_tomato` | `tomato` (Valharvest) | 15 Bronze Nails + 6 Fine Wood |
| Potato Barrel | `sb_barrel_potato` | `potato` (Valharvest) | 15 Bronze Nails + 6 Fine Wood |
| Corn Barrel | `sb_barrel_corn` | `corn` (Valharvest) | 15 Bronze Nails + 6 Fine Wood |
| Pumpkin Barrel | `sb_barrel_pumpkin` | `pumpkin` (Valharvest) | 15 Bronze Nails + 6 Fine Wood |
| Garlic Barrel | `sb_barrel_garlic` | `garlic` (Valharvest) | 15 Bronze Nails + 6 Fine Wood |
| Pepper Barrel | `sb_barrel_pepper` | `pepper` (Valharvest) | 15 Bronze Nails + 6 Fine Wood |
| Rice Barrel | `sb_barrel_rice` | `rice` (Valharvest) | 15 Bronze Nails + 6 Fine Wood |
| Flint Barrel | `sb_barrel_flint` | `Flint` | 15 Bronze Nails + 6 Fine Wood |
| Feathers Barrel | `sb_barrel_feathers` | `Feathers` | 15 Bronze Nails + 6 Fine Wood |
| Resin Barrel | `sb_barrel_resin` | `Resin` | 15 Bronze Nails + 6 Fine Wood |
| Greydwarf Eye Barrel | `sb_barrel_greydwarfeye` | `GreydwarfEye` | 15 Bronze Nails + 6 Fine Wood |
| Bone Fragments Barrel | `sb_barrel_bonefragments` | `BoneFragments` | 15 Bronze Nails + 6 Fine Wood |
| Coal Barrel | `sb_barrel_coal` | `Coal` | 15 Bronze Nails + 6 Fine Wood |
| Tar Barrel | `sb_barrel_tar` | `Tar` | 15 Bronze Nails + 6 Fine Wood |
| Chitin Barrel | `sb_barrel_chitin` | `Chitin` | 15 Bronze Nails + 6 Fine Wood |
| Bloodbag Barrel | `sb_barrel_bloodbag` | `Bloodbag` | 15 Bronze Nails + 6 Fine Wood |
| Entrails Barrel | `sb_barrel_entrails` | `Entrails` | 15 Bronze Nails + 6 Fine Wood |
| Freeze Gland Barrel | `sb_barrel_freezegland` | `FreezeGland` | 15 Bronze Nails + 6 Fine Wood |
| Surtling Core Barrel | `sb_barrel_surtlingcore` | `SurtlingCore` | 15 Bronze Nails + 6 Fine Wood |
| Crystal Barrel | `sb_barrel_crystal` | `Crystal` | 15 Bronze Nails + 6 Fine Wood |
| Bronze Nails Barrel | `sb_barrel_bronzenails` | `BronzeNails` | 15 Bronze Nails + 6 Fine Wood |
| Iron Nails Barrel | `sb_barrel_ironnails` | `IronNails` | 15 Bronze Nails + 6 Fine Wood |
| Water Barrel | `sb_barrel_water` | `water_bucket` (Valharvest) | 15 Bronze Nails + 6 Fine Wood |

The Rice Barrel shows a white rice bed instead of Valharvest's rice plant. Other item-pile barrels sit on a shaded, speckled deeper-layer bed of the stored item, so gaps in the top mound read as a packed interior. Dandelion and Thistle keep a low bed at the stalk bases so the flower heads stay visible. Bone Fragments, Bronze Nails, Iron Nails and Feathers barrels split pile drops into single pieces. Liquids and liquid-in-container items such as Water Buckets, Mead Bases, Meads, Milk and Sap show a circular tinted liquid surface just inside the rim. The Water Barrel uses OdinsFoodBarrels' larger barrel when that prefab is loaded, otherwise a scaled regular barrel, and shows a water surface while it holds water buckets.

`Show Items On Top` and `Visual Item Scale` apply immediately to barrel fills, Supply Barrel stencils and the Water Barrel surface.

## Potion Shelf

| Piece | Prefab | Build cost | Station |
|---|---|---|---|
| Potion Shelf | `sb_potion_shelf` | 10 Elder Bark | none |

Wall-mounted shelf, 6x2 by default. `Allowed Items` starts as `auto` and is filled with `Mead*` potions (not `MeadBase*` fermenter bases) plus `BarleyWine`. Up to 8 stored stacks are shown as bottles.

## Banquet Tables

Banquet Tables accept any item by default. Slot counts stay configurable. Items already saved on a table still load if the allowed list later changes.

| Table | Prefab | Slots | Build cost | Station |
|---|---|---|---|---|
| Banquet Table | `sb_banquet_table` | 4x4 (16) | 6 Fine Wood | Workbench |
| Round Banquet Table | `sb_banquet_table_round` | 6x4 (24) | 10 Fine Wood + 2 Tar + 20 Iron Nails | Workbench |
| Long Banquet Table | `sb_banquet_table_oak` | 8x4 (32) | 20 Fine Wood + 2 Tar + 20 Iron Nails | Workbench |
| Black Marble Banquet Table | `sb_banquet_table_blackmarble` | 6x4 (24) | 6 Black Marble + 3 Copper | Stonecutter |

`Allowed Items` = `auto` means any item. A comma-separated prefab list limits the table to those items. Set `auto`, empty, `*` or `all` to allow anything again.

## Stone Round Table

| Table | Prefab | Slots | Build cost | Station |
|---|---|---|---|---|
| Stone Round Table | `sb_stone_round_table` | 4x3 (12) | 25 Stone | Stonecutter |

Weapons-only display table. Hammers, pitchforks, hoes and cultivators are also accepted. Weapons lie on 12 clock-face positions.

## Hide, Fur and Leather Stacks

Vanilla-style 50-item stacks. They are not containers. Each costs 50 of its item, needs no crafting station, and refunds in full.

| Stack | Prefab |
|---|---|
| Leather Scraps Stack | `sb_stack_leatherscraps` |
| Deer Hide Stack | `sb_stack_deerhide` |
| Troll Hide Stack | `sb_stack_trollhide` |
| Bear Hide Stack | `sb_stack_bjornhide` |
| Wolf Pelt Stack | `sb_stack_wolfpelt` |
| Lox Pelt Stack | `sb_stack_loxpelt` |
| Scale Hide Stack | `sb_stack_scalehide` |
| Asksvin Hide Stack | `sb_stack_askhide` |
| Moose Hide Stack | `sb_stack_moosehide` |
| Seal Pelt Stack | `sb_stack_sealhide` |
| Leather Straps Stack | `sb_stack_leatherstraps` |
| Serpent Scale Stack | `sb_stack_serpentscale` |

## Ingot Pallet and Egg Crate

| Piece | Prefab | Slots | Build cost | Station |
|---|---|---|---|---|
| Ingot Pallet | `sb_ingot_pallet` | 2x1 | 6 Wood | Workbench |
| Egg Crate | `sb_egg_crate` | 4x2 | 10 Wood | Workbench |

The Ingot Pallet is a 1x1 floor piece that accepts metal ingots (`auto`) and shows one vanilla-scale bar per stored ingot, with no visual cap. A full pallet can support another pallet stacked on top. The Egg Crate accepts eggs (`auto`: Chicken Egg, Asksvin Egg, and other `*egg*` items except Dragon Eggs) and shows a pyramid of up to 50 eggs. `Egg Crate 1:1 Mode` shows one egg per stored egg; turn it off to fill the pyramid by how full the crate is.

## Wood Holders

Firewood cradles that store Wood, Fine Wood, Core Wood, Ancient Bark, Yggdrasil Wood and Blackwood, and show vanilla-wood logs as they fill. The cradle is larger than the 0.0.22 rack, posts stay clear of the nested logs, and the supports sit at 20% and 80% of the log length. `Show Items On Top` and `Visual Item Scale` apply immediately.

| Holder | Prefab | Slots | Build cost | Station |
|---|---|---|---|---|
| Wood Holder | `sb_wood_holder_wood` | 2x2 (4) | 8 Wood | Workbench |
| Copper Wood Holder | `sb_wood_holder_copper` | 4x2 (8) | 4 Copper | Forge |
| Bronze Wood Holder | `sb_wood_holder_bronze` | 4x4 (16) | 4 Bronze | Forge |
| Iron Wood Holder | `sb_wood_holder_iron` | 6x5 (30) | 4 Iron | Forge |
| Black Metal Wood Holder | `sb_wood_holder_blackmetal` | 6x6 (36) | 4 Black Metal | Forge |
| Black Marble Wood Holder | `sb_wood_holder_blackmarble` | 7x6 (42) | 6 Black Marble | Stonecutter |
| Crystal Wood Holder | `sb_wood_holder_crystal` | 8x6 (48) | 6 Crystal | Stonecutter |

## Weapon Racks and Wall Arrow Rack

| Piece | Prefab | Slots | Build cost | Station |
|---|---|---|---|---|
| Wall Weapon Rack | `sb_weapon_rack_wall` | 6x1 | 6 Fine Wood + 4 Wood | Workbench |
| Standing Weapon Rack | `sb_weapon_rack_standing` | 4x2 | 8 Fine Wood + 6 Wood | Workbench |
| Wall Arrow Rack | `sb_arrow_quiver_wall` | 1x1 | 2 Bronze Nails + 1 Fine Wood | Workbench |

Weapon racks accept weapons, torches and tools. Stored items hang through slotted head-rest bars. The Wall Arrow Rack accepts arrows and bolts, shows a bundle of up to 20, and mounts them on a fine-wood backing plank. Wall pieces can be placed on walls.

## Config

`BepInEx/config/com.daeth.supplybarrels.cfg`. Configuration Manager changes apply immediately, including barrel fills, the Water Barrel surface, Wood Holder logs, and the other display pieces.

Install the mod on the server and on every client. Gameplay settings (allowed items, container sizes, recipes, categories, enabled flags) are server-synced and admin-only on a dedicated server. Cosmetic settings (`Show Items On Top`, `Visual Item Scale`, `Egg Crate 1:1 Mode`) stay client-local. Dedicated servers skip barrel icon rendering and use the item icon.

- `[General]`: `Show Items On Top` (true), `Visual Item Scale` (1), `Free Banquet Table Builds (Testing)` (false).
- `[Supply Barrel]`: `Allow Weapons Tools And Armor` (false), `Override OdinsFoodBarrels Barrels` (true), `Hide Legacy Specialized Barrels` (true).
- `[Egg Crate]`: `Egg Crate 1:1 Mode` (true).
- `[Container Sizes]`: per-piece Columns and Rows. Every container size stays configurable.
- One section per piece: `Build Table Category`, `Custom Build Category`, `Build Menu Tags`, `Tools`, `Crafting Costs`, `Enabled`, and `Allowed Items` for containers.

The old global `Container Width` / `Container Height` settings are copied once into barrel sizes that are not saved yet. Pieces with their own default grids, including the Egg Crate, are left alone.

Craft From Containers can still pull from these containers. Saved contents always load, even if the allowed list changes later.

## Install

Install on the server and on every client.

**r2modman / Thunderstore Mod Manager:** Import local mod, pick the zip, and choose the Valheim profile. Or install from Thunderstore when the package is published.

**Manual:** put `SupplyBarrels.dll` in `BepInEx/plugins`.

## Build from source

A fresh clone builds without a local Valheim install:

```bash
dotnet build src/SupplyBarrels/SupplyBarrels.csproj -c Release
```

The project restores Jotunn and public Valheim reference packs from NuGet. To compile against a local game install instead:

```bash
dotnet build src/SupplyBarrels/SupplyBarrels.csproj -c Release -p:VALHEIM_INSTALL="/path/to/Valheim"
```

Optional MSBuild properties: `ValheimManaged`, `BepInExCore`, `JotunnDll`.

GitHub Actions builds the same project and uploads a Thunderstore / r2modman zip.

## Source

https://github.com/d-ricke/Valheim-SupplyBarrels
