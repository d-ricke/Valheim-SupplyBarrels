# SupplyBarrels

Adds 23 storage barrels and a wall-mounted Potion Shelf (12 slots, 6x2, same as OdinsFoodBarrels' Carrot Barrel), plus 12 vanilla-style 50-item hide, fur and leather stacks and 4 Banquet Tables that hold and display whatever is placed on them, to the Hammer, under the **Supply Barrels** tab. Each uses the open-top Carrot Barrel model from OdinsFoodBarrels with a fill of its item in the open top (about 15 small copies in two layers, like OdinsFoodBarrels' onion and turnip barrels), costs 15 Bronze Nails and 6 Fine Wood, is built at a Workbench, is fully refunded when removed, and only accepts its own item. If OdinsFoodBarrels is not loaded, the vanilla barrel is used instead.

## Barrels

| Barrel | Prefab | Build cost |
|---|---|---|
| Apple Barrel | `sb_barrel_apple` | 15 Bronze Nails + 6 Fine Wood |
| Tomato Barrel | `sb_barrel_tomato` | 15 Bronze Nails + 6 Fine Wood |
| Potato Barrel | `sb_barrel_potato` | 15 Bronze Nails + 6 Fine Wood |
| Corn Barrel | `sb_barrel_corn` | 15 Bronze Nails + 6 Fine Wood |
| Pumpkin Barrel | `sb_barrel_pumpkin` | 15 Bronze Nails + 6 Fine Wood |
| Garlic Barrel | `sb_barrel_garlic` | 15 Bronze Nails + 6 Fine Wood |
| Pepper Barrel | `sb_barrel_pepper` | 15 Bronze Nails + 6 Fine Wood |
| Rice Barrel | `sb_barrel_rice` | 15 Bronze Nails + 6 Fine Wood |
| Resin Barrel | `sb_barrel_resin` | 15 Bronze Nails + 6 Fine Wood |
| Greydwarf Eye Barrel | `sb_barrel_greydwarfeye` | 15 Bronze Nails + 6 Fine Wood |
| Bone Fragments Barrel | `sb_barrel_bonefragments` | 15 Bronze Nails + 6 Fine Wood |
| Coal Barrel | `sb_barrel_coal` | 15 Bronze Nails + 6 Fine Wood |
| Tar Barrel | `sb_barrel_tar` | 15 Bronze Nails + 6 Fine Wood |
| Chitin Barrel | `sb_barrel_chitin` | 15 Bronze Nails + 6 Fine Wood |
| Bloodbag Barrel | `sb_barrel_bloodbag` | 15 Bronze Nails + 6 Fine Wood |
| Entrails Barrel | `sb_barrel_entrails` | 15 Bronze Nails + 6 Fine Wood |
| Freeze Gland Barrel | `sb_barrel_freezegland` | 15 Bronze Nails + 6 Fine Wood |
| Surtling Core Barrel | `sb_barrel_surtlingcore` | 15 Bronze Nails + 6 Fine Wood |
| Crystal Barrel | `sb_barrel_crystal` | 15 Bronze Nails + 6 Fine Wood |
| Flint Barrel | `sb_barrel_flint` | 15 Bronze Nails + 6 Fine Wood |
| Feathers Barrel | `sb_barrel_feathers` | 15 Bronze Nails + 6 Fine Wood |
| Bronze Nails Barrel | `sb_barrel_bronzenails` | 15 Bronze Nails + 6 Fine Wood |
| Iron Nails Barrel | `sb_barrel_ironnails` | 15 Bronze Nails + 6 Fine Wood |

The Rice Barrel shows plain white rice (a grain bed with scattered grains) instead of Valharvest's rice plant. The Bone Fragments, Bronze Nails and Iron Nails barrels split their pile-style drop models into single pieces and spread those over the top. Each barrel's build-menu icon is a rendered picture of the filled barrel, in the style of OdinsFoodBarrels' barrel icons (the item icon is used only if rendering fails).

The eight produce barrels (including Rice) need Valharvest; if a produce item isn't loaded, that barrel is skipped. Ooze and Guck are left out because OdinsFoodBarrels already has barrels for them.

## Potion Shelf

| Piece | Prefab | Build cost | Station |
|---|---|---|---|
| Potion Shelf | `sb_potion_shelf` | 10 Elder Bark (same as Odins Spice Shelf) | none |

A wall-mounted copy of OdinsFoodBarrels' Spice Shelf (`OH_Spice_Shelf`) with the spice jars and ingredients removed. It keeps the shelf's wall placement and shows up to 8 bottles on the bottom shelf board, one per stored stack in slot order, changing as items are added or removed (and staying visible while the shelf is open). Default storage is 6x2 (12 slots). If OdinsFoodBarrels' shelf is not loaded, a wooden chest is used instead.

