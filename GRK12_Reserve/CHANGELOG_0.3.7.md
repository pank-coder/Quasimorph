# GRK-12 0.3.7 — bootstrap recovery hotfix

## Faction loading recovery

- Split `AfterBootstrap` into independent guarded stages for arsenal, company tech chip, faction/station registration and diagnostics.
- A failure in weapon-atlas loading, weapon registration or the tech-chip stage no longer prevents the faction registration stage from running.
- Split faction setup into independently guarded alliance, faction, portrait/logo, questline, station, reward and unit-drop stages.
- Insert the core `FactionRecord` before optional portrait/icon descriptor indexing.
- Move reflection-based logo application until after the corresponding record has been inserted.
- Treat station-template, barter and station-logo errors as station-stage failures; they must not cancel the faction record.
- Add explicit stage-start, stage-complete and stage-failure log entries to identify the exact startup failure.

## Validation still required

- Static source review only; not yet compiled against the user's local Quasimorph 1.0.3 assemblies.
- Rebuild with `GRK12_Reserve/build.bat` and confirm the log contains:
  - `Faction core record inserted.`
  - `Faction registration completed. Faction exists: True`
  - `[PASS] Faction [grk12_reserve] exists.`
- If the faction is still missing, provide the new `GRK12_Diagnostic.log`; it now records the failing bootstrap stage.
