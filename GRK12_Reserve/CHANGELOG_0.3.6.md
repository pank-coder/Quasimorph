# GRK-12 0.3.6

## Station identity

- Added a custom 128×128 transparent pixel-art GRK-12 emblem at content/Stations/grk12_station_emblem.png.
- Loads the emblem once at bootstrap and attempts to apply it to icon/portrait/logo sprite or texture members on cloned faction, faction-portrait and station descriptors.
- Clones the vanilla Mars station descriptor instead of reusing the original ShuCenter descriptor, avoiding shared-object mutation.
- Logs all sprite/texture candidates if a descriptor exposes no writable icon-like member; the mod falls back to the cloned vanilla visual rather than failing faction registration.

## Weapon rebalance and synchronization

- Reworked base damage, range, accuracy, falloff, magazine, reload, durability, tech tier and shop price for all 13 weapons.
- Standardized weapon roles and firemode profiles; removed the PM's unrealistic four-shot burst and kept the SVD single-shot.
- Kept required ammo classes aligned with their default ammo IDs.
- Synchronized faction equipment reward tech tiers and reward points with each weapon's actual TechLevel and Price using a single balance definition.
- Added WEAPON_BALANCE_0.3.6.md with all 13 final stat profiles and rationale.

## Validation

- Static source review only.
- Not yet built against local Quasimorph 1.0.3 assemblies or tested in-game.
- Verify that the game descriptor exposes a writable icon/portrait field and inspect the emblem in the station/faction UI.
- Reassess effective damage, AP efficiency and encounter difficulty in-game before calling the rebalance final.
