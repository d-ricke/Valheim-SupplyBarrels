# Changelog

All notable changes to SupplyBarrels are listed here. Versions follow the `0.0.x` scheme.

## 0.0.32

Diagnostic follow-up for Valheim 1.0.32. Prefab names are unchanged. Barrel fills, liquid surfaces, stencil labels, stacks, tables, racks and holders stay on their current paths.

- Placed SupplyBarrels pieces no longer leave destroyed child `Renderer`s in Valheim `WearNTear`'s Awake cache. `WearNTear.UpdateBiome()` reads `renderer.bounds` with no destroyed-object check, so a live fill, label, liquid surface or display rebuild could throw `NullReferenceException`. After those visual rebuilds the mod refreshes `WearNTear.m_renderers` from the current child meshes, and `UpdateBiome` prunes any remaining stale entries before vanilla uses them.
- The 23 `No carrot objects found on the OH_Carrots clone` startup warnings are gone. Specialized barrels already hide the cloned `OH_Carrots` shell with the uniform 1x1 barrel, so a clean clone with no leftover carrot children is expected and is logged at Debug.
- Asksvin and Moose hide stacks no longer warn twice that `rug_asksvin` / `rug_moose` have no visible mesh. That expected fallback to the item mesh is logged at Debug, and a rug that already failed the visible-mesh check is not retried on the second registration pass.
- The Wood Holder Blackwood unreadable-mesh fallback is logged at Debug. Size still uses renderer bounds when the mesh cannot be read.
- Alpha-cutout fills keep each item's native clipping shader. Swapping Feathers, Tomato, Dandelion, Carrot or Turnip onto `Custom/Piece` or `Standard` turns the punched cards into solid dark squares. Rice and Potato stay on the static opaque path with no wind sway and no close-up camera fade.
- The Feathers barrel no longer uses the vanilla drop mesh, which reads as dark crumpled fabric. Each plume is a slightly curved 3D feather coloured from the Feathers inventory icon, with outward triangle winding and the same lit opaque Custom/Piece setup as rice grains and marble chunks, packed above a pale feather bed with warm-grey shadow speckles.
- Carrot greens are scaled down on their own `carrot_blast` meshes and the orange roots face out, so the barrel reads as carrots rather than a bush of giant leaves. Whole-carrot scale still respects the 0.50 natural-size floor.
- The Turnip speckled bed is a muted shaded gold-brown instead of stark snow-white.
- Black Marble chunks spread out toward the inner staves like Stone and Flint, and the bed is darkened to match the marble instead of leaving a bright grey ring.
- Dandelion and Thistle barrels pack a dense upright flower fill across the opening, and the plant bed sits lower and darker so it reads as shaded stems under a full barrel of blooms.
- Liquid surfaces use token / word-boundary matching. `Kale` is no longer treated as ale (`"Kale".EndsWith("Ale")`), and names such as `SerpentScale`, `sapling`, `soil` and `foil` stay solid fills.
- The Water Barrel and other clear liquids now use a translucent alpha-blended surface so the wet barrel interior shows through, with a darker wet disc underneath. Milk and thick meads stay mostly opaque.
- Dandelions keep their earlier natural size, stack higher toward the rim, and the yellow flower cards clip at a higher cutoff so the heads read as flowers instead of solid squares.
- Black Marble fills use tumbled roughly-cut cubic chunks with the vanilla Black Marble material, packed out to the inner staves.
- Oats shrink toward the 0.50 floor and pack more densely on the existing oat bed.
- Fill beds keep the same speckled graphic, but the palette is now the item's 1 or 2 dominant visible colours. Two-colour items such as Turnips, Carrots and Dandelions use both hues, shaded down. Single-colour items pair the main colour with a much darker shadow of itself.
- Item fills keep their native emissive and alpha-cutout shaders. Greydwarf Eyes and Thistle keep their glow, and Tomato, Dandelion, Carrot, Turnip and Feather cards clip cleanly again. Only opaque wind/fade crop meshes such as Potato and Rice are rewritten onto a static shader. Fill beds stay on an opaque static shader so they never inherit item cutout or emission.
- Water uses a player-safe alpha-blended shader with white vertex colours so the barrel interior shows through. The Water Barrel wet interior disc has a slight cool blue-teal hue so the submerged wood reads as seen through clear water.
- Black Marble cubes render with outward faces, drop sparkle particles are stripped, and the bed stays dark charcoal instead of sampling the white sparkle texture.
- Oats are exempt from the 0.50 shrink floor. The fill is a dense rice-style mound of tiny grains about 13% of the previous oat size, nestled flush into the existing oat bed with no air gap.
- Yggdrasil Sap liquid surfaces use a vivid luminous Mistlands green matching the Sap icon, instead of the old reddish-amber tint.
- Corn keeps its cob shape and material, but the barrel now stacks more cobs and raises the mound so the pile domes up to and slightly above the rim like Garlic and Blueberries.
- Tar and the other classic barrel supplies stay allowed in a Supply Barrel even if a mod such as Tar Coating retags them as a tool, utility item or weapon. Tar still fills as dark glossy lumps rather than a liquid surface.
- Wood Holders fill the cradle across the full interior width. Logs sit snug against the inner faces of the side posts without clipping, and a full holder stacks up toward the top of the posts.

