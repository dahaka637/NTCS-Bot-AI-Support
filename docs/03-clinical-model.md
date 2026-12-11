# 03 — Clinical model

> **Normative.** Single source of the clinical values of NTCS Bot AI Support: scales, formulas, the selection algorithm, evidence, and the catalog of conditions and interventions of the Neurotrauma profile. Code and tests must match this document; changes start here ([05-engineering-standards.md](05-engineering-standards.md) §8).
> **Domain source:** Neurotrauma CS 2.1.0h1 (rates read from 2.0.15). Identifiers in `NtIds`.

## 1. Clinical scope
**First aid:** keep the patient alive, then operational. **Surgery** ([ADR-0018](adr/0018-surgery-by-bots.md)): the definitive treatment of what only surgery resolves (§13). The protocol packages are `hemorrhage`, `circulation`, `airway`, `operational`, `maintenance`, `toxicology` and `surgery`.

## 2. Concepts and scales

### 2.1 Sites (`BodySite`)
`Head`, `Torso`, `LeftArm`, `RightArm`, `LeftLeg`, `RightLeg` (limbs) and `Body` (afflictions without a limb). **Extremities** = arms and legs. Mapping from the game: `Limb.type`, with hands and forearms → arm and thighs → leg. No limb → `Body`.

### 2.2 Readings
The strength of an affliction at a site (`PatientSnapshot.Get`), without a site (`Body`), or the maximum across sites (`Max`). **A missing reading is 0.** Therefore, conditions that depend on a "low" value must require the **presence** of the reading (for example, `low_pressure`).

### 2.3 Threat
A number from 0 to 1 per finding: **how close to death or incapacitation**. **0 means absent**: the `Assessor` discards it. Informational-only findings use 0.01.

### 2.4 MARCH tiers and weights

| Tier | Meaning | Score weight |
|---|---|---|
| M | Massive hemorrhage | 1.6 |
| A | Airway | 1.5 |
| R | Respiration | 1.4 |
| C | Circulation | 1.3 |
| D | Neurological dysfunction and safety | 1.1 |
| O | Operational (fractures, dislocations, pain, burns) | 1.0 |
| K | Maintenance | 0.6 |
| X | Needs surgery (informational) | 0 |

### 2.5 Triage categories and bands
Patient category:
- `Immediate`: maximum threat ≥ 0.8;
- `Urgent`: ≥ 0.5;
- `Delayed`: any O or D finding, or an M, A, R or C finding with threat below 0.5 (e.g., light limb bleeding; otherwise it would never be treated);
- `Minor`: any K or X finding;
- `None`: all other cases.

A dead patient, or one suspended by the mod (in NT, in the stasis bag, which freezes progression and forces arrest every cycle), → `None`, with no findings. The selector's **threat bands** use the same cutoffs: ≥ 0.8 / ≥ 0.5 / < 0.5.

### 2.6 Prognosis and expectant
With several wounded and few rescuers, the most severe patient should not always go first: someone who will not survive even if treated now takes the time of someone who would survive ([ADR-0016](adr/0016-triage-by-survival-chance.md)). On every reading, the profile computes an untreated `Prognosis`:

- **Time to death** (`SecondsToDeath`). In NT, death comes from neurological damage (200), which rises by `hypoxemia/100 + traumatic shock/100` per second. With the heart or breathing stopped, hypoxemia goes to 100 (+1/s). Time = (200 − neurological damage) ÷ rate; a rate below 0.05/s → no clock (infinite).
- **Time to reverse the cause** (`ReversalSeconds`), the longest one present: cardiac arrest **40 s** (CPR, adrenaline, defibrillator at 20 to 40% per shock); respiratory arrest **10 s** (BVM); hypoxemia ≥ 50 without arrest **20 s** (blood, saline).
- **Expectant:** time to death < time to reverse.

Dispatch orders the patients (02 §6.5): recoverable `Immediate` → `Urgent` → expectant `Immediate` → `Delayed` → `Minor`. Within each group: highest threat, then shortest time to death. The expectant patient is not abandoned: they get whichever rescuer is left over (including a non-medic, if no medic is free) and, when the recoverable patients are out of danger, the medic.

## 3. Skill (probability of success)

| Formula | P(success) | Used by |
|---|---|---|
| `Linear` | clamp(skill/req; 0; 1); `req ≤ 0` → 1 | items with logic in the mod's C# (in NT, the item handlers) |
| `VanillaXml` | min(1; clamp((skill − req + 100)/100; 0; 1) ÷ 0.5), because of the base game's `Rand(0; 0.5) < degree` roll | XML-only items |
| `None` | 1 | actions with no skill check in the selector (adrenaline, blood, CPR, AED, defibrillator): the CPR, AED and defibrillator chances enter the ETR (§5) |

**Unknown `NT_vanillaSkillCheck`** (heuristic probe): for `Linear`, use **min(Linear, VanillaXml)**. If the probe reports `true`, use `VanillaXml`; if `false`, `Linear`. The skill used is the rescuer's **medical** skill (NT's surgical skill equals the medical one without the NTSP addon).

## 4. Selection algorithm
`TreatmentSelector.Select(assessment, medic, items, history, now, current, catalog)`:

1. **Candidates:** for each finding, every catalog intervention that treats it, combined with every possible item (hand, inventory with backpacks, world) or with no item, if the intervention does not require one. The site is that of `TargetSite(finding)`.
   - **Time to hand:** hand 0 s; inventory (including backpacks) 1 s; world = distance ÷ 300 + 1 s (running ≈ 300 units/s, an estimate).
   - `Charges = null` (unknown charge) is treated as sufficient.
   - **Empty or spent item:** `RequiredContent` lists the accepted contents (BVM: oxygen tank or oxygenite tank, depending on the intervention; AED and defibrillator: ordinary or fulgurium battery; spray: antiseptic). Spent content (a zeroed battery, antiseptic nearly gone, a tank below 10%) counts as absent. With no usable content (the cabinet BVM, which NT places without a tank; the AED after the last shock), the candidate uses the nearest accepted content that works (ready and with charge; never the zeroed battery, nor the one inside the device itself, nor the content of an item reserved by another pair): time to hand = item + content + **2 s**, and the device's charge becomes that of the content (a loose battery reports the shocks it would give; with no information, sufficient). The fetch step removes the spent content (or whatever does not suit the intervention), loads the new one before going to the patient, checking again where it is, and swaps the planned content if another turns out better. A suit or mask tank (including the medic's own) and a tank below 10% never qualify.
2. **Hard filters**, in this order. Each rejection records (intervention, reason):
   1. the intervention's `Blocker` (contraindication or precondition), which sees patient, site, item and rescuer (`BlockerContext`);
   2. `MaxPatientCategory` (patient category worse than the limit);
   3. `NeedsModProcessing` with the medic in restricted mode;
   4. lockout (`DoseHistory.IsLockedOut`);
   5. backoff: ≥ 2 failures of the same intervention at the same site in the last 60 s;
   6. **risk gate:** (1 − P) × `FailureHarm` > **0.05**;
   7. required item missing or not ready (`Ready = false`), or ETR infeasible (the `Etr` function returned `null`);
   8. **supply conservation** (§14, [ADR-0022](adr/0022-supply-conservation.md)): a finding held back by its observation rule rejects its
      candidates (`observation pending`, `observing`) unless an optional treatment pays off; a pending finding does not reject the choice
      already in progress.
