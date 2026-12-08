# 07 — Roadmap

> Where NTCS Bot AI Support is going, and **through which extension point** each evolution enters ([02 §8](02-architecture.md#8-extension-points)). Future items are not date commitments; the order reflects value and risk.

## v1 — First aid (planned)

| Phase | Deliverable | Tasks |
|---|---|---|
| 0. Safe foundation | Client/Server builds, server-only package, injection, NT probe, degraded and restricted modes, unloading | 1–2 |
| 1. Lifecycle and arbitration | Initial Core, ownership, sessions with generation, steps as handlers, canonical instance, safety veto, trace | 3–7 |
| 2. Hemorrhage slice | Typed catalog, assessment, doses, selector, safe fetch, application with evidence | 8–11 |
| 3. Coordination | Dispatch with tenure and self-care | 12 |
| 4. v1 protocols | Resuscitation (ETR), blood, fluids, airway, operational, maintenance, securing the patient | 13–17 |
| 5. Policy | Non-medics, settings, maintenance only when idle | 18 |
| 6. Hardening | Full guard, degradation, liveness, performance, unloading | 19 |
| 7. Polish | Speech, README, final matrix | 20 |

## v1.x — Planned improvements

| Improvement | Value | Entry |
|---|---|---|
| Fine-tuning of weights and thresholds with gameplay data | More natural decisions | R9 (ADR + 03) |
| Medic's personal kit: restock tourniquets, bandages and O− when idle | Faster response, looks "prepared" | new step (R5) + policy |
| Bot patient waits for the medic: short, safe meeting, never in combat or flight | Less chasing | new step (R5) + coordination |
| Additional items: `autocpr`, `liquidoxygenite`, `mannitol` | Clinical coverage | R1 |
| Take the stabilized patient to the infirmary or the gurney | Continuity | new step (R5) |
| Visual overlay in singleplayer (`why` on screen) | Debugging and fun | Diagnostics (E-06) |

## v2 — Larger expansions

| Expansion | Description | Entry | Prerequisite |
|---|---|---|---|
| **Surgery, phase C** | Transplant of a destroyed organ with a donor organ already in the submarine, and a prosthesis after amputation. Phases A and B (repairs, drains, osteosynthesis, spinal implant, amputation) already exist ([ADR-0018](adr/0018-surgery-by-bots.md)) | new procedures in the `surgery` package (E-09) | Research on organ compatibility, immunosuppressant and prostheses in NT |
| **Diagnosis** | The bot only "knows" what it has examined (scanner, visible signs) | perception policy (E-04) | Assess the scanner's cost in NT (radiation) |
| **Team roles** | Two rescuers on the same patient (resuscitation + hemorrhage) | coordination (E-05) + ADR | Measure the real gain in v1 |
| **Base-game profile** | Work without NT, with the standard medicine | new profile (R4) | — |
| **Own-overhaul profile** | NTCS Bot AI Support as the medical AI of the overhaul planned by the author | new profile (R4) | Overhaul with clinical state in afflictions and treatments via `ApplyTreatment` |

## Open questions
1. How much does CPR performed by bots actually reverse arrests in NT? The LuaCs bridge of the CPR hooks needs to be validated in the game (Task 13).
2. Does the server-only package behave as expected in practice? (CEN-14, Task 1.)
3. Do the tier weights and threat thresholds produce natural behavior? Calibrate after the hemorrhage slice.
4. Is a global item index worth it? Only if performance measurement shows the need (NFR-06).
5. ~~Final mod name, license and author~~ Decided for 1.0.0: "NTCS Bot AI Support", MIT license, `Company` = "NTCS Bot AI Support".
