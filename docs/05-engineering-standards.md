# 05 — Engineering standards

> **Normative.** The rules that keep NTCS Bot AI Support professional: no hacks, no improvised code, no silent errors. Reviews use this document as a checklist.

## 1. Inviolable rules

The NTCS Bot AI Support code **never**:
1. uses Harmony, MonoMod, LuaCs, `IgnoresAccessChecksTo`, publicizers or any other way of accessing `internal`/`private` members of the game. The only exception: the profile's **read-only probe** ([ADR-0011](adr/0011-nt-probe-and-restricted-mode.md)), isolated in `Integration/<Profile>/`;
2. writes to prefabs, treatment suitabilities, another mod's configuration or files outside its scope;
3. calls `AIObjectiveRescueAll.IsValidTarget` (base or static);
4. picks up an item whose root owner is another living character;
5. swallows an exception outside the `Guard`, or uses an empty `try/catch`;
6. keeps mutable static state outside the plugin scope (`Runtime` and the plugin infrastructure: `Log`, `Guard`, official services, all cleared in `Dispose`) or the round scope (`RoundCoordinator`);
7. uses `Task`, `Thread`, `async` or system timers;
8. compares types, orders or objectives by **type-name string**. Use types, `Identifier` and the APIs (`GetOrder<T>`, `HasActiveObjective<T>`);
9. adds a NuGet package to the runtime;
10. spreads a clinical rule outside `NtcsBotAi.Core` or the profile's pack (a duplicated rule is a bug).

## 2. Code

- **Language:** C# 12, `Nullable` enabled, **warnings as errors**, `ImplicitUsings`.
- **Names:** identifiers in English, PascalCase for types and members, camelCase for locals, `I` prefix on interfaces.
- **Files:**
  - one public type per file, named like the type; small types of the **same concept** (e.g. an enum and the record that uses it) may share a file;
  - namespace = project root (`NtcsBotAi.Core`, `NtcsBotAi.Profiles.Neurotrauma`, `NtcsBotAi`); folders organize the files;
  - small files with a single responsibility. When a file grows past ~300 lines, consider splitting it.
- **Comments and documentation** in **English**:
  - `///` on public types and members and relevant internal ones, explaining contract, units and invariants;
  - comments in the body only for the **why** that the code does not show.
- **No magic numbers.** Every constant has a name and a unit in the name or the comment (`ProgressTimeoutSeconds`). Clinical values come from [03-clinical-model.md](03-clinical-model.md).
- **Immutability by default:** `record`/`readonly record struct` for data; collections exposed as `IReadOnlyList`/`IReadOnlyDictionary`.
- **Core and profiles:** no reference to the game; time always by parameter (`double now`); no randomness.
- **Plugin:**
  - every entry point called by the game goes through `Guard.Run`;
  - no LINQ or allocation in paths executed every frame (`Update`, `Act`, coordinator tick), except the sliced perception budget (≤ 4 snapshots per frame);
  - explicit caches with an owner and a TTL.
- **Expected results are not exceptions:** a vanished item, a dead patient and a blocked path become `StepResult`, `ExecutionSignal` or rejection reasons.

## 3. Errors, logs and trace
- **`Log`:**
  - format `[area] message` (the game already prepends `[NtcsBotAi] [NtcsBotAi]`, the package and assembly names);
  - levels `Info` (lifecycle), `Warn` (degradation, missing IDs, version) and `Error` (caught exception, with type and message);
  - limit of 1 message every 5 s per area.
- **`Trace`:** every bot decision (step, choice, rejection with reason, outcome) produces a short, readable entry. **A decision without a trace is a bug** (invariant I-14).
- **Messages to the player** (speech) never expose technical details.

## 4. State and lifecycle
- **Scopes** ([02 §10](02-architecture.md#10-state-and-scopes)):
  - plugin → `Runtime`;
  - round → `RoundCoordinator`;
  - treatment → `TreatmentSession`;
  - objective instance → only the generation and the children.
- **Release:**
  - every acquired resource (ownership, reservation, selection) has an explicit and **idempotent** release;
  - release requires authority (current generation).
- The plugin's `Dispose` leaves the process as if NTCS Bot AI Support had never run (NFR-09).

## 5. Tests
- **Every Core or pack rule has a test.** A rule change without a new or adjusted test does not pass review.
- **Names:** `Unit_Condition_ExpectedResult` (e.g. `NeedleNeverWithoutPneumothoraxOrTamponade`).
- **Tests verify properties and decisions** ("never selects X", "chooses Y when Z"), not implementation details.
- **No dependence on order, clock or randomness.**
- **Fixtures** (`Snap`, `Fx`) are the only way to build patients, medics and items in tests.
- **Plugin changes** require the corresponding scenario of [06-testing-strategy.md](06-testing-strategy.md) to be run and recorded.

## 6. Review (checklist)
- [ ] Respects the inviolable rules (§1) and the dependency rules ([02 §3.2](02-architecture.md#32-dependency-rules-verified)).
- [ ] No duplicated clinical rule; values match 03.
- [ ] Every game entry point protected by `Guard`; no silent `catch`.
- [ ] New state has an owner, a scope and an idempotent release with authority.
- [ ] New decisions appear in the trace with a reason.
- [ ] New or adjusted tests cover the behavior; the whole suite passes.
- [ ] Normative documentation updated alongside (02, 03, ADR, README, CHANGELOG).
- [ ] No magic numbers, no unowned `TODO`, no dead code.

## 7. Git and versioning
- **Branches:** `main` always compiles and passes its tests; work happens in `feat/<topic>` or `fix/<topic>`.
- **Commits** in *Conventional Commits* with an English description, one subject per commit (e.g. `feat(core): selector with threat bands`).
- **Version:** SemVer. `0.x` until the complete v1. Tag `vX.Y.Z` at each release.
- **`CHANGELOG.md`** in *Keep a Changelog* format, with the "Unreleased" section always up to date.

## 8. Change process
1. **Clinical behavior change:** update [03-clinical-model.md](03-clinical-model.md) first, then the code and tests.
2. **Contract, architecture or arbitration constant change:** new or updated ADR → [02-architecture.md](02-architecture.md) → code and tests.
3. **Extension:** follow the recipe in [04-extension-guide.md](04-extension-guide.md).
4. **Bug:** first a test (or scenario) that reproduces it; then the fix at the root cause, never a local workaround.

## 9. Definition of done
A task is done when:
1. the code compiles in the Client and Server builds without warnings;
2. the test suite passes (`0 failures`), including the architecture tests;
3. the affected in-game scenarios have been run and recorded;
4. the normative documentation and `CHANGELOG.md` are up to date;
5. the review (§6) passed;
6. the commit follows §7.
