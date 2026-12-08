# ADR-0021 — Steps keep running during walks; reach follows the game's healing rule
- **Status:** Accepted (2026-12-08, release review for 1.0.0). Complements [ADR-0013](0013-steps-as-handlers.md).
- **Context (release review and a player report):**
  1. `TreatPatientObjective` kept the game's default `ConcurrentObjectives = false`, so the game did not call `Act` while a
     walk (`AIObjectiveGoTo` child) ran. The 1 s reassessment during a fetch, the revalidation of the drag destination and
     the surgery supply fetch never ran mid-walk. Worse, as soon as a surgeon's walk to a distant cabinet completed, the
     next tick sent the surgeon back to the patient before the item was picked up, forever.
  2. Ownership renews only on new milestones (02 §6.1), and a walk reported none, so a fetch or drag longer than 20 s
     expired the session.
  3. Reach was a distance only (100 units to arrive, 150 to apply): a stunned medic, one on a ladder or one without hands
     still "treated", and CPR kept pumping after the patient was dragged away.
  4. A player and a bot could give the same delayed-effect drug in the same window: the player's dose is not in the reading
     before its delivery time.
  5. A grenade blew a player's leg off below the knee. `Ragdoll.GetLimb` skips severed limbs, so the plugin passed a null
     limb to `Item.ApplyTreatment`; Neurotrauma's handler failed silently and the bot retried the tourniquet every 30 s
     while the patient bled out.
- **Decision:**
  1. `TreatPatientObjective.ConcurrentObjectives = true`: the step handler ticks every frame, walk or not. Children stay
     idempotent (`RunChild` creates each once per key) and every step that creates them cancels them in `Exit`. Cancelling
     a walk that has not finished resets the steering and the path, as the game does on completion or abandon.
  2. New progress milestone `walk:{child}:{1 m band}`: getting closer to the target of any running walk (fetch, position,
     drag) renews ownership.
  3. One reach rule, the game's own for the health window: `CanTreat = self-care || patient.CanBeHealedBy(medic)` (the
     medic can interact, has a hand, is not climbing, is within 160 units; no line-of-sight test). It gates arrival,
     application, CPR (which walks back when it fails) and surgery. Medics that cannot interact or have lost both hands are
     not dispatched.
  4. A delayed-effect drug (`DeliverySeconds > 0`: morphine, naloxone, adrenaline, antibiotics) waits while a player has
     tended the patient within `max(10 s, delivery)`.
  5. `LimbMap.FindLimb` returns what the health interface passes: the first limb of the site's health region, severed or
     not (the thigh, for a leg). Neurotrauma redirects the effect to the stump.
- **Alternatives considered:**
  - Keep the default and move the checks into `Update`: duplicates the step logic outside the handlers.
  - Require line of sight to treat: the game does not, and raycasts fail in tight geometry.
  - Record player treatments: there is no hook for them without patching ([ADR-0001](0001-official-plugin-separate-addon.md)).
  - Cache world items per round, prune the dose history: measured cost is negligible, and pruning interferes with the
    liveness sequence ([ADR-0011](0011-nt-probe-and-restricted-mode.md)).
- **Consequences:**
  - (+) Rechecks, drag revalidation and supply fetches work during walks; long walks keep their session; treatment follows
    the same rule as players; limbs blown off are treated.
  - (−) Every step must stay correct when ticked while a child runs; the smoke suite (`surgery-fetch`, `leg`, the default
    battery and the other modes) is the check.
  - (−) Like a player, a bot may treat through a closed door within 160 units.
- **References:** [02 §5.5](../02-architecture.md#55-application-and-verification), [02 §6.1](../02-architecture.md#61-lifecycle-ownership-and-sessions);
  [ADR-0013](0013-steps-as-handlers.md); `TreatPatientObjective`, `PositionStep.CanTreat`, `ApplyStep`, `CprStep`,
  `SurgeryStep`, `LimbMap`.
