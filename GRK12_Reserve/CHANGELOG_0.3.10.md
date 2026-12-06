# GRK-12 0.3.10

## Faction initialization and recovery

- Require a complete alliance, fixed portrait, faction record and matching descriptor indexes before treating early faction initialization as successful.
- Register the alliance and fixed portrait before inserting the faction record during `AfterConfigsLoaded`.
- Repair existing alliance, faction and portrait records whose `ContentDescriptor` is missing or inconsistent with the descriptor index.
- Normalize the faction's enabled state, corporate type, alliance link, starting values and drop category on each registration pass.
- Validate record payloads, descriptor indexes, portrait availability and alliance linkage before station and reward registration.
- Remove the one-shot registration flag so interrupted station, barter and reward registration can be retried safely.
- Repair the Mars station even when its record exists but its barter record or receipt lists are missing.
- Add a `MainMenuStarted` diagnostic checkpoint in addition to early and post-bootstrap checks.
- Make faction localization tolerate missing language dictionaries.
- Make Harmony patch installation failures explicit without aborting the remaining mod hooks.

## Validation status

- Repository-level source review and consistency checks completed.
- The project could not be compiled here because this environment has no Quasimorph installation, `Assembly-CSharp.dll`, or .NET SDK.
- In-game verification is still required. The next diagnostic log will show the early, post-bootstrap and main-menu registry states.
