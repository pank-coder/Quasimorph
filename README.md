# ГРК-12 «РЕЗЕРВ» — Quasimorph

Исходный проект мода ГРК-12 «РЕЗЕРВ» для Quasimorph Stable 1.0.3. Текущая подготовительная версия — 0.3.10.

## Сборка

1. Установите .NET SDK 8.
2. При необходимости скопируйте `GRK12_Reserve/Directory.Build.user.props.example` в `GRK12_Reserve/Directory.Build.user.props` и укажите путь к установленной игре.
3. Запустите `GRK12_Reserve/build.bat`.

Сборка копирует DLL, manifest и ресурсы в `LocalUserPresets/GRK12_Reserve`.

## Структура

- `GRK12_Reserve/src/GRK12` — исходники.
- `GRK12_Reserve/content` — ресурсы, которые копируются в папку мода; 13 иконок оружия берутся из единого атласа `Weapons/grk12_weapon_atlas.png`, а знак станции хранится в `Stations/grk12_station_emblem.png`; наземная станция основана на марсианском `SinkholeOasis`.
- `GRK12_Reserve/references` — исходные листы концептов оружия; в игровой пакет не копируются.

Изменения 0.3.10 описаны в `GRK12_Reserve/CHANGELOG_0.3.10.md`; изменения 0.3.7 — в `GRK12_Reserve/CHANGELOG_0.3.7.md`; полный состав 0.3.6 — в `GRK12_Reserve/CHANGELOG_0.3.6.md`; параметры оружия — в `GRK12_Reserve/WEAPON_BALANCE_0.3.6.md`. Предыдущие изменения — в файлах `CHANGELOG_*.md`.
