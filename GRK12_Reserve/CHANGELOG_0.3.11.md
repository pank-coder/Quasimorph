# GRK-12 0.3.11

## Faction initialization follow-up

- Keep early faction registration independent from `Data.Portraits`, which may not be ready at `AfterConfigsLoaded`.
- Register and validate the alliance and faction record before runtime faction initialization.
- Attempt fixed-portrait registration early when possible, but treat it as optional metadata rather than a prerequisite for faction identity.
- Retry fixed-portrait registration after bootstrap, before transition to the main menu.
- If portrait registration fails, preserve the valid faction and emit a dedicated diagnostic warning instead of aborting station and reward registration.

## Validation status

- Source-level control-flow and repository consistency checks completed.
- Not compiled against the local Quasimorph assemblies and not verified in-game; this environment has no .NET SDK or game installation.