## 0.0.31

Visual follow-up for 0.0.30 in-game testing. Prefab names are unchanged. Natural-sized Stone, Potatoes with no close-up eclipse, Honey, Bone Fragments, Yellow/Red Mushrooms, Barley/Flax sheaves, weathered wood and four-sided stencil labels stay on their current paths.

- Water Buckets, Mead Bases, Meads, Milk, Sap and other liquids no longer stack bucket, bowl or bottle meshes in a Supply Barrel. Those fills reuse the Water Barrel circular surface just inside the rim, tinted to the liquid: blue-teal water, crimson Healing Mead, golden Tasty/Stamina Mead, emerald Poison Resist, icy cyan Frost Resist, creamy Milk, golden-amber Sap/Oil. The surface updates and clears with the barrel contents.
- Carrot and Turnip leafy greens keep alpha-cutout transparency after wind and camera-fade shaders are stripped. `SanitizeBarrelMaterial` detects cutout from `_Cutoff`, `_ALPHATEST_ON`, the 2400–3000 render queue, `RenderType` tags, vegetation/foliage shaders and `_MainTex` alpha, then rewrites those materials onto Standard cutout instead of opaque `Custom/Piece`. Potato close-up eclipse fade and Rice wind-sway stay fixed on the opaque static path.
- Dandelion and Thistle no longer sink into the raised speckled dome. Upright plants get a low flat bed at the stalk bases so stems and blossoms stand fully visible.
- The general deeper-layer under-bed sits lower, tucked under the bottom/lower third of the top copies. Iron Nails, Bronze Nails and Feathers use darker shadowed bed tones, tighter packing, pile splitting and a gentle shrink toward the `0.50` floor so the barrel reads as brim-full instead of a few oversized pieces over pale sand.

## 0.0.30

Visual follow-up for natural item scale and crop-shader fills. Prefab names are unchanged. The 0.0.29 speckled deeper-layer bed, Vogel golden-angle settled dome, Flint rim spread, Nails, Barley/Flax sheaves, Carrots, weathered barrel wood and four-sided stencil labels stay on their current paths.

