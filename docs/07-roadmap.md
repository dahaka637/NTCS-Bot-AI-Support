# 07 — Roadmap

> Where NTCS Bot AI Support is going, and **through which extension point** each evolution enters ([02 §8](02-architecture.md#8-extension-points)). Future items are not date commitments; the order reflects value and risk.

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
1. How often does CPR by bots actually reverse an arrest in NT? To be measured in real games.
2. Do the tier weights and threat thresholds produce natural behavior? To be calibrated with gameplay data.
3. Is a global item index worth it? Only if performance measurement shows the need (NFR-06).
