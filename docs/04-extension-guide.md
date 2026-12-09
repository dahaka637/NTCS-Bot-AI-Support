# 04 — Extension guide

> Recipes for evolving NTCS Bot AI Support **without modifying the core**. Each recipe lists files, steps, mandatory tests and pitfalls. Every extension also follows the [engineering standards](05-engineering-standards.md), including the definition of done (§9 there).
> Extension points: [02-architecture.md §8](02-architecture.md#8-extension-points).

## R1 — Add a condition or intervention to an existing pack

**When:** a new first-aid treatment (e.g. adding `mannitol` to the circulation pack).

1. **Document first** in [03-clinical-model.md](03-clinical-model.md):
   - a line in the catalog (§7 or §8);
   - evidence (§6);
   - failure risk (§11).

   Values must come from the medical mod's code, with a reference (source file).
2. Add the new IDs to `NtIds` (never a loose string in the pack).
3. In the pack (`src/NtcsBotAi.Profiles.Neurotrauma/Packs/<Domain>Pack.cs`), create the `ConditionDef`/`InterventionDef`:
   - `Blocker` with a **readable reason**;
   - `Evidence` with the execution signal **and** the failure signal, when one exists;
   - `FailureHarm` consistent with §11;
   - `NeedsModProcessing = true` if the benefit depends on the NT's physiology loop (drugs with delivery over time);
   - `UsesProfileHandler = true` if execution depends on the mod's (C#) handler; `false` if the effect is XML-only;
   - `RequiredContent` (item → required contents) for items that need contents (tank, antiseptic);
   - `Etr` if it is a resuscitation intervention ([03 §5](03-clinical-model.md#5-resuscitation)).
4. **Tests** (`tests/NtcsBotAi.Tests/Profiles/Neurotrauma/<Domain>Tests.cs`):
   - a positive selection test (the classic case chooses the intervention);
   - one test per blocker ("never do");
   - a risk test, if `FailureHarm > 0`;
   - make sure `CatalogTests.InstalledNt_ContainsAllIds` passes with `NTCS_CONTENT_DIR` **and** `BAROTRAUMA_CONTENT_DIR` set (without them, the test shows up as `SKIPPED`).
5. Add an in-game scenario in [06-testing-strategy.md](06-testing-strategy.md) if the intervention has a new execution step or an item with contents (battery, tank).

**Pitfalls:**
- a missing reading counts as 0: a "low" value condition requires presence;
- `ApplyTreatment` requires a real `Limb`, and some interventions require the torso;
- doses delivered over time need a correct `DeliverySeconds`, otherwise they cause a double dose.

## R2 — Create a new protocol pack

**When:** a new domain (e.g. `surgery` in the future).

1. Write an ADR if the pack requires new core behavior (e.g. procedures with chained stages).
2. Create `Packs/<Domain>Pack.cs`, implementing `IProtocolPack` (unique `Id`, conditions and interventions).
3. Register the pack in `NeurotraumaProfile.Packs`. The order of the list does not matter: selection is by band, scoring and tie-break.
4. If the domain needs new steps (e.g. incision → retraction → repair), also follow recipe R5.
5. **Tests:**
   - the pack's suite;
   - `CatalogTests.AllDefaultIdsAreNonEmptyAndUnique` keeps passing (unique IDs across packs).

## R3 — Update to a new Neurotrauma version

**When:** NT CS releases a version that renames IDs or changes item rules.

1. Run the game with the new version: `ntcsbotai status` lists the `ValidationReport` (entries disabled by missing ID) and the version warning.
2. Run `CatalogTests.InstalledNt_ContainsAllIds` with `NTCS_CONTENT_DIR` pointing to the new version's content folder and `BAROTRAUMA_CONTENT_DIR` to the game's `Content` folder.
3. For each changed ID, update `NtIds`. For each changed rule (skill requirement, effect, failure), update the pack **and** [03-clinical-model.md](03-clinical-model.md), with a reference to the new code.
4. Check that the profile's assumptions still hold:
   - `ApplyTreatment` still has the NT's prefix;
   - clinical state in afflictions;
   - `NTHuman.NTHumans` and `NTConfig` with the same shape.

   If the probe falls back to the heuristic, adjust the `NtProbe` (shape of the types) and document it.
5. Update `NeurotraumaProfile.SupportedVersions` and `CHANGELOG.md`.

## R4 — Create a new medical profile

**When:** supporting another medical mod, the base game without a mod, or the author's own medical overhaul.

1. **ADR** describing the target mod and the assumptions: where the clinical state lives, how items apply effects, how to detect readiness.
2. **Pure project:** `src/NtcsBotAi.Profiles.<Mod>/`, referencing only the Core, with:
   - `<Mod>Ids`;
   - `<Mod>Profile : IMedicalProfile` (package name, Workshop IDs, supported versions, `Packs`, blood type mapping, contamination tags);
   - `Packs/*` (with the `Etr` functions, if the mod has resuscitation).
3. **Runtime integration**, in `src/NtcsBotAi.Plugin/Integration/<Mod>/`:
   - `<Mod>Probe : IMedicalRuntimeProbe`: read-only, guarded, with a heuristic mode and the mod's readiness heuristic;
   - `<Mod>ItemInspector : IItemInspector`: readiness, charges and contents of the mod's items.
4. **Composition:** in `NtcsBotAiPlugin`, choose the profile by the active content package. If two profiles are active at the same time, degrade with a warning (profiles are not mixed).
5. **Packaging:**
   - today the NT CS `Dependency` is mandatory (without it, the package does not even load). A second profile requires revisiting this in an ADR, with the profile chosen in the composition root, **never** by `<Conditional>` in `MainAssemblyInfo`, which prevents unloading ([ADR-0010](adr/0010-server-only-package.md));
   - include the profile project in the Client/Server csproj files.
6. **Tests:** `ArchitectureTests.Profiles_ReferenceOnlyCoreAndBcl` now covers the new project; suite for the profile's packs.

## R5 — Create a new execution step

**When:** a new physical action (e.g. laying the patient on a stretcher; surgical stages).

1. Add the value to `SessionStep` and create `src/NtcsBotAi.Plugin/AI/Steps/<Name>Step.cs`, implementing `IStepHandler` ([02 §6.6](02-architecture.md#66-execution-steps)):
   - `Enter` **idempotent**: recreating children from the session is safe;
   - `Tick` returns a `StepResult`; no exceptions for expected results;
   - `Exit` **idempotent**: releases the selection, cancels its own children.
2. Use **only** `ctx.RunChild`/`ctx.CancelChildren` for subobjectives. Never call protected `AIObjective` APIs.
3. Keep all state in the `TreatmentSession` (new fields documented). The handler keeps no state.
4. Report **unique marks** (`Ownership.ReportProgress`) and write every decision to the trace.
5. Respect authority: check `ctx.IsCurrent` before touching session, ownership or reservations.
6. Register the handler in the `StepRegistry` and document the transitions in [02 §5.4](02-architecture.md#54-a-treatment-session).
7. **Tests:** in-game scenario covering entry, rebuild (reselection midway), cancellation and the patient dying during the step.

## R6 — Add a diagnostic command
1. Add the subcommand to the table in `Diagnostics/Commands.cs`, with name, help and a handler protected by `Guard`.
2. The output is read-only (except `debug` subcommands, which only exist with the debug setting on).
3. Document the command in `README.md`.

## R7 — Add a setting
1. Create a `BooleanSetting` (or another official type) in `Settings/Settings.cs` with identifier `ntcsbotai.<name>`, a safe default and a label.
2. Carry the value into `NtcsBotAiOptions` (Core). Core components receive `NtcsBotAiOptions` as a parameter and never read settings directly.
3. A Core test covering both values. Document it in `README.md`.

## R8 — Add a line of speech
1. Add the key and the texts (Portuguese and English) to the table in `Diagnostics/Speech.cs`.
2. Call `Speech.SayOnce(speaker, key, text, cooldown)`. Every line has a cooldown, and per-patient lines use the key with the patient's ID.
3. Respect the `ntcsbotai.speech` setting.

## R9 — Change an arbitration or contract constant
Examples: priorities, ownership deadlines, TTLs, risk limit, hysteresis margin.

1. **Forbidden** to "tweak the code and see what happens". Open a short ADR (or update the existing one), with the reason, old value, new value and expected effect.
2. Update the normative document ([02](02-architecture.md) or [03](03-clinical-model.md)) and the tests that pin the value.
3. Record it in `CHANGELOG.md`.

## R10 — Add an observation rule (supply conservation)
**When:** a condition of the profile heals on its own inside some envelope, and treating it there only spends supplies
([ADR-0022](adr/0022-supply-conservation.md), [03 §14](03-clinical-model.md#14-supply-conservation)).

1. Find the mod's own rate: how fast the affliction resolves untreated and with treatment, and what it feeds meanwhile (infection, blood
   loss, shock). Without a rate from the mod's code or data, do not observe the condition.
2. Add an `ObservationRule` to the profile's `ConservationPack` (or another pack's `Observations`): `ConditionId`, `Check` returning
   `ObservationVerdict.From(reason, enterFailure, stayFailure)` with stricter entry than stay thresholds, the common envelope, `Recovery`
   (untreated and treated seconds; omit it to forbid optional care), `RequiredAfflictionIds` for every affliction the rule reads, and
   `PlayerNotice` if a real player should hear why the finding is left alone (with its line in `Speech.MinorFindings`).
3. A missing reading must fail the check. Never observe a condition that can reach an immediate threat before a stay check catches it.
4. Mandatory tests: entry and stay thresholds, each disqualifying reading, the recovery estimate, and a smoke scenario where the finding heals
   with nothing spent. Update 03 §14.
5. If the treatment's item has a different worth, set `InterventionDef.Supply` (lifesaving by default).