- Barrel items now start at their natural in-game dropped size (`1.0`). The 0.0.27–0.0.29 `RoundSize = 0.22` target, the extra uniform `0.86` shrink and the lump `0.84` shrink are gone, so fist-sized Stone, Coal, Flint, Resin, Guck, Ooze, Pumpkins, Potatoes, Tomatoes, Onions and similar drops read at real in-world size. An item shrinks only when its measured extent cannot sit cleanly in the opening (`~0.44` of the opening for round/lump/produce, `~0.75` for long items such as Carrots and Bones), and never below `0.50` of natural dropped scale. The Vogel packer still chooses copy count from each item's real footprint, so natural Stone lands as a handful of real rocks over the speckled bed.
- Raspberry, Cloudberry and the other berries use the same natural-scale rule. Size is taken from the berry body when a stem stretches the mesh. On the uniform barrel the opening is `0.82 m`, so a round body stays at `1.0` while it is at most `0.44 * 0.82 = 0.361 m` across; a larger body shrinks by `0.361 / d` and stops at `0.50`. The old `0.070` opening fraction is no longer a render scale. Vanilla Raspberry uses the Standard shader; the drop is the item prefab, not RaspberryBush.
- Potato and Rice fills no longer vanish in a close-up circular eclipse, and the Rice grain pile no longer sways like field stalks. Cloned item visuals drop `LODGroup`s. Any vegetation, grass, foliage or wind/camera-fade material on cloned items, the Rice grain bed and the universal speckled deeper-layer bed is rewritten onto `Custom/Piece` (fallback `Standard`), copying albedo, colour, normals, cutout and emission while clearing sway, ripple, push and near-camera cull. Vanilla Turnip drops and Carrot greens use `Custom/Vegetation` as well, so those fills get the same static lighting. `Custom/StaticRock` Stone is left alone: its `_RippleDistance` is value noise, not wind.

## 0.0.29

Visual follow-up for packed barrel fills. Prefab names are unchanged. Bukeperries, Pumpkins, Onions, Honey, Tomatoes, Resin, Rice, Bones, Carrots, Greydwarf Eyes, Barley/Flax sheaves, weathered wood and the four-sided stencil labels from 0.0.28 stay on their current paths, with a subtle shaded deeper-layer bed under the item piles.

- Every item-pile barrel rendered through `Visuals.AddItemPile` now gets a domed under-bed of that same item, sitting under the visible top layer. Rice, grain beds, Barley/Flax sheaves and liquids keep their own full-coverage fills. The bed uses a cached 256×256 speckled texture per item, sampled from the icon, mesh albedo or material colour, with berry speckles, pebble clusters, bone flecks or metallic nail flecks as appropriate.
- The 0.0.28 berry bed looked nearly black because it cloned the item shader, multiplied a dark `_Color` by dark vertex colours, and left bump maps on a dome with no UVs. The universal bed follows Rice's lit setup: the item shader, white `_Color`, speckled `_MainTex`, no vertex colours, cleared bump maps, planar UVs and upward-facing normals, so gaps in the top layer read as a packed interior catching torch and ambient light.
- Flint flakes spread to the inner staves. Outer pieces turn so the long axis follows the rim, and the old half-extent pullback no longer leaves an empty ring around the opening. A grey-blue speckled Flint bed sits under the flakes.
- Bronze Nails, Iron Nails and modded nails use the settled dome and a metallic-speckled deeper-layer bed so the barrel reads as brim-full instead of a sparse top layer over a dark void.

## 0.0.28

Visual follow-up for packed barrel fills. Prefab names are unchanged. Flint, Rice, Bones, Carrots, Honey, Tomatoes, Onions, Greydwarf Eyes, Barley/Flax sheaves, weathered barrel wood and the four-sided stencil labels from 0.0.27 stay as they were.

