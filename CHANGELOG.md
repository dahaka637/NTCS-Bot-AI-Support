# Changelog

Notable changes to this project. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the
project uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.1.1] - 2026-12-11

### Fixed

- Works again on Barotrauma 1.15.38.1. The 1.1.0 build called a game method whose signature changed in that update, so
  bots no longer found any patient. Rebuilt for Barotrauma 1.15.38.1 and Neurotrauma CS 2.1.0h1.

### Added

- When it loads, the mod checks that the game still has everything it calls. If a future game update changes any of it,
  the mod turns itself off and names what changed, instead of silently doing nothing.

## [1.1.0] - 2026-12-08

### Added

- Bots no longer spend supplies on minor injuries that heal on their own: a small burn or foreign body, a bleed that is
  clotting, mild blood loss, a single flare of pain. They are watched and treated as soon as they get worse. Life threats
  are never held back.
- Bots keep track of the submarine's medical stock and save scarce items for those who need them.
- Real players come first between equally urgent patients, and a medic tells them when an injury is left to heal.
- New setting: Conserve supplies (`ntcsbotai.conserve`, on by default).
- `ntcsbotai status` lists supplies running low; `ntcsbotai patient` shows which injuries are being watched and why.

### Changed

- `tools/smoke-server.sh` disables any other copy of the mod while it runs.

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

[1.1.1]: https://github.com/dahaka637/NTCS-Bot-AI-Support/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/dahaka637/NTCS-Bot-AI-Support/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/dahaka637/NTCS-Bot-AI-Support/releases/tag/v1.0.0
