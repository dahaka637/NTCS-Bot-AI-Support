# Changelog

Notable changes to this project. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the
project uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Supply conservation (ADR-0022): minor injuries that heal on their own (a small burn or foreign body, a clotting bleed,
  mild blood loss with no bleeding, an isolated flare of pain) are watched instead of treated, inside a safe envelope
  derived from Neurotrauma's own rates; life threats are never held back.
- A stock census per team: optional care is given only by a free medic when nobody else needs care and the item is not
  running low; among similar options, the scarce item is saved.
- Real players come first between equally urgent patients, weigh more in optional care, and are told when a minor injury
  is left to heal.
- Setting `ntcsbotai.conserve` (on by default); `ntcsbotai patient` shows what is being watched and why; `ntcsbotai status`
  lists supplies running low.

### Changed

- The smoke script disables any other copy of the mod (such as a Workshop subscription) for the duration of the test.

## [1.0.0] - 2026-12-08

First public release, for Barotrauma 1.15.34.1 and Neurotrauma CS 2.0.15.

### Added

- First aid by bot medics: bleeding control, CPR and defibrillation, ventilation, blood transfusion and fluids, fractures
  and dislocations, pain, burns, poisoning, infection and radiation sickness.
- Surgery by bots when no player medic is fit to operate: artery and organ repairs, fracture fixation, spinal implant and
  amputation of a necrotic limb, with anesthesia, and closing the incision when something goes wrong.
- Coordination: one bot per patient, medics first, triage with several casualties, an acting medic when all bot medics
  are down, help from non-medics and self-care.
- Unconscious patients are carried out of flooded, airless or burning rooms; empty medical equipment is refilled.
- Players stay in charge: bots leave alone patients and surgeries that players are handling, and respect the Wait order.
- Settings in the game menu, the `ntcsbotai` console command, and bot chat messages in English or Portuguese.
- Only the server needs the mod in multiplayer.

[Unreleased]: https://github.com/dahaka637/NTCS-Bot-AI-Support/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/dahaka637/NTCS-Bot-AI-Support/releases/tag/v1.0.0