## Banquet Tables

| Table | Prefab | Based on | Slots | Build cost | Station |
|---|---|---|---|---|---|
| Banquet Table | `sb_banquet_table` | Table | 4x4 (16) | 6 Fine Wood | Workbench |
| Round Banquet Table | `sb_banquet_table_round` | Round table | 6x4 (24) | 10 Fine Wood + 2 Tar + 20 Iron Nails | Workbench |
| Long Banquet Table | `sb_banquet_table_oak` | Long heavy table | 8x4 (32) | 20 Fine Wood + 2 Tar + 20 Iron Nails | Workbench |
| Black Marble Banquet Table | `sb_banquet_table_blackmarble` | Black marble table | 6x4 (24) | 6 Black Marble + 3 Copper | Stonecutter |

Each banquet table is a copy of the matching vanilla table that works as a container. The number of slots follows the size of the tabletop, and every stored stack is shown on the tabletop in the position of its inventory slot. The display updates as items are added or removed, and stays visible while the table is open. The build costs and stations match the vanilla tables, and removing a table refunds its materials in full. The tables appear in the Hammer under **Supply Barrels**, and each has a rendered build-menu icon.

On the rectangular tables the slots are laid out as a loose hex grid: on the default 4-row tables the middle two rows are shifted by half a column, and each slot is then nudged by up to 10% of the slot spacing and turned a little. The nudge is fixed per table and slot, so items don't jump around when the table refreshes or the world reloads. On the Round Banquet Table the slots fill from the centre outward: the first slot is in the centre, the next 4 form a tight ring around it, then rings of about 8 and 12 toward the rim, with the same jitter. If the Round Banquet Table's slot count is changed in the config, the rings adapt to the new count.

To make the table look abundant, berries and other tiny items are shown as a cluster of 5-6 per slot, apples and other medium handheld items as a group of 2-3, and bowls, plates, stews, pies and similar dishes as one item at about twice the previous size. Other items are shown once at their normal tabletop size. Every copy rests on the tabletop.

Any item can be placed on a banquet table: food, meads, mugs, trophies, materials or anything else. Items already saved on a table are never removed when it loads.

## Stone Round Table

| Table | Prefab | Based on | Slots | Build cost | Station |
|---|---|---|---|---|---|
| Stone Round Table | `sb_stone_round_table` | Round table, scaled to 1.30x radius (same height) | 4x3 (12) | 25 Stone | Stonecutter |

The Stone Round Table is built on the Round Banquet Table (same placement, container and interaction), with a 30% larger radius, but its wooden top and legs are replaced by a single round stone slab with a chiseled beveled edge on a carved octagonal stone pedestal. It only accepts weapons (one-handed weapons, two-handed weapons, two-handed left-hand weapons and bows) plus hammers, pitchforks, hoes and cultivators (the vanilla Hammer, Hoe and Cultivator, and any modded item whose name contains hammer, hoe, pitchfork or cultivator); anything else is refused with "Stone Round Table only accepts weapons". Items already saved on it are never removed when it loads.

Its surface uses a generated 64x64 granite texture in slightly darkened warm-neutral greys, bilinear filtered for a softer stone look and scaled to match the texel density of the vanilla stone floor tiles, with a matching normal map for stone grain. It is one continuous slab, with no mortar lines, block seams or tile boundaries. Its display uses 12 fixed clock-face positions, one every 30 degrees, starting at 12 o'clock and going clockwise. Each of the 12 inventory grid slots maps directly to one clock-face position (slot order is row by row, left to right, top to bottom), and the weapon in a grid slot appears at that position. If you leave a grid slot empty, that position on the table stays empty, unless a stacked duplicate fills it: when a stacking mod merges several identical weapons into one slot, the extra copies fill the empty positions from the end of the dial backwards, starting at 11 o'clock and then 10, 9 and so on, so they do not move around as weapons are added to earlier grid slots. Extra copies are shown whether the stack is stored as one item with a stack size above 1 or as separate items in the same slot, and a weapon whose saved grid position falls outside the 12 dial positions is shown in the highest free position instead of being dropped. Axes, pickaxes and spears lie with the handle or butt at the rim and the head or point pointing inward, like the swords. Weapons keep their normal size. A long weapon such as a spear, which would otherwise run past the centre, is moved outward along its line, but only until its butt end extends about 0.25 m past the outer rim. A full-size spear is longer than the table's radius, so with its butt about 0.25 m off the rim its point crosses past the centre. The positions stay fixed no matter how many weapons are shown; up to 12 weapons are displayed. Every weapon lies flat and points radially, with its handle toward the rim and its tip toward the centre, plus or minus 3.5 degrees of jitter, at normal size. The display redraws when a stack size changes. While `Free Banquet Table Builds (Testing)` is true, it is free to build like the other banquet tables.

