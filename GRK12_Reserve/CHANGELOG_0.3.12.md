# GRK-12 0.3.12

## Stable 1.0.4 faction registration rewrite

- Clone the installed game's RealWare faction record instead of constructing a partial record. This preserves base-game fields that may be required by the current runtime.
- Clone the Corporation alliance record before applying GRK-12 values.
- Explicitly retain the corporate CEO guard member field from the RealWare template.
- Verify that faction and alliance records are present both by ID lookup and in their enumerable Records collections.
- Resolve the Mars station visual from the descriptor registry when the source StationRecord has a null ContentDescriptor.
- Index the cloned station descriptor under the GRK-12 station ID when the matching descriptor table is available.
- Extend diagnostics to inspect the faction UI type surface and relevant runtime registry members at the main menu.
- Leave weapon definitions, weapon sprites, and company tech-chip registration unchanged.

## Validation status

- Source changes and repository consistency checked.
- Not compiled against the user's local game assemblies and not yet verified in-game. The build must be run on the machine with Quasimorph 1.0.4.590s.969afc6 installed.
