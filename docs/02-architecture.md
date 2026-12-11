# 02 — Architecture

> **Normative.** Defines the structure, contracts and invariants of NTCS Bot AI Support.
> - "**Must**" and "**never**" are mandatory.
> - "**May**" is optional.
> - Clinical values (threats, skills, timings of each intervention) are in [03-clinical-model.md](03-clinical-model.md).
> - The reasons behind each decision are in the [ADRs](adr/README.md).

## 1. Context

```
            ┌──────────────────────────── Game process (SP client or DedicatedServer) ─────────────────────────────────┐
            │                                                                                                         │
            │  ┌─────────────── Barotrauma v1.15.38.1 ───────────────┐      ┌────── Neurotrauma CS 2.1.0h1 ────┐     │
            │  │ Bot AI (AIObjectiveManager, objectives)              │      │ (loaded by LuaCs)                 │     │
            │  │ Health (CharacterHealth, afflictions)                │◄─────┤ clinical state = afflictions      │     │
            │  │ Items (Item.ApplyTreatment, inventories)             │◄─────┤ prefix on Item.ApplyTreatment     │     │
            │  │ Content (packages, filelist, dependencies)           │      │ NTHuman registry, NTConfig        │     │
            │  │ Official plugins (factories, hooks, services)        │      └───────────────▲───────────────────┘     │
            │  └───────────────▲──────────────────────────────────────┘                      │ read (reflection,    │
            │                  │ public API / inheritance                                    │ probe only)          │
            │  ┌───────────────┴──────────────────────── NtcsBotAi ────────────────────────────┴───────────────────┐  │
            │  │ "rescue" order factory · own objectives · affliction reading · ApplyTreatment                     │  │
            │  └───────────────────────────────────────────────────────────────────────────────────────────────────┘  │
            └─────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

**Allowed points of contact** (and only these; see NFR-02):

| With whom | How | What for |
|---|---|---|
| Game AI | `IAIObjectiveRegistrar` (factory of the `rescue` order); inheritance from `AIObjectiveRescueAll` and `AIObjective`; public subobjectives (`AIObjectiveGoTo`, `AIObjectiveGetItem`, `AIObjectiveContainItem`) | Enter the medical behavior of every bot |
| Health | `CharacterHealth` (affliction reading, per limb) | Perception |
| Items | `Item.ApplyTreatment(user, target, limb)`; inventories; `Item.ItemList` | Treat; obtain supplies |
| Official plugin | `ISimpleHookService`, `IDebugConsole`, `ISettingsService`, `IAIObjectiveRegistrar` | Lifecycle, diagnostics, configuration |
| Neurotrauma | Affliction and item IDs (data); **read-only** reflection on the `NTHuman.NTHumans` registry and on `NTConfig` (probe) | Protocols; readiness |

## 2. Principles

| # | Principle | Practical consequence | ADR |
|---|---|---|---|
| P1 | **Shared facts, execution under local authority** | One coordinator per round holds assessments, ownership, reservations and doses; each bot only executes its own treatment, revalidating live. | [0003](adr/0003-shared-facts-local-execution.md) |
| P2 | **Pure core** | Every clinical and coordination rule lives in C# with no game types, testable outside the game. | [0004](adr/0004-pure-core-and-modules.md) |
| P3 | **Integration without patching** | Public API or inheritance only; no Harmony, no LuaCs, no writes to other mods' prefabs or configuration. | [0001](adr/0001-official-plugin-separate-addon.md), [0002](adr/0002-entry-through-rescue-factory.md) |
| P4 | **Knowledge isolated per profile** | Everything specific to Neurotrauma lives in the profile module; the core is agnostic to the medical mod. | [0005](adr/0005-typed-protocols-per-profile.md) |
| P5 | **Safe and explicit failure** | Every entry point is guarded; failures degrade with a warning; uncertainty never becomes "success". | [0011](adr/0011-nt-probe-and-restricted-mode.md) |
| P6 | **Observable by default** | Every decision leaves an explainable trace (`ntcsbotai why`). | — |
| P7 | **State with an owner and a scope** | Mutable state exists only in the plugin scope (`Runtime`) or the round scope (`RoundCoordinator`); no loose statics. | — |
| P8 | **Open for extension, closed for modification** | Protocol packs, medical profiles and execution steps enter through extension points (§8). | [0013](adr/0013-steps-as-handlers.md) |

## 3. Modules and dependencies

### 3.1 Projects

| Project | Type | Contents | May depend on |
|---|---|---|---|
| `NtcsBotAi.Core` | `net8.0` library | Domain: patient model, clinical assessment, treatment selection, doses, coordination, policy | **only** the BCL (`System.*`) |
| `NtcsBotAi.Profiles.Neurotrauma` | `net8.0` library | NT profile: IDs (`NtIds`), metadata (`NeurotraumaProfile`), protocol packs (`Packs/*`) | `NtcsBotAi.Core` + BCL |
| `NtcsBotAi.Plugin` | **code folder** (no csproj) | Game adapter: runtime, NT integration, perception, AI, diagnostics, configuration | Core, Profiles, game DLLs |
| `NtcsBotAi.Client` / `NtcsBotAi.Server` | build csproj | Compile Core + Profiles + Plugin into a **single DLL per side**, against `Barotrauma.dll` or `DedicatedServer.dll` | — |
| `NtcsBotAi.Tests` | `net8.0` console | Own runner and tests for the Core, the profiles and the architecture | Core, Profiles |

```
   NtcsBotAi.Core  ◄──────────  NtcsBotAi.Profiles.Neurotrauma
        ▲                               ▲
        │                               │
        └──────────  NtcsBotAi.Plugin  ──┘──────►  Barotrauma.dll / DedicatedServer.dll, BarotraumaCore.dll, XNATypes.dll
                            ▲
              compiled by NtcsBotAi.Client / NtcsBotAi.Server (one DLL per side)
```

**Why sources compiled together instead of several DLLs?** The official loader accepts extra assemblies, but one DLL per side removes resolution risks between load contexts. The boundaries are still enforced because Core and Profiles **also** compile in isolation, in their own csproj files, which the tests use. See [ADR-0004](adr/0004-pure-core-and-modules.md).

### 3.2 Dependency rules (verified)
1. `NtcsBotAi.Core` **never** references the game, NT, a profile, Harmony or LuaCs. Verified by the test `ArchitectureTests.Core_ReferencesOnlyBcl`.
2. A profile references **only** the Core and the BCL. Verified by `ArchitectureTests.Profiles_ReferenceOnlyCoreAndBcl`.
3. The Plugin is the **only** place that touches the game, and the `Integration/<Profile>/` folder is the **only** place in the Plugin that knows runtime details of a medical mod.
4. The published DLL **never** references `0Harmony`, `MoonSharp` or LuaCs. Verified in `tools/deploy.sh`.
5. Inside the Core, dependencies follow `Model ← Clinical ← Treatment`, `Model ← Doses ← Treatment`, `Treatment ← Profile` and `Clinical ← Policy ← Coordination`, with no cycles. The `Assessor` receives the list of conditions, never the `Catalog`.

### 3.3 Folder and namespace map

```
src/NtcsBotAi.Core/                         namespace NtcsBotAi.Core
  Model/        BodySite, AfflictionReading, Vitals, PatientSnapshot, BloodGroup/Blood (compatibility only)
  Clinical/     Tier, TriageCategory, Finding, ClinicalContext, ConditionDef, Assessment, Assessor
  Treatment/    SkillFormula/SkillMath, InterventionDef (+ BlockerContext, EtrContext), EvidenceInput/ExecutionSignal,
                IProtocolPack, Catalog, ValidationReport, ItemOption, MedicProfile, Candidate/Selection, TreatmentSelector
  Profile/      IMedicalProfile (contract that each medical profile implements)
  Doses/        ExecutionState, Attempt, DoseHistory
  Policy/       Mandate, DutyState, NtcsBotAiOptions, MandatePolicy, PriorityInput, PriorityPolicy
  Coordination/ AssignmentKey, Ownership, Reservations, FailureMemory, Dispatcher (+ PatientSlot, HelperSlot)
  Resilience/   CircuitBreaker, Throttle (pure logic of Guard and Log, tested in the runner)
src/NtcsBotAi.Profiles.Neurotrauma/        namespace NtcsBotAi.Profiles.Neurotrauma
  NtIds.cs, NeurotraumaProfile.cs (implements IMedicalProfile: metadata, packs, blood, contamination)
  Packs/        HemorrhagePack, CirculationPack (with the NT's ETR functions), AirwayPack, OperationalPack, MaintenancePack
src/NtcsBotAi.Plugin/                       namespace NtcsBotAi
  NtcsBotAiPlugin.cs                        composition root
  Runtime/      Runtime, RoundCoordinator, Guard (uses the Core's CircuitBreaker), Readiness, Unloader
  Integration/  IMedicalRuntimeProbe, IItemInspector;  Neurotrauma/NtProbe, Neurotrauma/NtItemInspector
  Game/         LimbMap, PatientReader, DutyReader, ItemFinder
  AI/           RescueFactory, MedicRescueAllObjective, TreatPatientObjective, TreatmentSession
  AI/Steps/     IStepHandler, StepContext, StepResult, StepRegistry,
                ApproachStep, SecureStep, AcquireStep, PositionStep, ApplyStep, VerifyStep, CprStep, ReleaseStep
  Diagnostics/  Log, Trace, Commands, Speech
  Settings/     Settings
```

## 4. Components

### 4.1 Core

| Component | Responsibility | State |
|---|---|---|
| `PatientSnapshot` | Immutable snapshot of the patient: readings per site, vital signs, blood type | immutable |
| `Assessor` | Converts the snapshot into findings (tier, threat) and a triage category. **Sole** definition of "critical" | stateless |
| `IProtocolPack` / `Catalog` | Gathers the conditions and interventions of the packs; validates IDs against the loaded content and disables only what is missing | immutable once validated |
| `IMedicalProfile` | Contract of a medical profile: metadata, packs, blood type and contamination mapping, and the id of the arrest condition (post-arrest continuity). The Core knows no mod's IDs | — |
| `TreatmentSelector` | Chooses the next intervention: hard filters → bands → scoring/ETR → tie-break → hysteresis ([03 §4](03-clinical-model.md#4-selection-algorithm)) | stateless |
| `DoseHistory` | Attempts on three axes (execution, delivery, outcome); lockouts; count for the NT liveness check | per round |
| `Ownership` | Exclusive ownership per assignment, with mandates, marks, suspension and expiry precedence | per round |
| `Reservations` | Exclusive item reservation per assignment, with TTL | per round |
| `FailureMemory` | Memories with scope and TTL: unreachable patient, unreachable item and expired assignment (dispatch penalty) | per round |
| `Dispatcher` | Greedy patient → helper assignment, with tenure | stateless |
| `MandatePolicy` / `PriorityPolicy` | What each bot may do and with what game priority | stateless |
| `ProcedureDef` / `ProcedurePlanner` | Surgery recipe and the next stage from the patient's state (any surgeon can resume); effect of an action | immutable / stateless |
| `ProcedureSelector` / `SurgeonPolicy` / `AnesthesiaPlan` / `SurgeryHold` | Which surgery and when; who may operate; anesthesia preparation; what to do when the patient becomes untouchable midway ([ADR-0018](adr/0018-surgery-by-bots.md)) | stateless |
| `ISurgeryProfile` | Surgery facts of the mod: kit, anesthetic, analgesic, when to operate, safe anesthesia, shock | — |

### 4.2 Neurotrauma profile

| Component | Responsibility |
|---|---|
| `NtIds` | All NT affliction and item strings used by NTCS Bot AI Support (single source) |
| `NeurotraumaProfile` | Implements `IMedicalProfile`: metadata (package name, Workshop ID, supported versions), list of packs, blood type mapping and contamination tags |
| `SurgeryPack` / `NtSurgeryProfile` | Surgical findings and procedures ([03 §13](03-clinical-model.md#13-surgery)); NT surgery facts |
| `Packs/*` | Each implements `IProtocolPack` with the conditions and interventions of one domain ([03 §7–8](03-clinical-model.md#7-condition-catalog)); the `CirculationPack` defines the ETR functions using the NT's mechanics |

### 4.3 Plugin

| Component | Responsibility | Scope |
|---|---|---|
| `NtcsBotAiPlugin` | Composition root. **Sole** place that calls `PluginServiceProvider.GetService`. Registers factory, hooks, commands and settings; builds the profile catalog; handles unloading | plugin |
| `Runtime` | Plugin state: `Enabled`, `Degraded`, `Profile` (`IMedicalProfile`), `Probe`, `Inspector`, `Options`, built catalog, `Round` | plugin |
| `RoundCoordinator` | Shared facts of the round: validated and active catalog, patient board (with priority refresh), `Ownership`, `Reservations`, `DoseHistory`, `FailureMemory`, sessions, dispatch, expirations, liveness, trace | round |
| `Guard` / `CircuitBreaker` | Runs all guarded entry code; counts failures; leads to degraded mode | plugin |
| `Readiness` | Package of the active profile and its version | stateless |
| `IMedicalRuntimeProbe` / `NtProbe` | Read-only probe of the medical mod's runtime (registry, configuration, character readiness, including the profile's heuristic); reflection or heuristic (= restricted) modes | plugin |
| `NtSurgeryPort` | Tools of the surgical kit through the NT's button routine (reflection over public types, with the NT's server checks); unavailable turns surgery off | plugin |
| `SurgeryReader` / `ItemFetch` | Context of the surgery choice (who operates, material, anesthesia); safe item fetch (reserve, walk, recheck, pick up), used by treatment choice and by surgery | stateless |
| `IItemInspector` / `NtItemInspector` | Mod-specific item details: readiness, AED charge by battery type, contents, blood and contamination (via the profile) | stateless |
| `PatientReader` / `LimbMap` | Game → `PatientSnapshot`; limb ↔ `BodySite` | stateless |
| `DutyReader` | Game → `DutyState` (medic, orders, combat, danger, protection) | stateless |
| `ItemFinder` | Item options for the selector (times to hand, memory of unreachable items, details via `IItemInspector`); safety checks before obtaining, picking up and applying | stateless |
| `RescueFactory` | Answers the `rescue` order with `MedicRescueAllObjective` (or `null`) | plugin |
| `MedicRescueAllObjective` | Entry point of each bot: targets = dispatch assignments + self-care; priority; canonical instance; suspension | bot objective |
| `TreatPatientObjective` | Runs one session: authority (generation), cancellation, children; delegates each step to its handler, which keeps ticking while a walk runs (`ConcurrentObjectives`); a walk dropped half-way stops the bot's steering | bot objective |
| `TreatmentSession` | State of one treatment per assignment | round |
| `IStepHandler` + `Steps/*` | One handler per step; contract in §6.6 | stateless |
| `Log` / `Trace` / `Commands` / `Speech` | Rate-limited logs; decision trace; console; speech with cooldown | plugin / round |
| `Settings` | Settings registered via `ISettingsService` | plugin |

## 5. Main flows

### 5.1 Plugin initialization
1. `NtcsBotAiPlugin.Init` obtains the official services and creates the `NtProbe`.
2. Creates the profile (`NeurotraumaProfile`) and the item inspector, builds `Catalog.From(profile.Packs)` and registers factory, hooks, commands and settings.
3. If anything fails → `Runtime.Degrade(reason)`. The plugin stays loaded but inert.

### 5.2 Round
- **`RoundStarted`:**
  - creates the `RoundCoordinator`;
  - validates the catalog against `AfflictionPrefab.Prefabs`/`ItemPrefab.Prefabs` and keeps the round's active catalog;
  - checks the profile version;
  - calls `Probe.RetryIfHeuristic`.
- **`RoundEnded`:** discards the `RoundCoordinator` and all round state.

### 5.3 Coordinator tick (`PreUpdate` hook; only without network or on the server)

```
every frame   ─► sliced perception (≤ 4 patients/frame; priority refresh first; each ≤ every 0.5 s) ─► Assessor → board
every 0.25 s  ─► Ownership.Expire (precedence §6.1) ─► penalty in FailureMemory
every 1 s     ─► Dispatcher.Assign ─► explicit reassignments ─► refresh of the affected medics' loop
every 1 s     ─► DoseHistory.ExpireUnresolved ─► NT liveness (§6.2)
every 30 s    ─► Probe.RetryIfHeuristic (heuristic mode only)
```

### 5.4 A treatment session

```
Dispatcher assigns P to medic M
  └► MedicRescueAllObjective(M).IsValidTarget(P) = true ─► ObjectiveConstructor(P) ─► TreatPatientObjective
        └► Attach(M,P) → session + generation ─► Ownership.TryAcquire
              └► Act (leaf): StepRegistry.For(session.Step).Tick(ctx)
                    Approach → [Secure] → Acquire → Position → Apply → Verify ─┐
                         ▲                                                    │ next intervention
                         └─────────────────────────────────────────────────────┘
                    Cpr (continuous while it is the choice)        Release → Done
                    Acquire → Surgery (whole procedure; an immediate threat midway goes to Acquire and back)
```

### 5.5 Application and verification
1. **`AcquireStep`:** `TreatmentSelector.Select` → reservation → checks → `AIObjectiveGetItem(exact Item)` → new check **immediately before picking up**.
2. **`PositionStep`:** within 100 units of the patient and allowed to treat by the game's own rule (`Character.CanBeHealedBy`: the medic can act, has a hand and is not climbing); self-care is exempt. Application, CPR and surgery use the same rule, and CPR walks back when the patient is dragged away.
3. **`ApplyStep`:** revalidates (patient alive, ownership, item, readiness of both) → `SelectCharacter` → application time → a delayed-effect drug (`DeliverySeconds > 0`) waits while a player has tended the patient within `max(10 s, delivery)` → **revalidates again** → `DoseHistory.Record` → `ApplyTreatment(medic, patient, real limb)` → releases the selection → requests a priority refresh of the patient.
4. **`VerifyStep`:** reads the board snapshot (without reading the game every frame) and looks for the evidence marker → `Triggered`, `ExecutionFailed` or, at the limit (counted from the record), `Uncertain` ([03 §6](03-clinical-model.md#6-execution-evidence)).

### 5.6 Unloading
`Dispose`:
1. `Enabled = false`.
2. `Unloader.RemoveOurObjectives()`: removes only objectives of our types from `Objectives`, `CurrentOrders` and `DelayedObjectives` (public; stops the coroutine with `CoroutineManager.StopCoroutines`, as the game itself does), releases selections and frees reservations.
3. Clears all static state.

It does not rebuild other mods' objectives (ADR-0006).

## 6. Normative contracts

### 6.1 Lifecycle, ownership and sessions

| Topic | Contract |
|---|---|
| **Identity** | The key of a treatment is `AssignmentKey(MedicId, PatientId)`. Ownership, session, reservations and attempts use this key, **never** the objective instance (the game recreates children after `Reset`). |
| **Canonical instance** | If the bot has the `rescue` **order** instance (`objectiveManager.GetOrder<MedicRescueAllObjective>()`), the autonomous instance returns priority 0 and accepts no targets. |
| **Acquisition** | `Ownership.TryAcquire(key)` fails if another medic is the owner. If the key itself already owns (rebuild), it returns `true` and **preserves** the mandate and the marks. |
| **Progress** | Only **new marks** renew progress, each once per mandate: `acquire:{itemId}`, `pickup:{itemId}`, `dist:{1 m band}` (smaller band only), `walk:{child}:{1 m band}` (getting closer to the target of any running walk: fetch, position, drag), `cpr:{compression}`. A `Triggered` attempt calls `ReportTriggered`. |
| **Expiry** (decided by the coordinator every 0.25 s, in this order) | 1) medic dead, removed, unconscious, incapacitated or stunned → `"incapable"`; 2) active with no progress for > 20 s → `"no progress"`; 3) suspended for > 10 s (absolute deadline; late evidence does **not** renew) → `"grace expired"`; 4) > 60 s without `Triggered` → `"ceiling"`; 5) no actionable finding for this medic → `"completed"`. |
| **Post-expiry penalty** | Expiry by 2, 3 or 4 writes `FailureMemory.Expired(medic, patient)` for 30 s. Dispatch **penalizes** the pair (+5000 cost): another eligible helper takes over; if there is none, the same medic may come back. This breaks the "expires and resumes" cycle without leaving a patient unattended. |
| **Reassignment** | When dispatch swaps a patient's medic, the coordinator explicitly releases the old ownership and zeroes the `targetUpdateTimer` of both medics. |
| **Authority (generation)** | `Attach(key)` increments the session generation. Each `TreatPatientObjective` keeps its own. Releasing reservations, suspending or ending the session **only** counts if `IsCurrent(key, generation)`. A replaced instance only cleans up its **own** children. |
| **Reset** | `MedicRescueAllObjective.Reset()` does `Objectives.Clear()` and then `base.Reset()`; `ResetWhenClearingIgnoreList => false`; `IgnoreListClearInterval => 10 s`. Exclusions come from the `FailureMemory`. |
| **Cancellation** | Checked in `Update` (every frame, cheap, because it runs even when not selected), before obtaining the item, **immediately before picking up** and **immediately before applying**. Triggers: patient dead or removed, ownership lost, round ending, addon degraded. |
| **Cleanup** | Idempotent: release the selection (if it is our patient), free the assignment's reservations (with authority), abandon the children, record the outcome. |
| **Outcomes** | `Completed`, `Failed(reason)`, `Cancelled(reason)`, `Suspended`: distinct in the trace and in the `FailureMemory`. |
| **Suspension** | Only the top objective receives `OnDeselected`; it forwards to each live child **of its own instance**, which suspends the session only if it holds the current generation and releases the selection of its patient. |

### 6.2 Readiness, modes and runtime profile

| Situation | Behavior |
|---|---|
| **Profile content missing** (required IDs do not exist) | Only the affected entries are disabled (`ValidationReport`); warning in `ntcsbotai status`. |
| **Unsupported profile version** | Warns once per round; keeps working (ID validation is the real protection). |
| **Probe in reflection mode** | `IsRegistered(character)` comes from the NT registry; configuration is read (`NT_Calculations`, `NT_vanillaSkillCheck`, `NT_UpdateInterval_High`). |
| **Probe in heuristic mode** (reflection failure) | "Registered" ≈ `luabotomy` + ≥ 2 s since spawn; **restricted mode**: interventions with `NeedsModProcessing` are disabled; risk gate with the most pessimistic skill formula; the probe is retried every round and every 30 s. |
| **`NT_Calculations` off** | Restricted mode (the physiology does not run, but the item handlers do). |
| **Liveness** | 3 consecutive `Uncertain` attempts of interventions with `UsesProfileHandler`, on distinct patients → NT "unresponsive": those interventions are disabled, with a warning. |
| **Character ready** | Patient **and** rescuer registered. Without this, the NT intervention is not attempted. |
| **Degraded mode** | Circuit breaker (> 20 exceptions in 60 s) or initialization failure: the factory returns `null`, active sessions are canceled with cleanup and `status` shows the reason. **No fallback is promised.** |

**`IMedicalRuntimeProbe` contract:**
- `Mode`, `ProcessingKnown`, `VanillaSkillCheck`;
- `UpdateIntervalSeconds`: the mod's update interval, with the mod's default when it cannot be read (2 s in the NT);
- `DiagnosticLines()`: diagnostic lines for `ntcsbotai status` (e.g. values read from the mod's configuration);
- `IsCharacterReady(character, now, spawns)`: with reflection, the mod's registry; without it, the profile's heuristic, which lives in the probe implementation;
- `RetryIfHeuristic(now)`.

### 6.3 Attempts and exposure
- **Execution:** `Recorded` (recorded **before** `ApplyTreatment`) → `Triggered` | `ExecutionFailed` | `Uncertain` (no signal at the limit).
- **Delivery:** `DeliveryEndsAt = trigger + delivery duration + 1 NT interval`. Seeing the marker rise does **not** end delivery.
- **Outcome:** not an attempt state; it shows up in the findings of subsequent assessments.
- **Lockout:** pending exposure; or `Triggered` within the redose window; or `Uncertain` until `record + max(window; delivery + 2 intervals; 30 s)`.
- The history is **per patient**, for the whole round; state observed on the patient (`af*` levels, `needlec`) counts **before** the history.
- Doses from players still entering are not detectable, and this is a declared limitation.

### 6.4 Arbitration and priorities
A single policy (`PriorityPolicy`), used by both the autonomous instance and the order instance. Fixed values in v1:

| Situation | Priority |
|---|---|
| No executable work, non-canonical instance, or rescuer outside the sub without protection | 0 |
| Self-care with a life threat | 90 |
| Urgent / operational self-care | 65 / 45 (maintenance self-care: 0) |
| Other patient with a life threat, rescuer is a medic or has an order | 85 (above `FindSafety` 80 outside the sub; below real danger, 100) |
| Other patient with a life threat, non-medic (inside the sub only) | 75 |
| Urgent (medic or order) | 65 |
| Operational (medic or order) | 45 |
| Maintenance (`Full` mandate: medic or with an order; fits only when idle) | 20 |
| Owner with the patient open in surgery | at least 80 (above orders, below real danger) |
| Order instance | `max(value above, GetOrderPriority)` |

**Safety checks of `IsValidTarget`**, replicated from the base game with public API. It **never** calls the base:
1. human, alive, same team;
2. patient **outside** the sub (`CurrentHull == null`) → only with a `Full` mandate and an oxygen suit;
3. patient inside a hull and medic in a sub → `medic.Submarine.IsEntityFoundOnThisSub(target.CurrentHull, includingConnectedSubs: true, ...)`; medic outside and patient inside → allowed (the medic comes back);
4. without a `rescue` order, patient in `UnsafeHulls` → only with a `Full` mandate and protection;
5. bot patient with no active combat or safety-seeking;
6. no active hostile in the patient's hull;
7. no combat by the rescuer against the patient; `GetDamageDoneByAttacker(target) ≤ 0` only counts with the patient standing ([ADR-0015](adr/0015-medic-first.md): in the base game, a single accident was enough to refuse aid for the rest of the round).

### 6.5 Coordination
- **Dispatch** at 1 Hz:
  1. First, the owner in the middle of an application (Secure, Apply, Verify) keeps their patient. Then, patients in triage order (03 §2.6): recoverable `Immediate` → `Urgent` → expectant `Immediate` → `Delayed` → `Minor`; within the group, higher threat, then shorter time to death, then a real player before a bot ([ADR-0022](adr/0022-supply-conservation.md)).
  2. Cost = |dx| + 3·|dy| + 20 × max(0; 50 − medical skill).
  3. The patient themself as helper costs 1000. An `Immediate` patient does not rescue another nor count as a free medic: they look after themself first.
  4. `LifeSavingOnly` only accepts another's `Immediate`, and only if no `Full` helper is free for that patient ([ADR-0015](adr/0015-medic-first.md)). In that case, selection only considers findings with threat ≥ 0.8. `SelfOnly` only themself.
  5. The owner stays, unless unavailable or another costs < 50% **and** the owner is still in the approach. After it (fetch, position, application), distance does not take the patient away from the owner. A `Full` owner never yields to someone who is not `Full`; a non-`Full` owner leaves when a `Full` becomes free. The owner who is dragging or applying (steps Secure, Apply and Verify) stays until finished, even if their mandate no longer covers the patient; for example, after the tourniquet the patient drops to `Minor`. The "no progress" deadline still applies.
  6. `UnreachablePatient` pairs are excluded; `ExpiredAssignment` pairs get +5000 cost.
  7. For securing (dragging, suit) and for the mandate, "incapacitated" holds for 5 s after the last incapacitated instant (noted every frame by the treatment and on every reading) and whenever the profile says the patient is unconscious by physiology (`IMedicalProfile.Unconscious`; in the NT: cardiac arrest, neurological damage > 100, hypoxemia > 80, opioid overdose > 60). Under the NT, the vitality of someone in arrest oscillates around 0, and the base game sometimes says "awake". Before dragging, the medic enters the patient's hull. For someone unconscious and without a suit, water on the floor (≥ 10%), head in the water or a hull that floods by nature (ballast, bilge, airlock) is a hazard; the destination, up to 5 connections away, must be dry. The place is rechecked every 15 s, including during CPR ([ADR-0017](adr/0017-secure-the-incapacitated.md)). While dragging, a destination that becomes hazardous along the way is replaced, and a destination with no path (locked door) gives way to the next safe one; with none, the patient's hull stays.
  8. Only pairs from the same team (`TeamID`): the bot's objective only enumerates those of its own team, and a medic assigned to a patient of another team (outpost, enemy) used to get stuck attending no one. When the rescuer changes, the old session ends (`Cancelled: reassigned`) and frees its reservations. A bot fleeing or in combat (current objective `FindSafety` or `Combat`) does not enter dispatch.
  9. "Nothing actionable" from an unrestricted rescuer excludes the patient for 30 s for every helper with medical skill up to 10 points above theirs (`NothingActionableBoard`): the missing item is the submarine's. **Exception:** whoever carries one of the missing items is not excluded (the item held by another living character is invisible to whoever set the mark). The mark drops when the patient changes (worsens, passes out, changes between safe/hazardous hull).
  10. **Surgery** ([ADR-0018](adr/0018-surgery-by-bots.md)):
      - **Untouchable** (`HandsOff`; only the patient themself may treat themself):
        - bot with the Wait order, **except in the emergency it cannot resolve alone** (`WaitOrderPolicy`, [ADR-0020](adr/0020-continuous-resuscitation-and-emergency.md)): incapacitated, with an immediate threat and with no player working on them for 10 s. In that case the treatment is only what saves life (`LifeSavingOnly`) and never surgery;
        - open surgical stage without a surgery of ours, with a player working on the patient less than 60 s ago (player surgery);
        - patient whom a player selected less than 10 s ago, for anyone who has not yet started attending them.
      - **Lock:** the owner with the patient open (`OwnerOperating`) keeps them even with another medic closer, and the selector refuses first aid at the open site, for everyone. Legitimate waits by the owner (player watching, anesthesia taking effect) renew ownership (`Ownership.KeepAlive`).
      - **Who operates:**
        - never with a capable player medic on the team;
        - bot medic;
        - non-medic only with no living, conscious bot medic and with medicine ≥ 60, or with more medicine than the best bot medic;
        - nobody on themself.
      - **Open patient that this bot cannot follow:** if it is `Full` and has a suture, it closes (emergency).
  11. **Supply conservation** ([ADR-0022](adr/0022-supply-conservation.md), 03 §14): before dispatch, a census counts each team's usable stock
      (`SupplyBoard`). A patient is seen without the findings held back by the `ObservationBoard` (`ConservationPolicy.ForDispatch`): with
      nothing else left, they do not enter dispatch, unless an optional treatment pays off; then they are **optional-only**, served after all
      the others by a `Full` helper, and only on a team with nobody unserved (`unservedTeams`, which also gates optional care in selection). An
      owner applying or operating keeps the patient regardless.
- **Acting medic** ([ADR-0014](adr/0014-acting-medic.md)): before each dispatch, per team, if no bot medic by profession is alive and conscious, the bot with the most medical skill acts as the medic (`Full` mandate, medic priority). The post only changes hands to someone with more than 10 points of extra skill and ends when a medic returns. Without `ntcsbotai.nonmedic`, there is no acting medic.
- **Reservations:** of an exact `Item`, TTL of 60 s. Before creating the fetch, picking up and applying, the following is checked:
  - the root owner is not another living character (a dead one's corpse may be, [ADR-0019](adr/0019-items-from-corpses.md); the fetch goes to the corpse, because the position of the stored item does not follow the carrier);
  - `CanInteractWith`;
  - condition and contents (battery);
  - ownership of the reservation.
- **`FailureMemory`:**

  | Type | Scope | TTL | Read by |
  |---|---|---|---|
  | `UnreachablePatient` | medic, patient | 30 s; 5 s for a transient veto (patient fleeing or in combat, hostile nearby) | `IsValidTarget` and dispatch (excludes) |
  | `UnreachableItem` | medic, item | 30 s | `ItemFinder` (the item disappears from that medic's options) |
  | `ExpiredAssignment` | medic, patient | 30 s | dispatch (+5000 penalty) |
  | `FailedProcedure` | patient, procedure | 120 s; the whole round when the mod closed without curing | surgery choice (refuses "failed recently"): material or anesthesia was missing, or it could not close |

  **Intervention** failures are not kept here: the backoff (≥ 2 failures in 60 s) comes from `DoseHistory.RecentFailures`.

### 6.6 Execution steps
Each `SessionStep` has a handler:

```csharp
internal interface IStepHandler {
    SessionStep Step { get; }
    void Enter(StepContext ctx);        // idempotent: may run again after a rebuild
    StepResult Tick(StepContext ctx);   // called in Act while the step is active
    void Exit(StepContext ctx);         // idempotent: releases whatever the step holds
}
```

- `StepContext` exposes: medic, patient, session, coordinator, objective manager, `PriorityModifier`, `now`, `deltaTime`, `IsCurrent` (authority) and the child host:
  - `ChildState RunChild(string key, Func<AIObjective> factory)` creates the subobjective **once per instance** and returns `Running`, `Completed` or `Failed`;
  - `CancelChildren()`.
- `StepResult`: `Running`, `Advance(next, reason)`, `Done(reason)`, `Fail(reason)`, `Cancel(reason)`.
- Handlers **never** call protected `AIObjective` APIs directly. Nor do they keep state of their own: the state lives in the session.
- Every handler reports marks (§6.1) and writes the decision it made to the trace.

## 7. System invariants

| ID | Invariant | Guaranteed by | Verified by |
|---|---|---|---|
| I-01 | At most one owner per patient | `Ownership` | `OwnershipTests` |
| I-02 | A reserved item is never obtained or applied by another assignment | `Reservations` + `ItemFinder` checks | `ReservationsTests`, CEN-04 |
| I-03 | No application on a dead or removed patient | `ApplyStep` + `Assessor` | `SelectorTests.DeadPatient_YieldsNothing`, CEN-03 |
| I-04 | No application during lockout | `DoseHistory` + `TreatmentSelector` | `DoseHistoryTests`, `SelectorTests` |
| I-05 | Never pick up an item whose root owner is another living character | `ItemFinder.IsSafeToTake` | CEN-02 |
| I-06 | An ended session always releases the selection and frees the reservations | idempotent cleanup | CEN-03, CEN-06 |
| I-07 | An old-generation instance never alters session, ownership or reservations | authority by generation | CEN-10 |
| I-08 | No NTCS Bot AI Support exception escapes into the game | `Guard` at every entry point | CEN-15 |
| I-09 | Never call `AIObjectiveRescueAll.IsValidTarget` (base or static); never write to NT prefabs or configuration | review + standards rule | review |
| I-10 | Core and profiles without reference to the game, NT, Harmony or LuaCs | §3.2 rules | `ArchitectureTests`, deploy |
| I-11 | In restricted mode, no `NeedsModProcessing` intervention is chosen | `TreatmentSelector` | `FluidTests.Restricted_*` |
| I-12 | A rescuer without protection never has priority > 0 for a patient outside the sub | `PriorityPolicy` + veto | `PriorityTests`, CEN-11 |
| I-13 | The highest threat band with a viable candidate always beats lower bands | `TreatmentSelector` | `SelectorTests`, `OperationalTests` |
| I-14 | Every bot decision is explainable by the trace | handlers + `Trace` | CEN-01 to CEN-13 |

## 8. Extension points

| ID | Point | Contract | Status |
|---|---|---|---|
| E-01 | **Protocol pack** | `IProtocolPack { string Id; IReadOnlyList<ConditionDef> Conditions; IReadOnlyList<InterventionDef> Interventions; }`, registered in the profile's `Packs` list | v1 (5 packs) |
| E-02 | **Medical profile** | Project `NtcsBotAi.Profiles.<Mod>` with a class implementing `IMedicalProfile` (IDs, metadata, packs, blood, contamination) + `Integration/<Mod>/` with `IMedicalRuntimeProbe` and `IItemInspector` + selection in the composition root by the active package (never by `<Conditional>` in `plugin.xml`: [ADR-0010](adr/0010-server-only-package.md)) | v1 (Neurotrauma) |
| E-03 | **Execution step** | New `SessionStep` value + `IStepHandler` registered in the `StepRegistry` (§6.6). The `Surgery` step executes the procedures ([ADR-0018](adr/0018-surgery-by-bots.md)) | 9 steps |
| E-09 | **Surgical procedure** | `ProcedureDef` in the `Procedures` list of a pack, with `SurgicalStageIds`; the profile implements `ISurgeryProfile` | 10 procedures (NT) |
| E-04 | **Perception policy** | Filter between `PatientReader` and `Assessor` that hides what the bot has not yet diagnosed | planned (diagnosis) |
| E-05 | **Coordination roles** | More than one helper per patient with explicit roles (resuscitation, hemorrhage) | planned |
| E-06 | **Diagnostic command** | Subcommand in the `Commands` table | v1 |
| E-07 | **Configuration** | `BooleanSetting` in `Settings` + field in `NtcsBotAiOptions` | v1 |
| E-08 | **Speech** | Key + per-language texts in the `Speech` table | v1 |
| E-10 | **Observation rule** | `ObservationRule` in a pack's `Observations` list: entry and stay checks, recovery estimate, required afflictions ([ADR-0022](adr/0022-supply-conservation.md), 04 R10) | 5 rules (NT) |

The step-by-step recipes are in [04-extension-guide.md](04-extension-guide.md).

## 9. Resilience and errors

- **`Guard.Run(area, action)`** wraps **every** point where the game calls our code: objective overrides, factory, hooks and commands. On an exception:
  - log limited to 1 message every 5 s per area;
  - safe fallback (`false`, 0 or an empty list);
  - count in the circuit breaker.
- **Circuit breaker:** more than 20 exceptions in 60 s → `Runtime.Degrade(reason)`.
- **Game API check at load** ([ADR-0023](adr/0023-game-api-check-at-load.md)): before composition, `LinkCheck` resolves every game type and member the plugin references. A missing one (a game update changed a signature) degrades the mod for the session, naming the member, instead of failing at each call.
- **Forbidden** to swallow an exception outside the `Guard`. Expected errors (item vanished, patient died) are not exceptions: they are results (`StepResult.Fail/Cancel`).
- **Log:** format `[area] message`; the game prepends `[NtcsBotAi] [NtcsBotAi]` (package and assembly names) to every plugin message. Levels: info (lifecycle events), warning (degradation, missing IDs, version) and error (caught exceptions).

## 10. State and scopes

| Scope | Owner | Contents | End |
|---|---|---|---|
| Plugin | `Runtime` and the plugin infrastructure (`Log`, `Guard`, official services) | flags, profile, probe, inspector, options, built catalog, log limiter, circuit breaker | `Dispose` |
| Round | `RoundCoordinator` | validated and active catalog, patient board, ownership, reservations, doses, failures, sessions, trace, spawn times, observation board, supply board | `RoundEnded` |
| Treatment | `TreatmentSession` (inside the coordinator) | step, current choice, attempt, reserved item, timers, generation | `EndSession` |
| Objective instance | `TreatPatientObjective` | received generation, children created by key | discarded by the game |

No other mutable static state is allowed.

## 11. Time and concurrency
- A single thread, the game's. `Task`, `Thread` and system timers are **forbidden**.
- Time comes from `Timing.TotalTime` in the Plugin; in the Core and the profiles, time **always** enters as a parameter (`now`).

## 12. Performance
- **Budget:** average coordinator tick < 0.3 ms with 16 bots, measured and shown in `ntcsbotai status`.
- **Techniques:**
  - sliced perception, with an **allocation budget** of up to 4 snapshots per frame (the only frame path that allocates);
  - one assessment per patient, shared; the `VerifyStep` reads the board, not the game;
  - dispatch at 1 Hz; short item cache;
  - apart from that, no LINQ or allocation in frame paths.
- A global item index only comes in if measurement shows it is needed.

## 13. Packaging, deployment and multiplayer

```
LocalMods/NtcsBotAi-dev/   (repository; ignored by the game because it has no filelist.xml)
LocalMods/NtcsBotAi/       (generated by tools/deploy.sh; this is what goes to the Workshop)
  filelist.xml    <Dependency identifier="ntcs" names="Neurotrauma CS" ids="3744761298" order="Above" />
  plugin.xml      <PluginInfo notSyncedInMultiplayer="true"> + MainAssemblyInfo Client/Server, no <Conditional> (ADR-0010)
  bin/Client/NtcsBotAi.dll   bin/Server/NtcsBotAi.dll
```

- **Singleplayer:** Client build.
- **Multiplayer:** always the Server build, including a host started from the menu.
- **Clients do not need NTCS Bot AI Support:** there is no synchronized content, and the `PluginInfo` is marked as not synchronized.
- Speech is text already resolved on the server, in the server's language.

## 14. Versioning and compatibility
- **NTCS Bot AI Support:** SemVer. `0.x` until the complete v1; `CHANGELOG.md` in *Keep a Changelog* format.
- **Compatibility declared in `NeurotraumaProfile.SupportedVersions`.** Outside it: warning, with ID validation and the probe as the real protection.
- `AssemblyMetadata GameVersion` follows the game version used for compilation.

## 15. Known limitations

| Limitation | Origin | Handling |
|---|---|---|
| CPR and dragging do not work with simple physics | base game | `FullPhysics`: the simplified-physics limits belong to the character itself; the rescuer gets them set to infinity while dragging or doing CPR, and they are restored afterwards ([ADR-0017](adr/0017-secure-the-incapacitated.md)) |
| Doses from players still entering are not visible | NT (timers in C#) | Guards by `af*` level; documented |
| The plugin API is recent | base game | Compile against the target version; `Guard` catches `MissingMethodException` |
| The probe depends on NT internal names | NT | Heuristic fallback + restricted mode |
| Surgery depends on the NT's button routine | NT | `NtSurgeryPort` checks the shape every round; without it, surgery stays off with the reason in `ntcsbotai status` |

## 16. Traceability

| Requirement | Components |
|---|---|
| FR-01 | `PatientReader`, coordinator board, `MedicRescueAllObjective` |
| FR-02 | `Assessor`, `TreatmentSelector` |
| FR-03 | `TreatmentSelector`, `InterventionDef`, packs |
| FR-04 | `ItemFinder`, `Reservations`, `AcquireStep` |
| FR-05 | `ApplyStep`, `VerifyStep`, `DoseHistory` |
| FR-06 | `TreatmentSelector` (ETR), `CprStep`, `CirculationPack` |
| FR-07 | `Dispatcher`, `Ownership` |
| FR-08 | `MandatePolicy`, `Dispatcher` |
| FR-09 | arbitration in `MedicRescueAllObjective`, `PriorityPolicy`, `DutyReader` |
| FR-10 | `MaintenancePack`, `Selection.Escalation` |
| FR-11 | `SecureStep` |
| FR-12 | `Trace`, `Commands` |
| FR-13 | `Speech` |
| FR-14 | `Settings` |
| NFR-01/02/08/10 | §3.2 rules, `ArchitectureTests`, deploy |
| NFR-03 | `plugin.xml`, `filelist.xml` |
| NFR-04/09 | `Guard`, `CircuitBreaker`, `Unloader` |
| NFR-05 | `Catalog.Validate`, `NtProbe`, restricted mode |
| NFR-06 | coordinator slices, measurement |
| NFR-07 | pure Core + profiles, runner |
