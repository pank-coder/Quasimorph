# GRK-12 weapon balance — 0.3.6

This pass aligns weapon identity, combat role, unlock tier, shop value, magazine, reload and faction rewards. All prices below are Dignitas values. Damage is the weapon record's base min–max per cast, before ammunition and firemode modifiers.

## Balance table

| Weapon | Tech | Price | Base damage | Crit damage | Range | Bonus accuracy | Falloff | Magazine | Reload | Durability | Modes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| ПМ | 1 | 90 | 14–22 | 150% | 5 | +12% | 0.22 | 8 | 2 | 90 | pistol_1 |
| АПС | 2 | 175 | 16–24 | 155% | 5 | +10% | 0.22 | 20 | 3 | 100 | pistol_1, pistol_3 |
| АКС-74У | 2 | 190 | 18–27 | 155% | 8 | +16% | 0.18 | 30 | 3 | 105 | rifle_1, rifle_3 |
| АК-74 | 3 | 290 | 23–34 | 165% | 10 | +18% | 0.15 | 30 | 3 | 130 | rifle_3, rifle_6 |
| ПП-19 «Бизон» | 3 | 250 | 15–23 | 165% | 7 | +11% | 0.22 | 64 | 4 | 120 | pistol_3, pistol_5 |
| РПК-74 | 4 | 400 | 23–35 | 170% | 11 | +20% | 0.14 | 45 | 4 | 165 | rifle_5, rifle_8 |
| АС «Вал» | 4 | 450 | 22–33 | 180% | 9 | +21% | 0.15 | 20 | 3 | 130 | rifle_1, rifle_3 |
| КС-23 | 4 | 360 | 31–48 | 165% | 5 | +10% | 0.24 | 4 | 5 | 90 | shotgun_narrow_1, shotgun_wide_1 |
| ПКМ | 5 | 560 | 22–34 | 175% | 12 | +13% | 0.15 | 100 | 5 | 190 | rifle_5, rifle_8 |
| СВД | 5 | 600 | 38–56 | 200% | 12 | +32% | 0.09 | 10 | 4 | 120 | rifle_1 |
| ВСС «Винторез» | 5 | 590 | 28–40 | 190% | 9 | +28% | 0.12 | 10 | 3 | 115 | rifle_1, rifle_3 |
| ОЦ-14 «Гроза» | 5 | 500 | 24–36 | 170% | 9 | +17% | 0.16 | 20 | 3 | 125 | rifle_3, rifle_6 |
| РПГ-6 | 5 | 700 | 55–100 | 160% | 6 | +7% | 0.20 | 1 | 5 | 60 | launcher_1 |

## Critical chance and ammo

Weapon base critical chance is set to 0 for all 13 records because the selected ammunition supplies the critical chance. Each weapon carries its own critical-damage multiplier in the table above. This avoids stacking a second, hidden critical-chance value on top of the ammo's value.

| Weapons | Required ammo | Default ammo | Traits |
|---|---|---|---|
| ПМ, АПС, Бизон | Bullets | small_basic_ammo | — |
| АКС-74У, АК-74, РПК-74, АС «Вал», ПКМ, СВД, ВСС, Гроза | Heavy | rifle_basic_ammo | RPK/PKM: bipod; AS Val/VSS: suppressor; SVD/VSS: optic_sight; PKM: suppressive_fire |
| КС-23 | Shells | shotgun_shrapnel_ammo | single_load |
| РПГ-6 | Rocket | rocket_basic_ammo | single_load |

## Role and progression

- Tier 1 — ПМ: inexpensive backup pistol; one precise shot, small magazine and short effective range.
- Tier 2 — АПС / АКС-74У: compact automatic weapons. The APS trades range and bullet power for a 20-round magazine and short burst; the AKS-74U is a short carbine with rifle ammunition.
- Tier 3 — АК-74 / Бизон: the AK-74 is the general-purpose rifle; the Bizon specializes in sustained close-range fire through its 64-round magazine and weaker per-cast damage.
- Tier 4 — РПК-74 / АС «Вал» / КС-23: the RPK offers stable sustained fire with a bipod; the AS Val is a quieter, shorter-range rifle; the KS-23 has high per-shot damage but only four shells and a slow reload.
- Tier 5 — ПКМ / СВД / ВСС / Гроза / РПГ-6: heavy sustained fire, precision, suppressed precision, compact bullpup assault and explosive single-shot roles respectively.

## Synchronization rules

1. Weapon record TechLevel and faction equipment reward tier now come from the same WeaponDefinition.
2. Weapon shop Price and faction reward Points now come from the same WeaponDefinition.
3. Required ammo classes match their default ammunition: Bullets → small_basic_ammo; Heavy → rifle_basic_ammo; Shells → shotgun_shrapnel_ammo; Rocket → rocket_basic_ammo.
4. Firemode IDs are vanilla reference IDs. Burst weapons use burst profiles appropriate to their role; the PM and SVD remain single-shot.
5. The VSS and SVD use optic_sight; the RPK-74 and PKM use bipod; the AS Val and VSS use the valid suppressor weapon trait; the RPG-6 retains single_load.
6. The RPG-6 remains tied to the requested RPG-77-like vanilla model and rocket ammunition.

## Reference basis and caveats

The official Quasimorph weapon reference describes ranged damage per weapon cast before ammunition and character modifiers. The Mod Tool reference documents the final damage formula, range/accuracy modifiers, weapon casts per firemode, and base-game firemode records. This rebalance uses those game concepts and vanilla tier/price bands as guide rails, not a claim that these fictional GRK-12 weapons are exact copies of any one vanilla record.

- [Official Quasimorph weapons reference](https://quasimorph.wiki.gg/wiki/Weapons)
- [Quasimorph Mod Tool guide](https://github.com/Raigir/Quasimorph-Mod-Tool/blob/master/GUIDE.md)
- [Base-game firemode reference](https://github.com/Raigir/Quasimorph-Mod-Tool/blob/master/ref/base/firemodes.txt)
- [Base-game ammo reference](https://github.com/Raigir/Quasimorph-Mod-Tool/blob/master/ref/base/ammo.txt)

Values still require an in-game balance pass. The exact practical damage and AP efficiency should be checked in tooltips and several real encounters after the first build.
