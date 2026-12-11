# 01 — Vision and requirements

> **Normative.** This document defines **what** NTCS Bot AI Support must do and **why**. The **how** is in [02-architecture.md](02-architecture.md) and [03-clinical-model.md](03-clinical-model.md). The `FR-xx` and `NFR-xx` identifiers are stable: the architecture and the tests reference them.

## 1. Vision

### 1.1 The problem
In Neurotrauma CS (NT CS), the game's medical model is replaced by detailed physiology: arterial hemorrhage, blood loss, cardiac arrest, fibrillation, pneumothorax, fractures, drug doses. The base game's medical AI sees none of this. It decides by *vitality*, which NT's afflictions barely affect, and it is also **blocked** by NT itself (`NT_disableBotAlgorithms`). Result: **bots treat no one**. In a crew of bots, every serious wound becomes certain death.

The author's previous solution, *NT Bot AI Support* (Lua), proved that the problem can be solved, but its architecture was fragile:
- three loose layers that communicated through the selected character;
- duplicated rules that diverged from each other;
- silenced errors;
- patches that undid NT's patches.

### 1.2 The proposal
**NTCS Bot AI Support** is an addon **separate** from NT CS, written as an **official Barotrauma plugin in C#**. It makes the bots give **competent first aid**: keep the patient **alive** and, then, **operational**. No LuaCs, no Harmony, no changes to anything in NT or in the game. The coupling with NT is limited to content identifiers and the public treatment API (`Item.ApplyTreatment`).

### 1.3 Who it is for
- **Singleplayer players** with a bot crew and NT CS.
- **Multiplayer hosts** with bots. The other players do **not** need to install NTCS Bot AI Support.
- **Whoever evolves the project:** the author or other contributors. Hence the requirement for a modular, documented and testable architecture.

