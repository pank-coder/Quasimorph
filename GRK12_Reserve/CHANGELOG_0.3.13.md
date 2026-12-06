# GRK-12 0.3.13

## Register the faction before runtime initialization

- Inject the GRK-12 row into the game's `config_factions` resource through a Harmony postfix on `CustomResources.Load(string)`.
- The faction is now present when `ConfigLoader` parses the faction table, instead of being introduced only by `Data.Factions.AddRecord` after the table has already been loaded.
- Keep the existing post-config registration as an idempotent descriptor/alliance setup and fallback for builds that expose a different resource path.
- Use a postfix rather than claiming the `ResourcesLoad` hook's first non-null response, so the faction-table rewrite can compose with other config-rewriting mods.
- The appended row is generated from the live table header and is skipped when the ID already exists.

## Validation status

- Source-level checks: table parsing preserves the original line ending style, validates required columns, avoids duplicate IDs, and leaves the original resource untouched on failure.
- Not compiled against the user's local Quasimorph assemblies and not yet verified in-game. Run `build.bat` locally and confirm the new `config_factions` injection message in `Player.log`.
