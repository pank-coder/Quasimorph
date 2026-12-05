# GRK-12 0.3.6

## Station identity

- Finalized the Quasimorph-style green CRT half-star icon at `content/Stations/grk12_station_emblem.png`. The full PNG canvas is exactly 12×12 pixels including transparent padding; hard-edged pixels with a subdued dark-green half and phosphor-green half, no glow, gradients or antialiasing.
- Loads the emblem once at bootstrap and attempts to apply it to icon/portrait/logo sprite or texture members on cloned faction, faction-portrait and station descriptors.
- Uses the vanilla Mars surface military outpost SinkholeOasis as the station template (not the orbital ShuCenter), and clones its surface descriptor so the vanilla station is not mutated.
- Preserves the SinkholeOasis surface mission, station type, Mars location, population and item-drop settings; the GRK-12 station remains capturable.

- Sets station PowerGain to 2 and TechLevelGain (science/technology progression) to 2.
- Copies the base surface outpost's barter setup and adds corporate science receipts: lab_basic, device_science, use_science and lab_engineer. This enables research disks, scientific equipment, prototype schematics and technology progress through station production.

## Weapon atlas

- Replaces the old JFIF sheet with the newly uploaded transparent PNG atlas at content/Weapons/grk12_weapon_atlas.png.
- Keeps a single shared atlas file; 13 independent in-memory Sprite pairs are created from its 4×4 cells at runtime, without exporting individual weapon images.
- Stops the near-white color keying step so light weapon highlights are preserved; the PNG alpha channel supplies the transparent background.

## Bootstrap resilience

- Split AfterBootstrap into independent guarded stages for weapon registration, company tech chip and faction/station setup. An error loading one stage no longer skips the later faction registration call.
- Split faction registration into guarded alliance, core faction, portrait/logo, questline, station, reward and unit-drop stages.
- Insert the core faction record before optional descriptor/portrait indexing and before station registration.
- Apply logo sprites only after the records exist; a failed reflection-based icon assignment keeps the original image instead of cancelling faction creation.
- Log the exact failing stage and write it to the GRK-12 diagnostic log for the next test.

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