3. **Bands:** only the candidates of the **highest threat band that has at least one viable candidate** compete.
   - **Focus:** with a finding of a condition marked as focus (`ConditionDef.Focus`; in NT, cardiac arrest), only the interventions that treat that finding and those for immediate massive hemorrhage (group M with threat ≥ 0.8) enter the contest. The rest waits for circulation to return: in arrest, NT zeroes the available oxygen and the target pressure, so ventilating, transfusing or giving saline do not change the outcome, and every second without compression is neurological damage. Without the focus, the BVM (redose every 2 s) and the transfusion (every 3 s) would interrupt CPR at every dose window.
   - **Covered:** a finding with an intervention that treats it confirmed (`Triggered`) at the same site less than **15 s** ago. For group M, it counts in the lowest band: each site gets its first dressing before a second one at the same place. For an immediate threat (≥ 0.8, outside group M), it stays in its band and only goes to the end of the queue: each immediate threat gets the first action before another repeats (e.g., in post-arrest fibrillation, the shock comes after one ventilation, not after several), but it never falls behind an urgent or operational finding.
   - **Short wait:** a candidate blocked only by the lockout that opens within **3 s**, or only by a reusable tool on refill (`Ready = false` with charge; without a battery it does not count), is scored as if viable. If it is better than the chosen one (higher band, or the same band with a score above 1.25 × the chosen one's) and the chosen one needs more than **3 s** to reach the hand (or there is no chosen one), the selection chooses nothing and signals `Waiting`: the rescuer stays with the patient and selects again every 0.5 s, for at most **5 s** in a row; after that, it proceeds with the best available option. Example: ventilate the respiratory arrest every 2 s instead of going to the cabinet.
4. **Score** within the band = threat × `Benefit` × P ÷ (1 + `SecondsToHand` + `ApplySeconds`) × tier weight.
   - **Interventions with an ETR** (those that define `Etr`): score = threat ÷ (1 + ETR) × tier weight. `Benefit` and P are already inside the ETR (§5).
   - **Contaminated item** (`Contaminated`) divides the score by 2.
   - **Scarce consumable** in the lowest band (threat < 0.5): the score is multiplied by 1 / 0.85 / 0.6 for a plenty / low / critical stock
     (§14.3). It never rejects: the only option is still chosen.
5. **Deterministic tie-break:** uncontaminated item → lower `SecondsToHand` → lower `ItemEntityId`.
6. **Hysteresis:** if the current choice is still valid, it is replaced only if the best exceeds `current score × 1.25`. **Exception:** a new finding in a higher band preempts with no margin. The current choice is that of the step in progress (e.g., CPR during the 1 s reassessment); after an intervention is applied, there is no current choice.
7. **Output:**
   - the chosen one (or none);
   - `Ranked`: the viable candidates of the winning band, in score order;
   - the rejections;
   - `Escalation` (text, when there is `needs_surgery` or a finding that only surgery treats, §10).

8. **Revalidation** (`StillViable`): immediately before applying, with a fresh reading of the patient, the choice must still be viable (same intervention, site and item, passing all the filters) and have no pending preparation (a BVM that lost its tank goes back to the fetch). During the fetch of an item, the selection runs again every **1 s** with the current choice (hysteresis): a higher-band threat, a much better option, or a choice that stopped being valid swaps the fetch and releases the reservations. Without this, the medic would apply a cast after the patient had stopped, or a needle on a pneumothorax that someone else had already resolved.

## 5. Resuscitation
**ETR** (expected time to reversal) = expected time until the **return of circulation**, that is, no arrest **and** no fibrillation. Each resuscitation intervention defines its own `Etr` function in the `circulation` package: the mechanics belong to NT, and the Core only uses the number. **t** = time to hand of the item (§4). **Reachable AED** = AED present among the items, ready (`Ready`) and with charge (`Charges ≠ 0`).

| Intervention | In arrest (`cardiac_arrest`) | In fibrillation (`fibrillation`, `increased_heart_rate`) |
|---|---|---|
| `aed` | t + 1 + 3.2 + (1/P − 1) × 5, with P = clamp(skill/200; 0.2; 0.4) | t + 1 + 3.2 (clears the fibrillation deterministically) |
| `adrenaline` → `aed` | t_adr + 1 + t_AED + 1 + 3.2. It is deterministic: adrenaline converts the arrest into fibrillation 20, and the AED clears it | — |
| `adrenaline` without a reachable AED | t_adr + 1 + 20 ÷ f (CPR ends the fibrillation); with CPR blocked, t_adr + 1 + 120 (last resort) | — |
| `defibrillator` | t + 1 + 2 + (1/Pₐ − 1) × 5, with Pₐ = (skill/100)⁴ | t + 1 + 2 + (1/P_f − 1) × 5, with P_f = (skill/100)² |
| `cpr` | (`cardiacarrest` − 5) ÷ (2 × f) + 20 ÷ f | `fibrillation` ÷ f |

- **Cooldown and delay:** the shock takes effect 3.2 s (AED) or 2 s (defibrillator) later. The 5 s cooldown starts at the same time, so repeats come every 5 s.
- **Zero chance:** with P = 0 (for example, a defibrillator at skill 0), the ETR is infeasible.
- **f**, the fraction of time with `cpr_buff` active, = 1 − (1 − P_pump)⁴, with P_pump = clamp((0.007 × skill)²; 0.05; 0.5).
  - Where it comes from: one pump per second; each success fills `cpr_buff` (cap 2), which decays 0.5/s, that is, lasts 4 s. While it is active, the arrest drops 2/s and the fibrillation 1/s.
  - Below 5, the arrest becomes fibrillation 20 (hence the 20 ÷ f term).
  - Examples with arrest 100: skill 60 → f ≈ 0.54 → ≈ 125 s; skill 100 → f ≈ 0.93 → ≈ 72 s.
  - Consequence: a reachable AED usually beats CPR, and **a lone rescuer goes to fetch it** instead of doing CPR indefinitely.
- **AED charge:** shocks = ⌈battery condition ÷ drain⌉, with drain 10 if the battery is fulgurium and 20 otherwise (NT accepts any positive charge before deducting).
  - **In arrest:** if 1 − (1 − P)^shocks < 0.5 and there is an adrenaline **usable now** among the items (`afadrenaline` ≤ 30 and outside the redose window), the AED-alone ETR is **infeasible**, and the adrenaline → AED path wins. With adrenaline still acting or in its window, the AED remains a candidate. In fibrillation the shock is deterministic, and the rule does not apply.
  - Zero shocks → infeasible, unless a battery is at hand: the empty item is prepared (§4).
  - Unknown charge (`null`) → no charge rule.
- **Post-arrest continuity:** for 60 s after the last observed arrest, fibrillation has threat **0.9**. This guarantees the sequence with the AED.
- **CPR:** in arrest, it is never blocked by consciousness: NT removes it within seconds, and dropping the patient in that interval left the medic standing idle beside them. Outside arrest (fibrillation), it is blocked only with the patient awake and not incapacitated in the last **5 s** (`Vitals.RecentlyIncapacitated`): consciousness oscillates, and the game's CPR only acts on someone who is incapacitated. The rescuer's simplified physics no longer blocks it: CPR turns on their full physics ([ADR-0017](adr/0017-secure-the-incapacitated.md)). Each pump is a mark, and a success counts as `Triggered`. With skill < 50, the game's CPR hurts the chest, but it is still better than nothing when there is no faster option.
- **Massive hemorrhage × arrest:** only the immediate one enters the focus, and the score decides. A tourniquet already in hand wins; a distant tourniquet loses to the AED in hand; a small bleed waits.

## 6. Execution evidence

| Intervention | Execution signal (`Triggered`) | Failure signal (`ExecutionFailed`) |
|---|---|---|
| `tourniquet` | `tourniqueted` ≥ 1 on the limb | `blunttrauma` +5 on the limb **and** item not consumed |
| `bandage`, `plastiseal`, `fracture_bandage`, `head_bandage`, `torso_bandage`, `rebandage` | `bandaged` +10 at the site | — |
| `suture` | `suturedw` present on the limb | `internaldamage` +5 |
| `antibiotic_glue` | item consumed | — |
| `gypsum` | `plastercast` ≥ 90 | item consumed without `plastercast` |
| `needle` | `needlec` ≥ 90 | `organdamage` +8 |
| `adrenaline` | `afadrenaline` rose | — |
| `aed`, `defibrillator` | **any** battery drop (the last charge may be partial) | — |
| `cpr` | CPR success hook | — (pump failures are only marks) |
| `transfusion` | `bloodloss` dropped ≥ 15 or item consumed | — |
| `saline` / `ringer` | `afsaline` / `afringerssolution` rising (delivery continues) | — |
| `naloxone` | `opiateoverdose` falling | — |
| `bvm_oxygen` / `bvm_oxygenite` | `oxygenlow` dropped ≥ 30 / `respiratoryarrest` dropped | — |
| `wrench_analgesic` / `wrench_cold` | `dislocation` = 0 | `fracturedextremity` +1 |
| `morphine` | `analgesia` rising | — |
| `ointment` / `ointment_infection` | `ointmented` rose | — |
| `tweezers` | `foreignbody` dropped | `internaldamage` +5; traumatic shock ≥ 20 (each extraction adds 5; above 30, respiratory arrest) |
| `remove_tourniquet` | `tourniqueted` = 0 | `bleeding` +10 on the limb |

**Execution limit:** max(4 s; 2 × the NT interval). No signal by then → `Uncertain`.

## 7. Condition catalog

| ID | Package | Tier | Sites | Threat (presence → value) |
|---|---|---|---|---|
| `arterial_bleed` | hemorrhage | M | extremities | `arterialcut` > 0 and `tourniqueted` < 1 → **0.95** |
| `limb_bleeding` | hemorrhage | M | all limbs | `bleeding` ≥ 2 → clamp(bleeding/60; 0.1; 0.8) |
| `cardiac_arrest` | circulation | C | Body | `cardiacarrest` > 0.1 → **1.0** |
| `fibrillation` | circulation | C | Body | `fibrillation` ≥ 1 → **0.9** if there was an arrest in the last 60 s; otherwise clamp(fibrillation/40; 0.3; 0.8) |
| `increased_heart_rate` | circulation | C | Body | `increasedheartrate` ≥ 50 → clamp(value/100 × 0.6; 0.3; 0.6) |
| `blood_loss` | circulation | C | Body | `bloodloss` ≥ 45 → 0.9; ≥ 30 → 0.6; ≥ 15 → 0.3 |
| `low_pressure` | circulation | C | Body | `bloodpressure` reading **present** and < 70 → 0.5 (with high blood loss, the transfusion comes first by band; without compatible blood, saline holds the pressure) |
| `respiratory_arrest` | airway | A | Body | `respiratoryarrest` > 0.1 → **0.95** |
| `pneumothorax` | airway | R | Body | `pneumothorax` ≥ 10 → clamp(value/40; 0.3; 0.9) |
| `tamponade` | airway | C | Body | `tamponade` ≥ 10 → clamp(value/40; 0.3; 0.9) |
| `unsafe_unconscious` | airway | D | Body | incapacitated (with the 5 s tolerance) **and** a hull that is dangerous for someone lying down (the secure criterion) or a suit without air → **0.85**. No intervention: the secure step is what resolves it. Without it, an incapacitated patient who is drowning never entered dispatch |
| `fractured_extremity` | operational | O | extremities | `fracturedextremity` ≥ 1 and `plastercast` = 0 → leg 0.5; arm 0.35 |
| `dislocation` | operational | O | extremities | `dislocation` ≥ 1 → 0.4 |
| `neck_fracture` | operational | D | Head | `fracturedneck` ≥ 1 and head without `bandaged` → 0.6 |
| `rib_fracture` | operational | O | Torso | `fracturedribs` ≥ 1 and torso without `bandaged` → 0.35 |
| `severe_pain` | operational | O | Body (max.) | `severepain` > 0 and `analgesia` < 1 → 0.3 |
| `burn` | operational | O | limbs | `burn` between 1 and 50 → 0.3 |
| `foreign_body` | operational | O | limbs | `foreignbody` ≥ 8 and (`gunshotwound` ≥ 1 or `explosiondamage` ≥ 1) → 0.2 |
| `dirty_bandage` | maintenance | K | limbs | `bandageddirty` ≥ 10 and `bleeding` ≤ 5 → 0.2 |
| `tourniquet_after_repair` | maintenance | K | extremities | `tourniqueted` ≥ 1 and `arterialcut` = 0 → 0.4 |
| `infected_wound` | maintenance | K | limbs | `infectedwound` ≥ 20 → 0.2 |
| `needs_surgery` | maintenance | X | Body | `gangrene` ≥ 15 or `burn` > 50 → **0.01** (informational: ointment only works up to 50 and NT asks for surgery; the other triggers became surgical findings, §13.1) |
| `husk_infection` | toxicology | C | Body | `huskinfection` ≥ 80 → 0.85; ≥ 50 → 0.6; ≥ 5 → 0.3 |
| `cyanide_poisoning`, `sufforin_poisoning`, `morbusine_poisoning` | toxicology | C | Body | poison ≥ 50 → 0.9; ≥ 5 → 0.6 (NT makes these poisons stop breathing and the heart) |
| `deliriumine_poisoning` | toxicology | C | Body | `deliriuminepoisoning` ≥ 50 → 0.6; ≥ 5 → 0.4 |
| `radiation_sickness` | toxicology | O | Body | `radiationsickness` ≥ 100 → 0.6; ≥ 25 → 0.3 |
| `sepsis` | toxicology | C | Body | `sepsis` ≥ 40 → 0.6; ≥ 10 → 0.4 (grows on its own and leads to gangrene, neurological and organ damage) |

## 8. Intervention catalog
Columns:
- **Skill:** formula and requirement (§3).
- **B/H:** `Benefit` / `FailureHarm`.
- **Times:** apply / delivery / redose, in seconds.
- **NT:** `NeedsModProcessing`.
- **Cat.:** `MaxPatientCategory`.

| ID | Treats | Items (preference order) | Skill | B/H | Times | NT | Cat. | Blockers |
|---|---|---|---|---|---|---|---|---|
| `tourniquet` | arterial_bleed | `tourniquet` | Linear 30 | 0.95 / 0.1 | 2 / 0 / 0 | no | — | site is not an extremity; `tourniqueted` ≥ 1 |
| `plastiseal` | limb_bleeding | `antibleeding2` | Linear 22 | 0.6 / 0.05 | 2 / 0 / 6 | no | — | — |
| `bandage` | limb_bleeding | `antibleeding1` | Linear 10 | 0.45 / 0.05 | 2 / 0 / 6 | no | — | — |
| `suture` | limb_bleeding | `suture` | Linear 30 | 0.7 / 0.2 | 3 / 0 / 6 | no | — | no open wound on the limb (`gunshotwound`, `lacerations`, `bitewounds`, `explosiondamage` ≤ 0.1) |
| `antibiotic_glue` | limb_bleeding | `antibleeding3` | VanillaXml 55 | 0.75 / **0.9** | 2 / 0 / 6 | no | — | — (the risk gate covers the heart attack on failure) |
| `adrenaline` | cardiac_arrest | `adrenaline` | None | 1.0 / 0 | 1 / 0 / 60 | no | — | `afadrenaline` > 30 |
| `aed` | cardiac_arrest, fibrillation, increased_heart_rate | `aed` | None (chance in the ETR) | 1.0 / 0 | 1 / 0 / 0 | no | — | AED without charge or on cooldown (`Condition` = 0) |
| `defibrillator` | cardiac_arrest, fibrillation | `defibrillator` | None (chance in the ETR) | 1.0 / 0 | 1 / 0 / 0 | no | — | no charge or on cooldown |
| `cpr` | cardiac_arrest, fibrillation | — | None (chance in the ETR) | 1.0 / 0 | continuous | no | — | conscious patient (the rescuer gets full physics) |
| `transfusion` | blood_loss | `antibloodloss2`, `bloodpacko_positive`, `bloodpacka_negative`, `bloodpacka_positive`, `bloodpackb_negative`, `bloodpackb_positive`, `bloodpackab_negative`, `bloodpackab_positive` | None | 0.7 / 0 | 2 / 0 / 3 | no | — | incompatible pack (§9); unknown type and pack ≠ O− |
| `saline` | low_pressure | `antibloodloss1` | Linear 10 | 0.4 / 0 | 2 / 10 / 15 | **yes** | — | `acidosis` > 20 |
| `ringer` | low_pressure | `ringerssolution` | Linear 20 | 0.4 / 0 | 2 / 10 / 15 | **yes** | — | `alkalosis` > 20 |
| `naloxone` | respiratory_arrest | `antinarc` | VanillaXml 39 | 0.8 / 0.6 | 2 / 30 / 40 | **yes** | — | `opiateoverdose` ≤ 30 |
| `bvm_oxygen` | respiratory_arrest | `bvm` with `oxygentank` contained | None | 0.6 / 0 | 1 / 0 / 2 | no | — | no oxygen tank inside |
| `bvm_oxygenite` | respiratory_arrest | `bvm` with `oxygenitetank` contained | None | 0.95 / 0 | 1 / 0 / 2 | no | — | no oxygenite tank inside |
| `needle` | pneumothorax, tamponade | `needle` | Linear 20 | 0.7 / 0.3 | 2 / 0 / 0 | no | — | always on the **Torso**; without `pneumothorax` ≥ 5 and without `tamponade` ≥ 5 ("never preventive"); `needlec` > 20 |
| `fracture_bandage` | fractured_extremity | `antibleeding1`, `antibleeding2` | Linear 10 | 0.3 / 0.05 | 2 / 0 / 6 | no | — | already has `bandaged` ≥ 0.1 without `bandageddirty` |
| `gypsum` | fractured_extremity | `gypsum` | Linear 40 | 0.9 / 0.15 | 3 / 0 / 0 | no | — | no clean bandage ("needs a clean bandage"); `plastercast` > 0 |
| `wrench_analgesic` | dislocation | `wrench`, `heavywrench`, `wrenchhardened`, `repairpack` | Linear 30 | 0.9 / 0.5 | 2 / 0 / 0 | no | — | `analgesia` < 0.5 and `afadrenaline` < 0.5 |
| `wrench_cold` | dislocation | same | Linear 60 | 0.9 / 0.5 | 2 / 0 / 0 | no | — | — |
| `head_bandage` | neck_fracture | `antibleeding1`, `antibleeding2` | Linear 10 | 0.8 / 0.05 | 2 / 0 / 6 | no | — | target **Head** |
| `torso_bandage` | rib_fracture | `antibleeding1`, `antibleeding2` | Linear 10 | 0.8 / 0.05 | 2 / 0 / 6 | no | — | target **Torso** |
| `morphine` | severe_pain, dislocation (analgesia unlocks `wrench_analgesic`; applied on the body) | `antidama1` | VanillaXml 50 | 0.7 / 0.2 | 2 / 20 / 60 | **yes** | — | `opiateoverdose` > 20; `analgesia` > 40 |
| `ointment` | burn | `ointment` | Linear 10 | 0.6 / 0 | 2 / 0 / 10 | no | — | — |
| `tweezers` | foreign_body | `tweezers` | Linear 30 | 0.6 / 0.3 | 3 / 0 / 10 | no | **Delayed** | no open wound (`gunshotwound`/`explosiondamage` ≥ 1) |
| `rebandage` | dirty_bandage | `antibleeding1`, `antibleeding2` | Linear 10 | 0.8 / 0.05 | 2 / 0 / 6 | no | — | — (the new bandage removes the dirty one) |
| `remove_tourniquet` | tourniquet_after_repair | `traumashears` | Linear 10 | 0.9 / 0.1 | 2 / 0 / 0 | no | — | `plastercast` > 0 on the limb ("the scissors would remove the cast") |
| `ointment_infection` | infected_wound | `ointment`, `antisepticspray` (with `antiseptic` inside) | Linear 10 | 0.7 / 0 | 2 / 0 / 10 | no | — | — |
| `calyxanide` | husk_infection | `calyxanide` | XML 22 | 0.9 / 0.1 | 2 / 0 / 30 | no | — | — (it only exists with the infection: without it, calyxanide damages organs) |
| `cyanide_antidote`, `sufforin_antidote`, `morbusine_antidote`, `deliriumine_antidote` | the corresponding poison | the base game's antidote | XML 26 / 24 / 20 / 25 | 0.9 / 0 | 2 / 0 / 15 | no | — | — (success and failure reduce equally) |
| `antirad` | radiation_sickness | `antirad` | XML 35 | 0.9 / 0.05 | 2 / 0 / 30 | no | — | — |
| `antibiotics` | sepsis | `antibiotics` (NT's systemic one, 8–12 per medical cabinet) | XML 25 | 0.8 / 0 | 2 / 10 / 60 | yes | — | `afantibiotics` > 10 (the previous dose is still acting and damages kidney and liver) |

**Notes:**
- **Item preference order:** it is the order of the list; on a score tie the tie-break of §4 applies. Bandages exist in several types; each type is an item of the list.
- **After `remove_tourniquet`:** the scissors remove the limb's bandages. The cast is never removed, because the intervention is blocked when there is a cast. If the bleeding returns, `limb_bleeding` reappears and leads to `bandage`/`plastiseal`.
- **Interventions without an item** (`cpr`) reserve nothing.
- **Content required per item** (`RequiredContent`, item → content; validated like the other IDs, and only the affected item is dropped if the content does not exist): `bvm` → `oxygentank` (in `bvm_oxygen`) or `oxygenitetank` (in `bvm_oxygenite`); `antisepticspray` → `antiseptic` (in `ointment_infection`).
- **Reusable item** (`ReusableItem`: not consumed on use): `wrench_analgesic`, `wrench_cold`, `aed`, `defibrillator`, `bvm_oxygen`, `bvm_oxygenite`, `remove_tourniquet`, `tweezers`. In batch collection, the rescuer takes at most one unit of these items.
- **Depend on the profile handler** (`UsesProfileHandler`; disabled when NT is "unresponsive"): all of them, **except** `antibiotic_glue`, `naloxone`, `bvm_oxygen`, `bvm_oxygenite`, `morphine` (XML-only effect) and `cpr` (game mechanics).

## 9. Blood
- **Patient type:** hidden affliction `o_negative` … `ab_positive`, read directly. **Never** call the NT function that assigns a type as a side effect.
- **Pack type:** `antibloodloss2` = O−; the others by the identifier suffix. The ID mapping lives in the profile (`IMedicalProfile.BloodGroupOfItem`/`BloodGroupOfAffliction`); the Core only knows the compatibility rule.
- **Compatible** = every donor antigen (A, B, Rh) exists in the recipient. O− donates to everyone.
- **Unknown type** → **O− only**.
- **Contamination:** the tags `sepsis`, `acid:N` and `alkal:N` (recognized by the profile) mark the item as `Contaminated`, which divides the score by 2; on a tie, the clean pack wins (§4).
- Each transfusion gives an `emptybloodpack` back to the rescuer; the `ReleaseStep` stores it.

## 10. Escalation ("needs surgery")
The notice is issued when there is a finding that only surgery treats (§13.1) or the informational `needs_surgery` (group X: `gangrene` ≥ 15, below amputation), and **this bot will not operate** (it cannot, lacks supplies, or a capable player medic is present). The bot speaks **once every 120 s per patient** and keeps stabilizing (transfusion, for example).

## 11. Known failure risks (summary)

| Situation | Consequence in NT | Handling in NTCS Bot AI Support |
|---|---|---|
| Antibiotic glue fails with bleeding | 50% heart attack | `FailureHarm` 0.9 + risk gate |
| Wrench fails | Fracture +1 | `FailureHarm` 0.5; requirement 30 only with analgesia or adrenaline |
| Cast fails | Item consumed | `FailureHarm` 0.15 |
| Naloxone fails | 50% coma | `FailureHarm` 0.6 (in practice, the XML formula almost never fails) |
| Needle without pneumothorax/tamponade | **Creates** a pneumothorax | "Never preventive" blocker |
| Tourniquet on the head / torso | Strangulation / waste | "Extremity only" blocker |
| Incompatible blood | Transfusion shock ~94 | Compatibility blocker |
| Item on a corpse | Item consumed | Findings zeroed for a dead patient + revalidation in `ApplyStep` |
| Rereading right after medicating | Double dose | Pending exposure + lockout + conservative `Uncertain` |

## 12. Out of the v1 clinical scope
Organ transplant and prosthesis (phase C of surgery), aortic balloon and stent, `stasisbag`, `streptokinase` (heart attack), `liquidoxygenite`, `mannitol`, `autocpr`, `alienblood`/`deusizine`, blood donation, acid burn (`acidburn`, no item that treats it in NT), chronic organ damage, seizure and coma (no item: the cause is treated) and addictions. The reasons and the way in are in the [roadmap](07-roadmap.md).

## 13. Surgery
Package `surgery` ([ADR-0018](adr/0018-surgery-by-bots.md)). Whole-body afflictions (aorta, carotid, internal bleeding, skull, neck and rib fractures, spinal cord, stroke, pneumothorax) are read by their maximum and operated on NT's **indicator limb**: the implants only cure the body's fracture on that limb. "Present" means strength ≥ 1, the minimum that NT's suture and drain cure.

### 13.1 Surgical findings

| ID | Tier | Sites | Threat |
|---|---|---|---|
| `aortic_rupture` | C | Torso | `aorticrupture` present → **0.95** |
| `carotid_cut` | M | Head | `carotidarterialcut` present → **0.95** |
| `internal_bleeding` | C | Torso | `internalbleeding` ≥ 40 → 0.85; ≥ 20 → 0.6 |
| `vascular_repair` | M | extremities | `arterialcut` present with `tourniqueted` ≥ 1 on the limb → 0.6 (without repair, the limb necroses) |
| `stroke_surgical` | D | Head | `stroke` present → 0.6 |
| `skull_fracture` | D | Head | `fracturedskull` present → 0.5 |
| `spinal_injury` | D | Head | `spinalcordinjury` present → 0.4 |
| `necrosis` | O | extremities | `gangrene` ≥ 50 → 0.4 |
| `neck_fracture_surgical` | D | Head | `fracturedneck` present → 0.3 |
| `drainage_needed` | R | Torso | `needlec` > 20 and (`pneumothorax` or `tamponade` present) → 0.3 |
| `rib_fracture_surgical` | O | Torso | `fracturedribs` present → 0.25 |
| `open_incision` | M | limbs | surgical step open with no procedure indicated at the site → **0.85** |

A limb fracture uses the `fractured_extremity` finding (§7): osteosynthesis is the alternative when the cast does not come off.

### 13.2 Procedures
"Open" = scalpel (`surgeryincision` ≥ 1) → clamp (requires incision ≥ 99) → retractors (require clamp ≥ 99). The steps mature on their own (incision +30/s, clamp +20/s, skin retracted +10/s, bone drilled +15/s); sawn bone does not.

| ID | Treats | Site | Sequence | Life-saving | Shock load |
|---|---|---|---|---|---|
| `repair_artery` | `vascular_repair` | limb | open → suture (with skin retracted ≥ 99: repairs and removes the tourniquet) | yes | 20 |
| `repair_carotid` | `carotid_cut` | Head | open → suture | yes | 20 |
| `repair_aorta` | `aortic_rupture` | Torso | open → suture (open route) | yes | 20 |
| `repair_internal_bleeding` | `internal_bleeding` | Torso | open → suture | yes | 20 |
| `repair_stroke` | `stroke_surgical` | Head | open → suture | no | 20 |
| `drain_chest` | `drainage_needed` | Torso | open → drain → suture | no | 26 |
| `spinal_implant` | `spinal_injury` | Head | open → spinal implant → suture | no | 26 |
| `osteosynthesis` | `fractured_extremity`, `skull_fracture`, `neck_fracture_surgical`, `rib_fracture_surgical` | that of the finding | open → drill (until bone drilled ≥ 99) → implants → suture | no | 40 |
| `amputation` | `necrosis` | extremity | open → saw (repeats until bone sawn 100) → suture, which amputates; **irreversible** | no | 40 |
| `close_incision` | `open_incision` | the open one | suture | yes | 0 |

**Steps** (skill = medicine, NT's linear formula; the failure damage enters the risk filter, §3):

| Step | Tool | Requirement | Failure damage | Expected shock |
|---|---|---|---|---|
| `incise` | `advscalpel` (kit) | 30 | 0.3 (bleeding +15, lacerations +10) | — |
| `clamp` | `advhemostat` (kit) | — | 0 | — |
| `retract` | `advretractors` (kit) | 30 | 0.2 (internal damage +10) | 10 s |
| `drill` | `surgicaldrill` (kit) | 45 | 0.3 (burn +12, internal damage +10) | 7 s |
| `saw` | `surgerysaw` (kit; never on the trunk) | 50 | 0.3 (bleeding +15, internal damage +6, lacerations +4) | 10 s |
| `implant` | `osteosynthesisimplants` | 45 | 0.15 | 3 s |
| `spinal_implant` | `spinalimplant` | 45 | 0.15 | 3 s |
| `drain` | `drainage` | — | 0 | 3 s |
| `suture` | `suture` | 30 | 0.2 (internal damage +6) | — |

**Shock load** = 2/s × the sum of the expected seconds: the time the awake patient, without safe anesthesia, spends with the skin retracted or the bone open (NT adds 1.5 to 2 shock per second; above 30 comes respiratory arrest, above 40 cardiac arrest).

### 13.3 When to operate
- What is **life-saving** (and closing an open patient) starts if first aid has no finding of equal or greater threat; on a tie, first aid goes first. The **restorative** only with the patient stable: category below `Immediate` and no first aid in the same band or above. Never with first aid about to act (short wait).
- Site already open and it is not time to proceed (e.g., restorative with the patient unstable), or whoever arrived cannot proceed: **close** (suture), if a medic with a full mandate and has the suture. It never stays open waiting.
- In the middle of surgery, only immediate-threat first aid (≥ 0.8) interrupts it; the patient stays with the surgeon. With a player looking at the patient, the surgeon pauses beside them without losing ownership; with shock above 35, it closes anyway.
- A player patient is only operated on while incapacitated (unconscious).

### 13.4 Anesthesia
NT only allows operating with `analgesia` ≥ 1 or `unconsciousness` ≥ 0.1, and anesthesia ≥ 15 (`safesurgery`) cancels the shock of the steps. Suture and drain do not require this: closing never waits for anesthesia. Before each other step:

| Patient | Does |
|---|---|
| Unconscious, or with anesthesia ≥ 15, and operable | operates |
| Awake, short procedure (load < 25), with analgesia | operates |
| **Site already open** and not ready | morphine, if it resolves it (short, or incapacitated); otherwise **closes** (waiting for propofol would let the shock rise) |
| Anesthesia rising (between 0 and 15) | waits beside, without losing ownership (propofol takes ~47 s) |
| No analgesia, short or unconscious | morphine (`antidama1`) |
| Long and awake | propofol, and waits for anesthesia to reach 15 |
| Long, awake and no propofol | does not open ("we need propofol") |

Traumatic shock > 35 during surgery → closes and ends.

### 13.5 Closing and ending
- Each action is checked on the patient: the plan left the step, or the repeated step advanced. Two actions without effect on the same step → closes.
- Lack of supplies or anesthesia midway → closes. No suture to close, or two sutures without effect → ends; the open site becomes `open_incision` for the next one.
- Closed with the indication still present (e.g., aorta in NT's hard mode, which suture does not cure) → the procedure does not restart on that patient this round. The other endings without completing block it for 120 s.

### 13.6 Interruptions and shared drugs
- **Player looking at the chart:** the pause beside the patient yields to critical traumatic shock and to any immediate threat that first aid treats (e.g., arrest): the surgeon leaves for first aid and returns.
- **Danger in the hull** (fire, water, pressure, suit without air), by the same criterion as the fetch step: the surgeon leaves to secure the patient and resumes based on the patient's state; the lockout remains.
- **Drug just given** (up to 5 s): anesthesia waits for the effect, with no new dose or drug swap.
- **Surgical analgesia** (`DrugGuard`): the same drug as first aid goes through the locks of the intervention that uses it (overdose > 20 and analgesia > 40 for morphine, 60 s window, pending delivery) and is recorded in the same history. Propofol, which first aid does not use, has no shared lock.

## 14. Supply conservation
[ADR-0022](adr/0022-supply-conservation.md). Bots do not spend supplies on what heals on its own, and keep scarce supplies for whoever needs
them. Only the findings below can be held back; every other finding, and every immediate threat, is selected as in §4. Server setting
`ntcsbotai.conserve` (on by default).

### 14.1 Observation rules
A finding is **observed** while its rule holds, instead of treated. Each rule has **entry** checks and looser **stay** checks (hysteresis).
The entry checks must hold for **10 s** in a row (**pending**: the treatment waits, except a choice already in progress); then the finding is
**observing** until a stay check fails. Leaving drops the "nothing actionable" memory, so care resumes at once. A missing reading never passes.

**Common envelope** (every rule): conscious and not recently incapacitated; `bloodpressure` reading present and ≥ 75 (stay ≥ 70); `hypoxemia`
≤ 1 (stay ≤ 2); `immunity` ≥ 90 (stay ≥ 80); no `sepsis`; no `afimmunosuppressant`.

**Infection input of a limb** (NT, per second): `burn/100 + (lacerations + gunshotwound + explosiondamage + foreignbody)/200 + bitewounds/150`.
Immunity clears `I/1000` (0.1 at full immunity).

| Condition | Enter | Leave (stay fails) | Recovery untreated / treated |
|---|---|---|---|
| `burn` (per limb) | burn ≤ 5; infection input ≤ 0.05/s; `infectedwound` ≤ 1; `bandageddirty` ≤ 10 | burn ≥ 8; input ≥ 0.08/s; infection ≥ 2; dirty dressing | `3000·burn/I` / `burn ÷ (I/3000 + 0.12)` (ointment) |
| `foreign_body` (per limb) | foreign body ≤ 10; same infection checks | foreign body ≥ 12; same | `foreignbody/0.05` / 3 s (tweezers) |
| `limb_bleeding` (all limbs together) | total bleeding ≤ 4; extra blood loss until it stops `Σ b²/12` ≤ 1; blood loss ≤ 10; not rising since the previous reading; no liver damage, streptokinase, internal bleeding or arterial cut | total ≥ 6; extra loss ≥ 2; blood loss ≥ 12; rising by > 0.5 | `bleeding/0.1` / 2 s |
| `blood_loss` | blood loss ≤ 25; total bleeding < 1; no internal bleeding or arterial cut; pressure not held by adrenaline, saline or Ringer's | blood loss ≥ 30; bleeding ≥ 2; same | `bloodloss/0.1` / 3 s |
| `severe_pain` | at most one flare (positive reading, merged within 1 s) in the last 10 s (30 s for a real player); `stun` < 2 | a second flare in the window; stun ≥ 2 | none (never optional) |

Never observed: fractures, dislocations, neck and rib fractures, infected wounds, sepsis, radiation, poisoning and every immediate threat:
they worsen untreated (03 §7).

### 14.2 Optional care
Inside the envelope a treatment is still allowed when all of these hold:
- the rescuer is a medic or the acting medic, not limited to life threats, and nobody on the team is waiting for real care (last dispatch);
- the recovery time it saves (untreated − treated, §14.1), ×1.5 for a real player, reaches the price of its item at the current tier.

| Item class | Plenty | Low | Critical |
|---|---|---|---|
| Lifesaving (default: dressings, blood, tourniquet, drugs for arrest, antidotes, antibiotics…) | 15 min | 45 min | never |
| Standard (`ointment`, `ointment_infection`, `morphine`, `gypsum`, `tweezers`) | 5 min | 15 min | never |

A reusable tool (tweezers) costs no stock: its class prices the procedure itself. An item's class is lifesaving if any active intervention
that uses it is lifesaving.

### 14.3 Stock
A census per team at each dispatch (1 Hz) counts the usable units of every catalog item on the team's submarine and the subs docked to it,
including what bots and the dead carry; depleted items and what a living player carries do not count. For a crew of N living humans:
reserve = max(2, ⌈N/2⌉) lifesaving, max(1, ⌈N/4⌉) standard. **Critical** ≤ reserve; **low** ≤ 2 × reserve; **plenty** above. A tier worsens at
once and improves only with one unit beyond the boundary held for 5 s. Before the first census an item has no tier: no optional care, no
scarcity weight.

### 14.4 Dispatch and players
- Held findings call no medic: dispatch recategorizes the patient without them (`Assessor.Categorize`). With only observed findings left, the
  patient is **optional-only** if one of them has an optional treatment that pays off: served after everyone else, by a `Full` helper, and
  only on a team with nobody unserved. An owner applying or operating keeps the patient.
- A real player (controlled by a person, or within 60 s of it) wins a clinical tie: same triage group, threat and time to death.
- When an observation of a real player's bleed, burn, foreign body or blood loss is confirmed, the team's closest available medic tells them
  once (120 s per patient and kind), e.g. "Ana's burn is minor, it should heal on its own."

### 14.5 Examples
- Burn 4 on a healthy bot, ointment plenty: heals in ~2 min untreated, saves ~1.6 min with ointment, below 5 → observed until it heals; at 8,
  or with the infection rising, ointment as usual.
- The same burn on a real player: 1.6 × 1.5 = 2.4 min, still below 5 → observed, and the medic says so.
- Bleeding 3 on one arm, liver intact: stops in ~30 s and costs ~0.8 more blood loss → observed. With liver damage → dressing.
- Blood loss 20 with no bleeding and normal pressure: regenerates in ~3 min → no transfusion. At 30, or bleeding again → transfusion.
- A leg fracture, a dislocation, an infected wound: always treated (they worsen).

