# ADR-0020 — Continuous resuscitation and no forgotten patient
- **Status:** Accepted (2026-12-08). Revises, in ADR-0018, the untouchability under the Wait order.
- **Context (player reports):**
  - The medic would start chest compressions, drop them, come back, in a cycle.
  - A patient in cardiorespiratory arrest was left on the floor with the medic standing next to her.
  - Causes found in the code:
    1. The CPR score comes from ETR (~0.008 in arrest); the BVM, the transfusion and the like score 0.03–0.6 and won at every dose window. The reassessment also did not pass the current choice, so hysteresis never acted.
    2. CPR's "patient conscious" block read the instantaneous consciousness, which oscillates in fibrillation.
    3. NT puts the empty BVM in the cabinet, and the bot never loaded the tank: respiratory arrest was left with no option at all.
    4. An incapacitated drowning patient, with no other finding, never entered dispatch.
    5. The Wait order left the patient untouchable even when incapacitated and dying.
    6. The "nothing actionable" mark of a medic without the item excluded the medic who carried it.
- **Decision:**
  - **Arrest focus** (03 §4): while there is a cardiac arrest, only CPR, the AED, the defibrillator, adrenaline and massive immediate hemorrhage compete. In NT, with no circulation the available oxygen and the target pressure are zero: everything else waits.
  - **Continuity:** the 1 s CPR reassessment passes the current choice (25% hysteresis); a recently treated immediate threat goes to the back of the queue of its band (it yields to another emergency, never to a lesser finding) and does not pull the medic away from the patient.
  - **CPR and consciousness:** in arrest, never blocked; outside arrest, it tolerates 5 s of oscillation.
  - **Prepared empty item:** with the required content available (a loose tank), the empty BVM becomes a candidate with the preparation time; the fetch step loads the tank. Never a suit's tank.
  - **Incapacitated in danger** becomes a finding (`unsafe_unconscious`, 0.85) and enters dispatch; the secure step resolves it.
  - **The Wait order yields in an emergency** (`WaitOrderPolicy`): incapacitated, immediate threat and no player touching the patient for 10 s. Only what saves the life, never surgery. With the player attending, the order remains in force.
  - **Item-aware mark:** whoever carries an item that was missing is not excluded.
- **Alternatives considered:**
  - Scoring CPR like the other interventions: it would mix time to reversal with benefit and break the choice among CPR, AED and adrenaline, which ETR resolves well.
  - Focus also on fibrillation: without an AED, the BVM would sit idle for ~40 s with the patient not breathing; the immediate-threat cover is enough for the shock to come soon.
  - Keeping the Wait order absolute: the incapacitated bot cannot treat itself, and nobody else would attend it.
- **Consequences:**
  - (+) Compressions stop only to reverse the arrest (shock, adrenaline) or for massive hemorrhage; the medic does not stand idle next to someone who can be helped.
  - (+) The cabinet BVM now works without a player carrying it beforehand.
  - (−) In arrest with high blood loss, the transfusion waits for circulation to return (in NT it does not act before then).
  - (−) A bot put on Wait by the player may be attended by another when it passes out in an emergency and the player is not with it.
- **References:** [03 §4–§5, §7](../03-clinical-model.md); [02 §6.5](../02-architecture.md#65-coordination); `TreatmentSelector`, `CirculationPack`, `AirwayPack`, `WaitOrderPolicy`, `NothingActionableBoard`, `AcquireStep`.
