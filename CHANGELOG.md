# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-12-08

First public release.

### Added

- First aid and surgery by Barotrauma's bots under Neurotrauma CS 2.0.15, as an official C# plugin for Barotrauma
  1.15.34.1: no LuaCs, no Harmony, separate from Neurotrauma and coupled to it only through content IDs and the public
  treatment API.
- Hemorrhage: tourniquet on arterial cuts, also on a leg blown off below the knee; bandage, plastiseal, suture and
  antibiotic glue on bleeding wounds.
- Circulation: CPR, adrenaline, manual defibrillator and AED, chosen by the expected time to return of circulation (ETR);
  transfusion of compatible blood (O− when the patient's type is unknown); saline or Ringer's solution to hold blood
  pressure, also when no compatible blood is at hand. During cardiac arrest, CPR is interrupted only to reverse the arrest
  or for an immediate massive hemorrhage.
- Airway and breathing: BVM ventilation in respiratory arrest, naloxone for opioid overdose, decompression needle for
  pneumothorax and cardiac tamponade. The empty BVM from the cabinet is prepared with a loose tank before use, never with
  the tank of a diving suit.
- Operational care: bandage and plaster cast on limb fractures, head and torso bandages for neck and rib fractures,
  dislocation reduction (with a painkiller first when the medic lacks the skill for a cold reduction), morphine for severe
  pain, ointment for burns up to 50 and tweezers for foreign bodies once traumatic shock is below 20.
- Maintenance: replacing dirty bandages, removing the tourniquet after the artery is repaired and treating infected wounds;
  a notice when a patient needs surgery that no bot can perform.
- Toxicology: calyxanide for husk infection; antidotes for cyanide, sufforin, morbusine and deliriumine; antirad for
  radiation sickness; Neurotrauma's systemic antibiotics for sepsis.
- Equipment refill: an empty oxygen or oxygenite tank in the BVM, a dead battery in the AED or defibrillator and a spent
  antiseptic in the spray are swapped for one from the submarine before use.
- Surgery when no player medic is fit to operate (ADR-0018), with Neurotrauma's surgical kit and the same routine as the
  health interface buttons:
  - artery repair under tourniquet, carotid, aorta, internal bleeding, stroke and chest drain;
  - fixation of skull, neck, rib and uncast limb fractures, and spinal implant;
  - amputation of a necrotic limb (gangrene 50 or more);
  - anesthesia per procedure: morphine for short ones, propofol for long ones on an awake patient;
  - non-medics operate only with no bot medic and medical skill 60 or more, or with more skill than the best medic;
  - no bot interferes with a surgery in progress, and a patient is never left open: failure, high shock or missing
    supplies close the incision, and a surgeon who takes over but cannot carry on closes it.
- Securing the patient (ADR-0017): an incapacitated crewmate who is drowning, without air, in fire or at lethal pressure
  is carried to a dry, safe hull, even with no other injury. Water on the floor, the head under water, ballast tanks,
  bilges and airlocks count as unsafe; a medic without a diving suit fetches one; the spot is rechecked every 15 seconds.
  For a diving suit without oxygen, the bot swaps the tank, takes the suit off where there is air, or fetches a tank from
  the submarine.
- Full physics for the rescuer while dragging or doing CPR far from the players, where the game uses simplified physics.
- Coordination:
  - one coordinator per round assigns patients by severity and distance, one bot per patient, with item reservations;
  - medic first (ADR-0015): a free medic goes to a seriously injured patient even far away and keeps them, and a trip to a
    cabinet brings back every item the patient needs from it;
  - triage by survival chance (ADR-0016): the severe but recoverable patient comes before the expectant one, who is not
    abandoned;
  - acting medic (ADR-0014): with no bot medic alive and conscious on the team, the bot with the highest medical skill
    takes over;
  - help from non-medics for immediate life threats when no medic is free, and self-care for injured bots;
  - "nothing actionable" applies to the whole team for 30 seconds (except a bot with much more medical skill), so medics
    do not take turns walking up to a patient they cannot help.
- Players stay in charge: a fit player medic gets the surgery; a patient a player is tending, or a surgery a player
  started, is left to them; a delayed-effect drug waits after a player tends the patient, so the two never dose at once;
  a bot on a Wait order is left alone except in a life-threatening emergency it cannot handle
  itself (ADR-0020), and then only for life-saving care.
- Supplies on the body of a dead character count as submarine supplies (ADR-0019); living characters, players or bots,
  are never looted.
- Treatment checked against Neurotrauma's markers: an application without evidence counts as uncertain, never as a
  success, and every choice is revalidated with a fresh reading right before it is applied.
- Fail-safe operation: every entry point is guarded; more than 20 internal errors in 60 seconds put the mod in degraded
  mode for the round; if Neurotrauma stops responding, the interventions that depend on it are disabled until the end of
  the round; the item and affliction IDs are validated against the installed content.
- Settings in the game menu, server-authoritative: `ntcsbotai.enabled`, `ntcsbotai.nonmedic`, `ntcsbotai.selfcare`,
  `ntcsbotai.speech` and `ntcsbotai.debug`.
- Console commands: `ntcsbotai status`, `ntcsbotai why "<bot>"`, `ntcsbotai patient "<name>"`, and with debugging on,
  `ntcsbotai debug throw` and `ntcsbotai debug nt-silent`.
- Bot speech in Portuguese or English, following the game's language, with a cooldown per line: immediate interventions,
  missing items, surgery needed, starting and finished, missing surgical supplies, unreachable patients and the acting
  medic.
- Server-only package in multiplayer (ADR-0010): only the host or dedicated server installs the mod; clients join without
  downloading anything.
- For contributors: documentation (vision and requirements, architecture, clinical model, extension guide, engineering
  standards, testing strategy, roadmap and 21 ADRs), a unit test suite with its own runner, `tools/deploy.sh` and the
  dedicated-server smoke tests in `tools/smoke-server.sh`.
