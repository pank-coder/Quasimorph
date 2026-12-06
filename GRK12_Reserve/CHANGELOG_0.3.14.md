# GRK-12 0.3.14

## Faction visibility diagnostics and startup registration

- Register the GRK-12 endgame questline in the early post-config stage as well as in the idempotent post-bootstrap repair pass.
- If the Mars template `SinkholeOasis` has no usable station descriptor, clone the known-good `Paragon` visual descriptor as a fallback. The station record still uses the Mars template's space-object and mission settings.
- Log observed `CustomResources.Load(string)` resource paths so the actual faction-config resource key can be confirmed instead of guessed.
- Inspect the live `MGSC.FactionsScreen` instances and their `_factions`, panel and selection fields at the main menu. This distinguishes a config-record registration from the runtime list actually shown by the UI.
- Replace ambiguous descriptor reference comparisons with explicit reference-identity checks.

## Validation status

- The previous logs confirmed that `grk12_reserve` exists in `Data.Factions`, but did not capture the runtime `MGSC.Factions` collection or any live faction panels.
- The previous launch also failed to create `grk12_mars_pole` because neither a station descriptor for `SinkholeOasis` nor a fallback had been supplied.
- Source changes are not built against the user's local game assemblies or verified in-game yet. A local build and one launch are required to confirm the fallback descriptor and inspect the runtime UI collection.
