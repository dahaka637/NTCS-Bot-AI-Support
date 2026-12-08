# 06 — Testing strategy

> **Normative.** Defines the test levels, the organization of the suite, the in-game scenarios (`CEN-xx`, referenced by the requirements and the plan) and how to record results.

## 1. Levels

| Level | What it covers | Where | When it runs |
|---|---|---|---|
| T1 — Unit/property (Core) | Model, doses, ownership, reservations, failure memory, policy, dispatch, formulas | `tests/NtcsBotAi.Tests/Core/` | on every change |
| T2 — Protocols (profile) | Assessment and selection with the NT packs: correct choices, blockers, risks, ETR, blood | `tests/NtcsBotAi.Tests/Profiles/Neurotrauma/` | on every change |
| T3 — Architecture | Dependency rules (Core only BCL; profiles only Core + BCL) | `tests/NtcsBotAi.Tests/Architecture/` | on every change |
| T4 — Installed content | Every profile ID exists in the installed NT and game | `CatalogTests.InstalledNt_ContainsAllIds` (with `NTCS_CONTENT_DIR` and `BAROTRAUMA_CONTENT_DIR`; without them, `SKIPPED`) | when the NT or game version changes |
| T5 — In-game scenarios | Real integration: injection, lifecycle, items, application, coordination, safety | catalog in §4 | per plan task and before a release |
| T6 — Multiplayer matrix | Singleplayer, dedicated server, host from the menu, client without the mod | CEN-14 | before a release |

**Suite command:** `dotnet run --project tests/NtcsBotAi.Tests -c Release -- [filter]`. It passed if the last line is `N tests, 0 failures, I skipped` and the exit code is 0.

## 2. Suite organization

```
tests/NtcsBotAi.Tests/
  Program.cs                 entry point (calls TestRunner.Run)
  Runner/   TestRunner.cs, Check.cs
  Fixtures/ Snap.cs (patients), Fx.cs (medics, items, NT catalog, Sel)
  Architecture/ ArchitectureTests.cs
  Core/       Model/, Treatment/, Doses/, Policy/, Coordination/, Resilience/, Surgery/
  Profiles/Neurotrauma/  NeurotraumaProfileTests, CatalogTests, AssessorTests, SelectorTests, ResuscitationTests,
                         BloodSelectionTests, FluidTests, AirwayTests, OperationalTests, MaintenanceTests,
                         PrognosisTests, ToxicologyTests, SurgeryTests, SurgeryDrugTests
```

- **Own runner, no packages** ([ADR-0012](adr/0012-own-test-runner.md)). It discovers public static classes whose names end in `Tests` and runs their public static parameterless methods.
- **`Check`:** `True`, `False`, `Equal`, `Near` (tolerance 0.001), `Null`, `NotNull` and `Skip(reason)` (environment-dependent test; counts as `SKIPPED`).
- **Mandatory fixtures:**
  - `Snap.Patient(id).With(id, site, strength).WithBody(id, strength).Unconscious().Dead().Outside().UnsafeHull().WithBloodGroup(g).At(time)`;
  - `Fx.Medic(...)`, `Fx.InHand(...)`, `Fx.InWorld(...)`;
  - `Fx.Profile` (the NT profile) and `Fx.Nt` (its catalog);
  - `Fx.Sel(...)`.

