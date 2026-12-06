# GRK-12 0.3.9

## Faction initialization

- Register the fixed faction portrait before inserting the faction record during `AfterConfigsLoaded`.
- Keep the early portrait attempt isolated so it cannot prevent the alliance and faction core from being registered.
- Retry portrait registration before the faction record during `AfterBootstrap`, repairing partial early registration.
- Extend the early diagnostic event with portrait-record and portrait-descriptor state.

## Validation status

- Source-level control-flow review completed.
- Not compiled against the local Quasimorph assemblies and not verified in-game.
- The next diagnostic run should include the `EarlyFactionCoreRegistration` event and any `RegistrationStageFailed` entries.
