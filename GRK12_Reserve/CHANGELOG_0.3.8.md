# GRK-12 0.3.8

## Faction initialization

- Register the GRK-12 alliance and core faction record during `AfterConfigsLoaded`, before the game completes runtime faction initialization.
- Keep weapons, technology chip, faction rewards, unit drops and the Mars surface station deferred to `AfterBootstrap`, when item registries are available.
- Make faction and alliance descriptor indexing idempotent so a partial early registration can be repaired in the later bootstrap stage.
- Keep the early faction-core path independent from `Data.Portraits`; portrait records and portrait visuals are registered later, after bootstrap.
- Expand diagnostics to report the faction's enabled state, type, alliance link, descriptor and portrait indexes.

## Validation status

- Source-level control-flow review completed.
- Not yet compiled against the local Quasimorph 1.0.3 assemblies or verified in-game.
- A new game may be required to test the faction's appearance, because an existing campaign may already have its runtime faction list serialized.