### 1.4 What makes NTCS Bot AI Support different
1. **Visible intelligence as continuity.** The medic fetches the right item, treats first what kills first, does not oscillate, gives up on the impossible, warns once about what is missing and returns to their post.
2. **Robustness as a requirement.** Nothing crashes the game. Failures degrade with a warning, and NT updates disable only what changed.
3. **Extensible by construction.** Surgery, diagnosis and other medical mods (including the author's own overhaul) come in as new modules, without rewriting the core.

## 2. Goals and success criteria

| ID | Goal | Observable criterion |
|---|---|---|
| O1 | **Survival** | Faced with a threat to life (arterial hemorrhage, cardiac arrest, respiratory arrest, critical blood loss), an available medic starts the correct intervention as soon as an item is accessible; no lesser task jumps ahead. |
| O2 | **Competence without harm** | The bot never applies contraindicated interventions (tourniquet on the head, needle without pneumothorax, incompatible blood, double dose) and refuses procedures whose risk of failure is too high for its skill. |
| O3 | **Continuity** | No bot gets stuck on a patient, switches between targets for no reason, or repeats the same impossible attempt; supply shortages are announced once per occurrence, with a minimum interval between repeats. |
| O4 | **Robustness** | No exception from NTCS Bot AI Support reaches the game; with NT absent, changed or disabled, the addon disables or restricts itself with a warning, without undefined behavior. |
| O5 | **Extensibility** | A new protocol pack, a new execution step or a new medical mod profile comes in without modifying the core (see [04-extension-guide.md](04-extension-guide.md)). |

## 3. Scope

### 3.1 In scope (v1)
- **First aid**:
  - hemorrhage control;
  - resuscitation (CPR, adrenaline, defibrillation);
  - compatible transfusion and fluids;
  - airway and breathing (naloxone, BVM, decompression needle);
  - immobilization (bandage → cast), dislocations, pain, minor burns, foreign body with the patient stable;
  - maintenance (rebandaging, tourniquet removal after repair, minor infection);
  - toxicology: husk infection (calyxanide), poisons (antidotes), radiation (antirad) and sepsis (systemic antibiotic);
  - securing an incapacitated patient in danger (water, no air, fire, pressure), even with no other injury;
  - **escalation** of a patient who needs surgery that nobody can perform.
- **Surgery** ([ADR-0018](adr/0018-surgery-by-bots.md)): vascular and bleeding repairs, stroke, chest drain, osteosynthesis, spinal implant and amputation of the necrotic limb, when no player medic is fit to operate.
- **Securing the patient:** drag the unconscious patient out of danger and ensure oxygen in the suit.
- **Coordination between bots**, **self-care** and help from **non-medics** with threats to life.
- **Observability:** console commands and a decision trace.
- Singleplayer and multiplayer (server-only).

### 3.2 Out of scope for v1 (planned in the [roadmap](07-roadmap.md))
- Surgery: organ transplant and prosthesis (phase C of [ADR-0018](adr/0018-surgery-by-bots.md)), aortic balloon and stent, operating table, SurgeryPlus talents.
- Diagnosis with a scanner: the bots read the real state.
- New orders in the menu, such as "treat so-and-so": they would require synchronized content (see NFR-03).
- AutoPulse, stasis bag, streptokinase, liquid oxygenite, mannitol, blood donation.
- Working without NT CS (base-game profile).
- Visual overlay.

### 3.3 Anti-goals
It would be a failure, even if it "worked":
- using Harmony or LuaCs in the NTCS Bot AI Support code;
- changing prefabs, treatment suitabilities or NT's configuration;
- taking items from players' inventories or from other living characters (from a dead body, yes: [ADR-0019](adr/0019-items-from-corpses.md));
- failing silently;
- promising behavior that the game does not guarantee (for example, a "base-game fallback" while NT blocks the standard rescue).

## 4. Functional requirements

| ID | Requirement | Verification |
|---|---|---|
| FR-01 | **Own perception.** NTCS Bot AI Support identifies patients by the real state of their afflictions, without depending on reports or on the base game's vitality. | Scenarios CEN-01, CEN-05 |
| FR-02 | **Triage by threat.** Each clinical finding gets a threat from 0 to 1 and a MARCH tier; the threat bands define what is treated first. | `Assessor` tests; `SelectorTests` |
| FR-03 | **Hard filters.** Contraindications, "never do" rules, dose lockouts, a skill-based risk gate and failure backoff exclude interventions before any scoring. | `SelectorTests`, pack tests |
| FR-04 | **Safe item fetching.** Items come from the hand, the inventory (including backpacks) or the submarine, including the body of a dead character; never from another living character ([ADR-0019](adr/0019-items-from-corpses.md)); a contested item is reserved for a single medic. | `ReservationsTests`; CEN-02, CEN-04 |
| FR-05 | **Application with evidence.** Every application goes through `ApplyTreatment` with a real limb and is confirmed by specific markers; attempts with no signal become uncertain, never "success". | `DoseHistoryTests`; CEN-01 |
| FR-06 | **Resuscitation by time to reversal.** In cardiac arrest and fibrillation, the choice between AED, adrenaline→AED, defibrillator and CPR minimizes the expected time to return of circulation, taking into account the AED charge and the rescuer's simple physics. | `ResuscitationTests`; CEN-08 |
| FR-07 | **Coordination.** A single medic treats each patient at a time; dispatch weighs threat, distance and skill, keeps ongoing assignments and reassigns with judgment. | `DispatcherTests`, `OwnershipTests`; CEN-07 |
| FR-08 | **Mandate.** Medics treat everything; other professions only immediate threats inside the sub and when no medic arrives in time; self-care is configurable. | `MandateTests`; CEN-12 |
| FR-09 | **Orders and safety.** Player orders are respected; the bot does not leave the sub without protection; real danger always takes precedence. | `PriorityTests`; CEN-10, CEN-11 |
| FR-10 | **Escalation.** Patients who need surgery are flagged once, and the bot keeps stabilizing. | `MaintenanceTests` |
| FR-11 | **Securing the patient.** An incapacitated patient in a dangerous hull is dragged to a safe place; a suit without oxygen gets a tank. | CEN-09 |
| FR-12 | **Observability.** The `ntcsbotai status`, `why` and `patient` commands explain state, decisions, rejections and doses; every decision goes into the trace. | CEN-01 to CEN-12 |
| FR-13 | **Continuity speech.** The bot announces critical interventions, supply shortages, escalations and unreachable patients, with a repetition limit. | CEN-13 |
| FR-14 | **Configuration.** On/off, help from non-medics, self-care, supply conservation, speech and debugging. | CEN-12 |
| FR-15 | **Surgery.** With no capable player medic, the bot medic (or the non-medic under the ADR-0018 rule) performs the whole procedure according to the patient's state, with adequate anesthesia, without interfering with someone else's surgery, respecting the Wait order and never leaving the patient open. | `ProcedurePlannerTests`, `ProcedureSelectorTests`, `SurgeonPolicyTests`, `SurgeryHoldTests`, `AnesthesiaPlanTests`, `SurgeryTests`; smoke `surgery`, `gangrene`, `wait-order`, `surgeon-down` |
| FR-16 | **Supply conservation.** Findings that heal on their own inside a safe envelope are observed instead of treated; optional care is priced against the submarine's stock, real players weigh more, and life threats are never held back ([ADR-0022](adr/0022-supply-conservation.md)). | `SupplyTests`, `ObservationBoardTests`, `ConservationTests`, `DispatcherTests`; smoke `conserve` |

## 5. Non-functional requirements

| ID | Requirement | Measure |
|---|---|---|
| NFR-01 | **Zero runtime dependencies.** No NuGet package, LuaCs or Harmony in NTCS Bot AI Support. | Architecture test; deploy check |
| NFR-02 | **Integration without patching.** Only public API, or protected API through inheritance; reflection is restricted to the read-only NT probe (ADR-0011) and to the surgery port, which calls the public routine of the NT kit's buttons (ADR-0018). | Review; deploy check |
| NFR-03 | **Server-only multiplayer.** Clients do not need NTCS Bot AI Support to join. | MP matrix (CEN-14) |
| NFR-04 | **Fault tolerance.** No exception escapes; the circuit breaker leads to degraded mode with a warning; NT failures lead to restricted mode. | CEN-15 |
| NFR-05 | **Version compatibility.** IDs validated at the start of the round; only what changed is disabled; an unsupported NT version produces a warning. | `CatalogTests`; `ntcsbotai status` |
| NFR-06 | **Performance.** Average coordinator tick < 0.3 ms with 16 bots; the only per-frame allocation is the sliced perception (≤ 4 snapshots). | `ntcsbotai status` (average tick) |
| NFR-07 | **Testability.** Every clinical and coordination rule is testable outside the game. | Core and profile suites |
| NFR-08 | **Maintainability.** Modules with boundaries verified by the compiler and by architecture tests; decisions recorded in ADRs. | Architecture tests; `docs/adr/` |
| NFR-09 | **Clean unload.** Disabling the mod leaves no live objectives, selections or references. | No `PluginUnloadVerifier` warning |
| NFR-10 | **Determinism.** The core uses no clock or randomness of its own; time comes in as a parameter. | Review; reproducible tests |

## 6. Constraints and assumptions

- **Target versions:** Barotrauma **v1.15.38.1**; Neurotrauma CS **2.1.0h1** (Workshop `3744761298`, which depends on the LuaCs plugin `2559634234`).
- **Platform:** .NET 8 (`net8.0`), C# 12; Client build (`Barotrauma.dll`) and Server build (`DedicatedServer.dll`).
- **Where the AI runs:** on the **server** in multiplayer, including a host started from the menu, which launches `./DedicatedServer` as a child process; and on the **client** in singleplayer.
- **Execution:** single-threaded game logic; game time as the only source of time.
- **Assumption:** NT applies the items' logic in a prefix on `Item.ApplyTreatment` and keeps the clinical state in afflictions. If that changes, the NT profile needs a review (see [04-extension-guide.md](04-extension-guide.md), recipe R3).

## 7. Glossary

| Term | Meaning |
|---|---|
| **Affliction** | A condition recorded on the character by the game (strength from 0 to a maximum). NT keeps almost all of the clinical state this way. |
| **Finding** | A clinical condition detected at a body site, with a tier and a threat. |
| **Threat** | A number from 0 to 1 that measures how close to death or incapacitation the finding is; 0 = absent. |
| **Threat band** | Grouping of threats: ≥ 0.8 (immediate), ≥ 0.5 (urgent), the rest. Only the highest band with a viable option competes. |
| **MARCH tier** | Clinical order: **M** massive hemorrhage, **A** airway, **R** respiration, **C** circulation, **D** neurological dysfunction and safety; extended with **O** operational, **K** maintenance and **X** needs surgery. |
| **Intervention** | A treatment action: item + site + rules + evidence. |
| **Protocol pack** | A set of conditions and interventions for one domain (for example, hemorrhage). |
| **Medical profile** | Everything specific to a medical mod: IDs, protocol packs, runtime probe. Today only the Neurotrauma profile exists. |
| **Assignment** | A (medic, patient) pair. The stable identity of a treatment. |
| **Ownership** | An assignment's exclusive right to treat a patient. |
| **Ownership mandate** | A continuous period of ownership; progress milestones count once per mandate. |
| **Milestone** | A unique progress event (picking up item X, entering a closer distance band, an attempt triggered). |
| **Generation** | A session counter that identifies the objective instance with authority over the session. |
| **Session** | The state of a treatment (current step, chosen intervention, attempt, reserved item), which survives the recreation of objectives. |
| **Step** | A stage of the session (approach, secure, acquire, position, apply, verify, CPR, release), executed by a handler. |
| **Attempt** | The record of an application, with three axes: execution, delivery and outcome. |
| **Pending exposure** | A dose still entering the patient (for example, saline over 10 s). |
| **Lockout** | A period during which an intervention cannot be repeated. |
| **ETR** | Expected time to return of circulation (no arrest and no fibrillation). |
| **Mandate (of help)** | What a bot may do: nothing, only self-care, only life-saving, or everything. |
| **Restricted mode** | When it cannot be verified whether NT's physiology is running: only direct-effect interventions. |
| **Degraded mode** | When NTCS Bot AI Support has detected too many failures: it stops starting treatments and warns. |
| **Simple physics** | A game optimization for characters far from the camera or from the players; it disables CPR and dragging. |