## Hide, Fur and Leather Stacks

| Stack | Prefab | Build cost | Station |
|---|---|---|---|
| Leather Scraps Stack | `sb_stack_leatherscraps` | 50 Leather Scraps | none |
| Deer Hide Stack | `sb_stack_deerhide` | 50 Deer Hide | none |
| Troll Hide Stack | `sb_stack_trollhide` | 50 Troll Hide | none |
| Bear Hide Stack | `sb_stack_bjornhide` | 50 Bear Hide | none |
| Wolf Pelt Stack | `sb_stack_wolfpelt` | 50 Wolf Pelt | none |
| Lox Pelt Stack | `sb_stack_loxpelt` | 50 Lox Pelt | none |
| Scale Hide Stack | `sb_stack_scalehide` | 50 Scale Hide | none |
| Asksvin Hide Stack | `sb_stack_askhide` | 50 Asksvin Hide | none |
| Moose Hide Stack | `sb_stack_moosehide` | 50 Moose Hide | none |
| Seal Pelt Stack | `sb_stack_sealhide` | 50 Seal Pelt | none |
| Leather Straps Stack | `sb_stack_leatherstraps` | 50 Leather Straps | none |
| Serpent Scale Stack | `sb_stack_serpentscale` | 50 Serpent Scale | none |

Vanilla-style material stacks, like the wood stack: they are not containers and cannot be opened. Each costs 50 of its item, needs no crafting station, and gives all 50 back when removed. They appear in the Hammer under **Supply Barrels**. Each is shown as a layered pile of that item: 10 slightly turned layers of hides, pelts or straps, or a mound of 14 serpent scales. If an item is not found, that stack is skipped and a warning is logged.

## Config

`BepInEx/config/com.daeth.supplybarrels.cfg`, laid out like OdinsFoodBarrels' config menu. Changes made in the in-game Configuration Manager apply right away.

- `[General]`: `Show Items On Top` (true), `Visual Item Scale` (1). Both also apply to the items shown on the Banquet Tables.
- `[General]`: `Free Banquet Table Builds (Testing)` (false by default). While true, all four Banquet Tables and the Stone Round Table cost nothing and need no crafting station, so they show up in the Hammer from the start, even before Tar, Black Marble or a Stonecutter has been found. Set it to true to make them free for testing; while false, each table uses its normal `Crafting Costs` and crafting station. Changing it takes effect right away.
- `[Container Sizes]`: for each of the 23 barrels and the Potion Shelf, `<Barrel> - Columns` (6, range 1-8) and `<Barrel> - Rows` (2, range 1-20), and for each Banquet Table its own default size (4x4, 6x4, 8x4 or 6x4). On first load after this update, a banquet table size that is still the old default (4x2, 3x3, 8x2 or 6x2) is moved to the new default once. For 4 rows of 6, set `<Barrel> - Rows = 4` for each barrel.
- One section per barrel, named by the barrel (for example `[Apple Barrel]`): `Build Table Category` (Custom), `Custom Build Category` (Supply Barrels), `Build Menu Tags` (Storage), `Tools` (Hammer), `Crafting Costs` (BronzeNails:15:True,FineWood:6:True), plus `Enabled` (true) and `Allowed Items` (that barrel's item; comma-separated prefab names, empty = anything).
- `[Potion Shelf]`: the same entries. Its default `Crafting Costs` is `ElderBark:10:True`. Its `Allowed Items` starts as `auto` and is filled in at load with every `Mead*` potion (not `MeadBase*` fermenter bases) plus `BarleyWine`; edit that list freely, or set it back to `auto`.

- One section per Banquet Table (for example `[Round Banquet Table]`): the same entries as a barrel. Its `Allowed Items` is `auto` by default, which means any item. A comma-separated list of item prefab names limits it to those items. Set it back to `auto` (or leave it empty, or use `*` or `all`) to allow anything again.

- One section per stack (for example `[Deer Hide Stack]`): `Build Table Category` (Custom), `Custom Build Category` (Supply Barrels), `Build Menu Tags` (Misc), `Tools` (Hammer), `Crafting Costs` (for example `DeerHide:50:True`) and `Enabled` (true). Stacks have no `Allowed Items` or `[Container Sizes]` entries.

If an older SupplyBarrels cfg exists and the new `com.daeth.supplybarrels.cfg` does not, the old settings are copied over on first load.

The old global `Container Width` / `Container Height` settings are no longer used. If they are still in the cfg, their values are copied once into any per-barrel size that isn't saved yet.

Craft From Containers can still pull from these barrels. Saved contents always load, even if the allowed list changes later.

## Install

Must be installed on the server and on every client. In r2modman: Settings > Import/Export > Import local mod, pick the zip, and choose the Valheim profile.