## 3. Properties the suite must guarantee
Each line has at least one test named in the plan:
- never selects: incompatible blood; O+ with an unknown type; needle without pneumothorax/tamponade; tourniquet outside an extremity; an intervention on a dead patient; an intervention under lockout; a `NeedsModProcessing` intervention in restricted mode; tweezers with a patient worse than `Delayed`; BVM without a tank;
- a threat in a higher band always wins (e.g., tourniquet before cast);
- resuscitation by ETR: AED in hand beats fetching adrenaline; adrenaline + AED in hand → adrenaline first; low AED charge → adrenaline path; **a reachable AED beats indefinite CPR**; never CPR with the rescuer in simple physics;
- ownership: expires in order of precedence (including with several causes at once); a repeated milestone does not renew; reacquisition by the same owner preserves the mandate; 60 s ceiling;
- exclusive reservations; scoped failure memory;
- dispatch: threat, distance, skill, tenure, cover before using non-medics, penalty for an expired pair, self-care as a last resort;
- priorities: 90 / 85 / 75 / 65 / 45 / 20 / 0 in the situations of [02 §6.4](02-architecture.md#64-arbitration-and-priorities), including urgent self-care (65).

## 4. In-game scenario catalog

**Common setup:**
- Workshop: **Neurotrauma CS** + **LuaCs plugin**;
- mod order: LuaCs, Neurotrauma CS, **NTCS Bot AI Support above NT CS**;
- singleplayer with a bot crew, including a Medical Doctor;
- console with F3.

**Game commands:**
- `giveaffliction <id> <strength> "<character>" [limb]`
- `spawnitem <item> cursor`
- `kill "<character>"`
- `control "<character>"`

**NTCS Bot AI Support commands:** `ntcsbotai status`, `ntcsbotai why "<bot>"`, `ntcsbotai patient "<character>"`.

| ID | Scenario | Steps | Expected | Tasks |
|---|---|---|---|---|
| CEN-01 | Arterial hemorrhage | `giveaffliction arterialcut 100 "<bot>" LeftArm`; tourniquet in the medical cabinet | The medic fetches and applies it; `patient` shows `tourniqueted 100` and the `Triggered` attempt; the trace explains the choice | 11 |
| CEN-02 | Item only with the player | The only tourniquet is in the player's inventory | The medic does **not** take it; `why` shows `no item` with the missing items; the shortage line is spoken once (with cooldown) | 11, 20 |
| CEN-03 | Patient dies midway | During the approach or the fetch: `kill "<patient>"` | Cancellation within the same second; reservation released; nothing applied to the corpse | 6, 11 |
| CEN-04 | Contested item | Two medics, two patients with an arterial cut, one tourniquet | A single reservation; the other medic does not fetch the same item | 11 |
| CEN-05 | Limb bleeding | `giveaffliction bleeding 40 "<bot>" RightLeg` | Bandage applied; `bandaged` rises | 6, 11 |
| CEN-06 | Rescuer incapacitated | During the treatment: `giveaffliction stun 15 "<medic>"` | Ownership released in ≤ 0.25 s (reason `incapable`, no penalty); another medic takes over in about 1 s (through the loop's own refresh until Task 12; after that, through the 1 Hz dispatch) | 6, 12 |
| CEN-07 | Several medics and patients | Two medics, three patients with different threats | Coherent assignments in `status`; a switch only if the owner is not yet applying | 12 |
| CEN-08 | Cardiac arrest | `giveaffliction cardiacarrest 100 "<bot>"` with an AED and adrenaline in the cabinet; repeat with the player far away (simple physics) | Choice by ETR, adrenaline → AED, arrest reversed; far from the players, never CPR | 13 |
| CEN-09 | Securing the patient | Medic **wearing a diving suit**; unconscious patient (`giveaffliction unconsciousness 100`) in a flooded hull | Dragged to a dry hull before the treatment; `why` shows `Secure` | 17 |
| CEN-10 | Orders | During the treatment, give the medic `operate weapons`; then dismiss it. In another test, give `rescue` with a pending patient | `Suspended` → ownership released in 10 s (`grace expired`). Until Task 12, the pair is excluded for 30 s; from then on, only penalized: another medic takes over if there is one, otherwise the same one returns when the order is dismissed. With `rescue`, only the order instance acts | 7, 12 |
| CEN-11 | Outside the sub | Patient in the water outside the sub; medic without a suit | `veto: outside the sub without protection`; the medic does not leave | 7 |
| CEN-12 | Non-medics and settings | No medic; an engineer near a patient with an arterial cut, with a tourniquet in the backpack; repeat in combat and with `ntcsbotai.nonmedic` off; idle medic × medic repairing, with a dirty bandage pending; `ntcsbotai.selfcare` off | The engineer applies it only in the first case; maintenance only with the idle medic; no self-care when it is off | 18 |
| CEN-13 | Speech | CEN-01, CEN-02 and CEN-18 with `ntcsbotai.speech` on | One line per event, respecting the cooldown | 20 |
| CEN-14 | Multiplayer matrix | Singleplayer; `./DedicatedServer` with NTCS Bot AI Support; host from the menu; client **without** NTCS Bot AI Support connecting; client **with** NTCS Bot AI Support connecting; SP → MP → SP | Client loads in SP; Server on the dedicated server and on the host; the client joins without downloading NTCS Bot AI Support; the client with NTCS Bot AI Support does not act locally; CEN-01 works in all of them | 1, 20 |
| CEN-15 | Failures and unload | `ntcsbotai debug throw`; `NT_Calculations` off; `ntcsbotai debug nt-silent`; disable the mod in the menu | Degraded mode with the reason and sessions cancelled; restricted mode (`NeedsModProcessing` interventions rejected); `NT unresponsive` after 3 `Uncertain` on distinct patients; no `PluginUnloadVerifier` warning | 2, 19 |
| CEN-16 | Pneumothorax | `giveaffliction pneumothorax 40 "<bot>"` | Needle in the torso; `needlec` appears; no second needle while it is active | 14 |
| CEN-17 | Leg fracture | `giveaffliction fracturedextremity 80 "<bot>" LeftLeg` | Bandage → cast; `plastercast 100` | 15 |
| CEN-18 | Escalation | Casualty with a surgical finding and no bot that can operate (e.g., only non-medics with low medical skill) | `escalate: needs surgery` once in the trace (and speech, if on) | 16 |
| CEN-19 | Surgery ([ADR-0018](adr/0018-surgery-by-bots.md)) | `NTCSBOTAI_SMOKE=surgery`, `surgery-fetch`, `gangrene`, `wait-order`, `surgeon-down` and `loot` | Each procedure finishes with the indication cured and nothing open; supplies far from the patient are fetched and brought back; nobody treats the bot on Wait; with the surgeon dead, another one resumes or closes, with supplies from the body if needed | surgery plan |
| CEN-20 | Continuous arrest and the Wait order in an emergency ([ADR-0020](adr/0020-continuous-resuscitation-and-emergency.md)) | `NTCSBOTAI_SMOKE=arrest` | The patient on Wait, in cardiac and respiratory arrest with blood loss, is treated; no ventilation or transfusion choice interrupts CPR while the arrest lasts | player report |
| CEN-21 | Mass casualties with one medic ([ADR-0020](adr/0020-continuous-resuscitation-and-emergency.md)) | `NTCSBOTAI_SMOKE=mass-casualty` | The four unconscious patients (arrest, arterial cut, respiratory arrest with the cabinet's empty BVM, drowning) receive care; the tank is put into the BVM; the drowning one is pulled out of the water | ADR-0020 |
| CEN-22 | Equipment refill | `NTCSBOTAI_SMOKE=refill` | The AED with a dead battery gets the loose battery and delivers the shock; the BVM with an empty tank gets the loose tank and ventilates | player request |
| CEN-23 | Leg blown off below the knee | `NTCSBOTAI_SMOKE=leg` | The tourniquet is confirmed on the severed leg (treated through the thigh, as the health interface does) and on the intact one | release |

## 5. Recording results
- Each scenario run is recorded with the date, the NTCS Bot AI Support version, the NT version, the scenario, the result (ok/failed) and notes.
- A failed scenario opens a bug with the scenario as its reproduction ([05 §8](05-engineering-standards.md#8-change-process)).
- Before each release, the CEN-14 matrix and all the scenarios of the delivered tasks are run again.
