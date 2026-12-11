# Architecture Decision Records (ADR)

Each ADR records **one** decision: context, decision, alternatives and consequences. Accepted ADRs are not rewritten. A new decision that replaces another gets a new ADR, and the old one becomes "Superseded by ADR-XXXX".

| ADR | Decision | Status |
|---|---|---|
| [0001](0001-official-plugin-separate-addon.md) | Official C# plugin, separate from Neurotrauma, without LuaCs/Harmony | Accepted |
| [0002](0002-entry-through-rescue-factory.md) | Entry through the `rescue` order factory, with a subclass of `AIObjectiveRescueAll` | Accepted |
| [0003](0003-shared-facts-local-execution.md) | Shared facts in a coordinator; execution with local authority | Accepted |
| [0004](0004-pure-core-and-modules.md) | Pure core and modules with verified boundaries; one DLL per side | Accepted |
| [0005](0005-typed-protocols-per-profile.md) | Protocols in typed C#, organized in packs per medical profile | Accepted |
| [0006](0006-lifecycle-contract.md) | Ownership by assignment, generations, mandates with milestones, ceiling and dispatch penalty; minimal unload | Accepted |
| [0007](0007-attempts-on-three-axes.md) | Attempts on three axes and evidence by marker | Accepted |
| [0008](0008-threat-bands-and-etr.md) | Selection by threat bands + scoring; resuscitation by ETR | Accepted |
| [0009](0009-single-priority-and-safety.md) | Single priority policy; canonical instance; safety veto | Accepted |
| [0010](0010-server-only-package.md) | Server-only package in multiplayer; Client build only for singleplayer | Accepted |
| [0011](0011-nt-probe-and-restricted-mode.md) | Read-only NT probe by reflection; heuristic/restricted modes; liveness | Accepted |
| [0012](0012-own-test-runner.md) | Own test runner, no packages | Accepted |
| [0013](0013-steps-as-handlers.md) | Execution steps as pluggable handlers | Accepted |
| [0014](0014-acting-medic.md) | Acting medic when the team has no medic | Accepted |
| [0015](0015-medic-first.md) | Medic first; a working owner does not swap; one trip carries several items | Accepted |
| [0016](0016-triage-by-survival-chance.md) | Triage by survival chance (expectant) | Accepted |
| [0017](0017-secure-the-incapacitated.md) | Securing the incapacitated patient: dry place, full physics and equipment | Accepted |
| [0018](0018-surgery-by-bots.md) | Surgery by bots | Accepted |
| [0019](0019-items-from-corpses.md) | Items from a dead character's body | Accepted |
| [0020](0020-continuous-resuscitation-and-emergency.md) | Continuous resuscitation and no forgotten patient | Accepted |
| [0021](0021-steps-during-walks-and-healing-rule.md) | Steps keep running during walks; reach follows the game's healing rule | Accepted |
| [0022](0022-supply-conservation.md) | Supply conservation: observe what heals on its own, price optional care | Accepted |
| [0023](0023-game-api-check-at-load.md) | Check the game API at load; incompatible means off, with the reason | Accepted |

## Template
```
# ADR-XXXX — Title
- **Status:** Proposed | Accepted (date) | Superseded by ADR-YYYY
- **Context:** the problem and the forces at play.
- **Decision:** what was decided, in a verifiable form.
- **Alternatives considered:** and why they lost.
- **Consequences:** gains (+) and costs (−).
- **References:** documents and links.
```