- Settled round fills now use Vogel golden-angle phyllotaxis instead of concentric rings. Copy count comes from area packing of the measured item footprint, so small items pack cheek-to-cheek and large produce lands at a natural low count, with a mesh cap for tiny berries. The continuous parabola `y(r) = yRim + domeH * (1 - (r / rOuter)^2)` and thin-item thickness clamp stay in place so Flint still sits without floating. Yaw and tilt jitter keep the heap from reading as a soldier formation.
- Raspberry, Cloudberry and Bukeperry/Pukeperry barrels pack at about 0.76 of berry diameter on a brighter berry-matched dome bed that sits under the berry equators and fills the gaps. Bed colours are rich raspberry crimson, warm cloudberry amber-gold, mossy violet for Bukeperries/Pukeberries, and deep blueberry indigo. Both `Pukeberries` and `Bukeperries` prefab spellings are accepted.
- Pumpkins and other large produce (`pumpkin`, melon, watermelon, cabbage; seeds excluded) scale to 0.39 of the barrel opening, so a barrel holds a heaped pile of full-sized pumpkins instead of mini-gourds.
- Turnips scale to 0.25 of the opening on the bulb, tumble sideways so the golden bulbs face out and up at rim height, and pack on the same golden-angle dome.

## 0.0.27

Visual follow-up for round fills and tiny berries. Prefab names are unchanged. Flint, Resin, Rice, Cloudberries, Guck, Carrots, Barley/Flax sheaves, weathered barrel wood and the four-sided stencil labels from 0.0.26 stay as they were.

- Every `Shape.Round` item now uses the settled continuous parabolic dome, including Greydwarf Eyes, Pumpkins, Tomatoes and modded round produce. The old two-ring spread that left sparse flat rings, hollow pumpkin centres and oversized tomato toppers is no longer the default. Sheaves, rice, liquids, upright plants and carrots keep their specialized layouts.
- Generic round items scale to 0.22 of the barrel opening (down from 0.32), matching onion/turnip-like packing so tomatoes no longer read as giant melons and pumpkins fill the opening. The innermost dome ring sits close enough to the centre that neighbouring pieces close the crown, while still using at least three copies so no lone piece sticks straight up.
- Raspberries and the other tiny berries sit on a solid bumpy berry-coloured dome bed, using the same organic rice-bed mesh tapered to the inner staves. The bed is tinted from the item material or a dark berry palette with low gloss, sits just beneath the berry surface so Cloudberries stay solid, and fills the wooden floor. Raspberries scale to 0.070 of the opening and nestle into a deep crimson bed so the barrel reads as brimming full.

## 0.0.26

Visual follow-up for settled barrel fills. Prefab names are unchanged. Carrots, Barley/Flax sheaves, weathered barrel wood and the four-sided stencil labels from 0.0.25 stay as they were.

- Lump and berry domes (Resin, Guck, Cloudberries, Ooze, Stone, Coal, Flint, Tar, Clay and the other berries) now place every ring on one continuous shallow parabola `y(r) = yRim + domeH * (1 - (r / rOuter)^2)`. The 0.0.25 crown no longer adds a second `layer == 1` shelf or the extra `0.62 * domeH` lift, so Flint no longer floats and thicker lumps settle into the hollows below. Dome height is also clamped to a fraction of item thickness so thin pieces keep overlapping with no air gaps.
- Raspberries scale to 0.048 of the barrel opening (down from 0.090), size from the body axis when a leaf or stem stretches the mesh, stay as whole drops, and pack into the same settled dome. Supply Barrel, legacy barrels and overridden `OH_Raspberries` all use this `Visuals.AddItemPile` path.
- Onions scale to 0.165 of the opening, stay round even though the Onion drop reuses the turnip mesh, and use the settled dome. `OH_Onions` uses the same path when OdinsFoodBarrels barrels are overridden.
- Turnips scale to 0.210 of the opening from the root body rather than the greens, use a denser settled dome, and fill the opening instead of sitting as a sparse undersized heap. `OH_Turnips` uses the same path.
- The Rice grain bed adds deterministic low-frequency mounds and fine surface irregularity that taper to zero at the inner rim, so poured rice looks uneven while still meeting the staves cleanly.

## 0.0.25

Visual follow-up for uniform barrel fills and stencil labels. Prefab names are unchanged.

