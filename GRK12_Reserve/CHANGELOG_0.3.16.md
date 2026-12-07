# GRK-12 0.3.16

## Faction isolation mode

- Disabled weapon registration, the company tech chip, station creation, station logo loading, faction questline creation, faction rewards and unit drops.
- Disabled custom localization hooks and the large reflection-based diagnostic scan.
- Reduced startup to the faction config patch and idempotent faction registration at `AfterConfigsLoaded` and `AfterBootstrap`.
- GRK-12 now inherits gameplay values and its alliance from the vanilla `RealWare` faction. The record only receives its own ID, an enabled flag and a cloned vanilla descriptor.
- The faction config rewriter now copies the complete `RealWare` row and changes only `Id` and `Enabled`. Unknown columns are no longer left blank.
- The `RealWare` portrait is registered as optional metadata and cannot block the faction core.

## Validation status

- Source-level isolation and diff checks only. The project has not been compiled against the local game assemblies or verified in-game.
- The next launch should show whether the actual faction config resource was intercepted and whether the minimal RealWare clone is available in the main menu registry.
- Re-enable weapons, technology, stations and rewards only after faction visibility is confirmed.
