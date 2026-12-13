# SupplyBarrels

Adds 20 storage barrels and a wall-mounted Potion Shelf (12 slots, 6x2, same as OdinsFoodBarrels' Carrot Barrel) to the Hammer, under the **Supply Barrels** tab. Each uses the open-top Carrot Barrel model from OdinsFoodBarrels with a fill of its item in the open top (about 15 small copies in two layers, like OdinsFoodBarrels' onion and turnip barrels), costs 15 Bronze Nails and 6 Fine Wood, is built at a Workbench, is fully refunded when removed, and only accepts its own item. If OdinsFoodBarrels is not loaded, the vanilla barrel is used instead.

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

The seven produce barrels need Valharvest; if a produce item isn't loaded, that barrel is skipped. Ooze and Guck are left out because OdinsFoodBarrels already has barrels for them.

## Potion Shelf

| Piece | Prefab | Build cost | Station |
|---|---|---|---|
| Potion Shelf | `sb_potion_shelf` | 10 Elder Bark (same as Odins Spice Shelf) | none |

A wall-mounted copy of OdinsFoodBarrels' Spice Shelf (`OH_Spice_Shelf`) with the spice jars and ingredients removed. It keeps the shelf's wall placement and shows up to 8 bottles on the bottom shelf board, one per stored stack in slot order, changing as items are added or removed (and staying visible while the shelf is open). Default storage is 6x2 (12 slots). If OdinsFoodBarrels' shelf is not loaded, a wooden chest is used instead.

## Config

`BepInEx/config/com.daeth.supplybarrels.cfg`, laid out like OdinsFoodBarrels' config menu. Changes made in the in-game Configuration Manager apply right away.

- `[General]`: `Show Items On Top` (true), `Visual Item Scale` (1).
- `[Container Sizes]`: for each barrel and the Potion Shelf, `<Barrel> - Columns` (6, range 1-8) and `<Barrel> - Rows` (2, range 1-20). For 4 rows of 6, set `<Barrel> - Rows = 4` for each barrel.
- One section per barrel, named by the barrel (for example `[Apple Barrel]`): `Build Table Category` (Custom), `Custom Build Category` (Supply Barrels), `Build Menu Tags` (Storage), `Tools` (Hammer), `Crafting Costs` (BronzeNails:15:True,FineWood:6:True), plus `Enabled` (true) and `Allowed Items` (that barrel's item; comma-separated prefab names, empty = anything).
- `[Potion Shelf]`: the same entries. Its default `Crafting Costs` is `ElderBark:10:True`. Its `Allowed Items` starts as `auto` and is filled in at load with every `Mead*` potion (not `MeadBase*` fermenter bases) plus `BarleyWine`; edit that list freely, or set it back to `auto`.

If an older SupplyBarrels cfg exists and the new `com.daeth.supplybarrels.cfg` does not, the old settings are copied over on first load.

The old global `Container Width` / `Container Height` settings are no longer used. If they are still in the cfg, their values are copied once into any per-barrel size that isn't saved yet.

Craft From Containers can still pull from these barrels. Saved contents always load, even if the allowed list changes later.

## Install

Must be installed on the server and on every client. In r2modman: Settings > Import/Export > Import local mod, pick the zip, and choose the Valheim profile.