- Ooze, Guck, Stone and similar lump fills use a continuous multi-ring parabolic dome that reaches the inner staves, with a rounded crown and no stepped centre heap.
- Raspberries are scaled to berry proportions and packed densely. Blueberries and Cloudberries use matching berry sizes so the three stay consistent.
- Stencil icon and item title appear on all four cardinal sides of dynamic, uniform and static barrels, and clear on every side when the barrel is emptied or the contents change.

## 0.0.24

Visual polish for uniform barrel fills and stave wood. Prefab names are unchanged.

- Item mounds spread toward the inner staves and heap as a multi-item dome instead of a flat ring with one centre topper.
- Cloned item meshes, including stalks, stems and leafy tops, stay above the barrel floor and inside the staves.
- Barley and Flax stand as fuller upright sheaves across the opening. Raspberries, mushrooms, carrots and thistle sit at a visible fill height.
- Uniform barrel wood is slightly darker and more weathered, while charcoal stencil labels stay readable.

## 0.0.23

Folds the Dec 27 local SupplyBarrels work into the 0.0.17 quality pass and 0.0.18–0.0.22 gameplay fixes. Prefab names are unchanged, so existing worlds keep placed pieces and stored items.

### Dynamic Supply Barrel and uniform barrels
- New `sb_barrel_supply` Supply Barrel: starts empty, locks to the first stored item type, and shows a mound of that item plus a charcoal stencil icon and name on the front and back.
- Every specialized `sb_barrel_*` barrel uses the same uniform 1x1 open-top wooden barrel, with a contents mound and stencil label. Placed legacy barrels stay registered and keep their items; they are hidden from the Hammer by default.
- Optional OdinsFoodBarrels override gives `OH_*` food barrels the same uniform look, mound and stencil, and hides them from the Hammer. Placed barrels and items stay.
- Barley and Flax stand as upright sheaves. Other fills spread across the uniform opening and rise as a mound above the rim.
- `Show Items On Top` and `Visual Item Scale` refresh barrel contents, stencils, the Water Barrel, Wood Holders and the other display pieces immediately.

### Stacks, racks and holders
- Ingot Pallet is a 1x1 floor piece that shows one 1:1 vanilla ingot per stored bar, stacks when full, and snaps to floor-tile corners.
- Weapon racks use slotted head-rest bars. Weapons and tools hang through the slots; shields are no longer accepted.
- Wood Holders use a larger cradle with vertical posts, denser nested logs, and clearance so logs stay inside the posts.

### Kept from 0.0.18–0.0.22
- Wall placement for the Wall Arrow Rack, Wall Weapon Rack and Potion Shelf chest fallback, including `m_notOnTiltingSurface = false` and destroyed inherited chest colliders.
- Multiplayer and dedicated-server readiness: server-synced admin gameplay settings, safe saved-item column load, and skipped icon rendering when there is no graphics device.
- Fine-wood backing plank on the Wall Arrow Rack.
- Wood Holder logs matched to vanilla wood, with supports at 20%/80% of the log length and quartered log orientation.

### Performance, config and structure from 0.0.17
- Player inventories are cached as not-ours so pickup, craft and move no longer scan every `Container` on each call. PR #1 filter safety is unchanged: uninitialized and `sb_*` containers are still not cached as foreign, and a restriction error after a barrel is identified still fails closed.
- Egg Crate is excluded from the legacy global `Container Width` / `Container Height` migration so an old 6x2 barrel size cannot overwrite its 4x2 default.
- Valharvest remains a soft BepInEx dependency.
- Hammer tabs: **Supply Barrels**, **Supply Stacks**, **Display Tables**, **Racks & Holders**. A one-time migration moves pieces whose Custom Build Category is still `Supply Barrels` onto the new tabs.
- Shared prefab, station, material and display helpers.
- One `Container.Awake` / `Container.Load` dispatcher, with top-level try/catch on each patch method. The Supply Barrel and uniform-barrel contents display refresh through that dispatcher.
- `BarrelDef` uses a `PieceKind` enum, including the Supply Barrel.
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
