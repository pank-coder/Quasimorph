# GRK-12 0.3.15

## Restore the vanilla RealWare faction visuals

- Removed the step that copied the custom 12x12 GRK-12 station emblem onto the faction and faction-portrait descriptors.
- GRK-12 now keeps the faction descriptor cloned from vanilla `RealWare` and the portrait descriptor cloned from `faction_RealWare`.
- Kept custom station-emblem loading and application isolated to the Mars surface station descriptor.

## Validation status

- Source-level change only. The mod has not been built against the local game assemblies or verified in-game yet.
- Rebuild and launch the game to check whether GRK-12 now appears in the faction list with the vanilla RealWare visuals.
