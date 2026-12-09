# ADR-0022 — Supply conservation: observe what heals on its own, price optional care
- **Status:** Accepted (2026-12-08). Complements [ADR-0015](0015-medic-first.md) and [ADR-0016](0016-triage-by-survival-chance.md).
- **Context (player report):**
  1. Bots spent supplies on findings that heal on their own: a first-degree burn on a patient at almost full health got ointment. The
     triggers were low (burn ≥ 1 → ointment, bleeding ≥ 2 → dressing, any flare of pain → morphine, blood loss ≥ 15 → transfusion) and the
     score never considered what an item costs or how many are left.
  2. NT's own rates (compiled C#, `Neurotrauma.dll`, `NTAfflictionsToAdd`; blood in `Overrides.xml`) say which findings resolve:
     - burns, lacerations, gunshot and explosion wounds below 50 heal at `I/3000` per second (`I` = immunity, 0–100), plus 0.12 with ointment
       and 0.1 with a dressing;
     - a foreign body below 15 comes out at 0.05 per second;
     - bleeding falls by `0.1·c` per second (`c` = clotting: 1 with an intact liver and no streptokinase) and adds blood loss `bleeding/60`
       per second;
     - blood loss regenerates 0.4 every 4 s while nothing is lost;
     - `severepain` is set on a flare and decays at once;
     - but wounds feed the limb's infection (burn `/100`, lacerations, gunshot, explosion and foreign body `/200`, bites `/150` per second),
       which immunity clears at `I/1000`; above 10 the infection inflames, at 50 it can become sepsis.
  3. A raised threshold would be blind to the patient's state and to the stock; a general expected-loss model (death, sequel, incapacitation
     weighted over a forecast) needs weights nobody can calibrate and fails by waiting where it should not.
- **Decision:**
  1. **Only self-limiting findings, inside a safe envelope.** The profile declares an `ObservationRule` per condition that heals on its own
     (03 §14): a small burn, a small foreign body, clotting bleeds, mild blood loss with no bleeding, an isolated flare of pain. Each rule has
     entry checks and looser stay checks (hysteresis), and a common envelope: conscious, blood pressure ≥ 75 (stay 70), hypoxemia ≤ 1 (stay 2),
     immunity ≥ 90 (stay 80), no sepsis, no immunosuppressant. A missing reading never passes. Every other finding, and every immediate threat,
     is selected exactly as before; progressive injuries (fractures, dislocation, neck and rib fractures, infection, sepsis, radiation) are
     never observed.
  2. **Pending, then observing.** The entry checks must hold for 10 s in a row (pending: the treatment waits); then the finding is observed. It
     leaves as soon as a check fails, and the usual care resumes at once (the 30 s "nothing actionable" memory is dropped). A pending finding
     does not cancel the choice already in progress.
  3. **Optional care pays its price.** Inside the envelope, a treatment is still allowed when a medic (or acting medic) is free, nobody on
     the team is waiting for real care, and the recovery time it saves (×1.5 for a real player) reaches the price of the item at its stock tier:
     lifesaving 15 / 45 / never minutes, standard 5 / 15 / never, for plenty / low / critical. Stock comes from a census per team at each
     dispatch (submarine and docked subs, bots and the dead included, a living player's items excluded): reserve max(2, ⌈N/2⌉) lifesaving,
     max(1, ⌈N/4⌉) standard for a crew of N; critical at or below the reserve, low up to twice; a tier worsens at once and improves only with one
     unit more held for 5 s.
  4. **The scarce item loses ground.** In the lowest threat band, a consumable's score is multiplied by 1 / 0.85 / 0.6 for plenty / low /
     critical: among similar options the abundant one wins; the only option is still chosen.
  5. **Dispatch.** Held findings call no medic; a patient with only optional care is served last, by a `Full` helper, and only on a team with
     nobody unserved. A real player wins a clinical tie (same group, threat and time to death), never against a more urgent bot.
  6. **Transparency.** Trace lines (`observation pending`, `observing`, `observation ended`), `ntcsbotai patient` (state, reason, minutes a
     treatment would save), `ntcsbotai status` (supplies short of plenty), and a chat line to a real player whose minor injury is left to heal.
     The server setting `ntcsbotai.conserve` (on by default) turns all of it off.
- **Alternatives considered:**
  - Raise the triggers: simple, but blind to the patient and the stock, and wrong both ways.
  - Expected loss with weighted outcomes over a 120 s forecast: uncalibrated weights, opaque to players, unsafe failure mode.
  - Forecast the crew's future demand per item: far more machinery than the problem needs.
- **Consequences:**
  - (+) Items are no longer spent on findings that heal; scarce items are kept for whoever needs them; players hear why a bot left a minor
    injury alone.
  - (−) Thresholds and prices are starting values to be calibrated in play.
  - (−) NT's clotting and healing multipliers from talents and stats are not read: only liver damage and streptokinase disqualify clotting.
  - (−) A patient nobody can reach keeps the team "unserved" and blocks optional care there.
- **References:** 03 §4 and §14; [02 §6.5](../02-architecture.md#65-coordination); `ConservationPolicy`, `ObservationBoard`, `SupplyBoard`,
  `ConservationPack`, `RoundCoordinator`.
