# NTCS Bot AI Support

**Competent first aid, and surgery, from Barotrauma's bots when you play with Neurotrauma CS.**

Neurotrauma CS replaces Barotrauma's medicine with detailed physiology: arterial bleeding, blood loss, cardiac arrest,
fibrillation, pneumothorax, fractures, drug doses. The base game's bot AI cannot see any of it, and Neurotrauma blocks it
anyway, so on a bot crew every serious wound ends in death. NTCS Bot AI Support gives the bots a medical brain: medics stop
arterial bleeding, ventilate, run CPR and defibrillate, transfuse compatible blood, set fractures, treat poisonings and
operate, while the rest of the crew helps in emergencies. The goal is to keep the patient **alive, then operational**.
It is an official Barotrauma C# plugin, with no LuaCs and no Harmony, separate from Neurotrauma and linked to it only by
content IDs and the public treatment API. In multiplayer, only the server needs it.

## Features

### What the bots treat

| Area | Interventions |
|---|---|
| Hemorrhage | Tourniquet on arterial cuts; bandage, plastiseal, suture and antibiotic glue on bleeding wounds |
| Circulation | CPR, adrenaline, manual defibrillator and AED, chosen by the expected time to restore circulation; transfusion of compatible blood (O− when the patient's type is unknown); saline or Ringer's solution to hold blood pressure |
| Airway and breathing | BVM ventilation in respiratory arrest (oxygen or oxygenite tank); naloxone for opioid overdose; decompression needle for pneumothorax and cardiac tamponade |
| Operational | Bandage, then plaster cast, on limb fractures; head and torso bandages for neck and rib fractures; dislocation reduction with a wrench (a painkiller first when the medic lacks the skill for a cold reduction); morphine for severe pain; ointment for burns; tweezers for foreign bodies |
| Maintenance | Replace dirty bandages, remove the tourniquet once the artery is repaired, treat infected wounds |
| Toxicology | Calyxanide for husk infection; antidotes for cyanide, sufforin, morbusine and deliriumine; antirad for radiation sickness; systemic antibiotics for sepsis |
| Surgery | Artery repair under tourniquet, carotid, aorta, internal bleeding, stroke, chest drain, fracture fixation (skull, neck, ribs, limbs), spinal implant, amputation of a necrotic limb |
| Equipment | Refill the BVM (oxygen or oxygenite tank), the AED and the defibrillator (battery) and the antiseptic spray when they are empty or spent; the spent one goes into the medic's inventory |
| Safety | Carry an incapacitated patient out of a hull that is flooded, airless, burning or at lethal pressure (ballast tanks, bilges and airlocks count as unsafe) into a dry one; for a diving suit without oxygen, swap the tank, take the suit off where there is air, or fetch a tank from the submarine |

### Teamwork

- **One rescuer per patient.** A per-round coordinator assigns patients by severity and distance. Each patient gets one bot,
  and items are reserved so that two bots never go for the same one.
- **Medic first.** A free medic goes to a seriously injured patient even across the submarine, and stays with them. Other
  bots help someone else only when no medic is free, and only with life threats (tourniquet, bandage on heavy bleeding).
- **Acting medic.** When no bot medic on the team is alive and conscious, the bot with the highest medical skill takes over
  as acting medic and says so in chat.
- **Self-care.** Injured bots with no medic available treat themselves.
- **Triage.** With several casualties, the medic treats the severe but recoverable patient first. A patient who would die
  before the cause can be reversed (expectant) comes next, and is not abandoned: a bot left over, even a non-medic, can take
  them meanwhile.
- **Continuous CPR.** During cardiac arrest, compressions stop only to reverse the arrest (shock, adrenaline) or for an
  immediate massive hemorrhage.
- **One trip, several items.** A bot that takes an item from a cabinet brings along the other items the patient needs now.
- **Checked, not assumed.** Every application is confirmed by its effect in Neurotrauma. Without evidence the attempt counts
  as uncertain, never as a success, which prevents double doses.
- **Items from corpses.** A dead crewmate's supplies count as submarine supplies, so in an emergency the fallen surgeon's kit
  can still save a life. Living characters, players or bots, even unconscious, are never looted.

### Surgery

- Bots operate only when the team has no player medic fit to operate (alive, conscious and not badly hurt). Otherwise
  they stabilize the patient and announce that surgery is needed.
- The bot medic operates with Neurotrauma's surgical kit, through the same routine as the health interface buttons. A
  non-medic operates only when no bot medic is alive and conscious and its medical skill is 60 or more, or when it has more
  medical skill than the best medic.
- Anesthesia fits the procedure: morphine for short ones, propofol for long ones on an awake patient. Player patients are
  operated on only while unconscious.
- No bot interferes with a surgery in progress, whether a bot's or a player's.
- A patient is never left open: two failures on the same step, high shock, or missing supplies or anesthesia make the
  surgeon close the incision, and if the surgeon goes down, the next one resumes or closes.
- The submarine needs a surgical kit.

### Players stay in charge

- **Player medics come first.** Surgery belongs to a fit player medic. A patient that a player has been tending in the last
  10 seconds is left to them, unless a bot was already working on it, and a surgery a player started is not touched until
  60 seconds after their last action. A bot surgeon pauses while a player looks at its patient and hands over if the player
  carries on with the operation.
- **Wait order.** A bot you order to Wait is left alone by the other bots, and treats itself only for life threats. If it is
  incapacitated with an immediate threat and no player is tending it, the others step in with life-saving care only, never
  surgery.
- **Player items are never taken** while the player is alive.

### Bot speech

Bots announce in chat what matters: an intervention on a patient in immediate danger, a missing item, a patient who needs
surgery, a surgery starting and finishing, missing surgical supplies, an unreachable patient and an acting medic taking
over. Each line has a cooldown of 15 to 120 seconds. Bots speak Portuguese when the game runs in Portuguese and English
otherwise; in multiplayer, the server's language applies.

## Requirements

- **Barotrauma 1.15.34.1**, the version the plugin is built against.
- **Neurotrauma CS 2.0.15** (Steam Workshop id `3744761298`) and its own dependency, the LuaCs plugin (`2559634234`).
  NTCS Bot AI Support itself uses neither LuaCs nor Harmony.
- **Load order:** NTCS Bot AI Support **above** Neurotrauma CS in the mod list. The game does not load the mod without
  Neurotrauma CS enabled.

At the start of each round the mod checks every item and affliction ID it uses against the installed content and disables
only what is missing; with another Neurotrauma version, it also logs a warning that the version is untested.

## Installation

1. Subscribe to **Neurotrauma CS** on the Steam Workshop, together with the LuaCs plugin it requires.
2. Subscribe to **NTCS Bot AI Support** on the Steam Workshop. To install by hand instead, extract the release zip
   (`NTCS-Bot-AI-Support-<version>.zip`) into `Barotrauma/LocalMods/`; it contains the `NtcsBotAi` folder.
3. Enable it in the mod list and place it **above** Neurotrauma CS.
4. At startup the game asks you to approve the plugin, because it is not signed. Every new version asks again: the game
   ties the approval to the DLL's hash.

To check that it is running, open the console (F3) and type `ntcsbotai status`.

### Multiplayer

- **Only the server needs the mod:** the dedicated server, or the player who hosts from the menu (a game hosted from the
  menu runs the server build as a child process). See [ADR-0010](docs/adr/0010-server-only-package.md).
- The package is marked as not synchronized and adds no synchronized content, so clients join without downloading
  anything.
- Settings are server-authoritative. Speech is produced on the server, in the server's language.
- A client that also has the mod installed keeps it inactive, and `ntcsbotai status` on that client says so.

Verification status:

| Mode | Status |
|---|---|
| Dedicated server | Verified by the automated smoke tests: bleeding, tourniquet, cardiac arrest, dragging, non-medics, settings, liveness and degraded mode |
| Singleplayer | Manual run pending |
| Hosted from the menu | Manual run pending |
| Client without the mod joining a server that has it | Manual run pending (the package is not synchronized; the client should join without downloading anything) |
| Client with the mod on a server | Manual run pending (it must not act locally: speech and debug commands stay with the server) |
| Singleplayer → multiplayer → singleplayer | Manual run pending |

Each manual run covers the tourniquet, resuscitation and fracture scenarios of the
[testing strategy](docs/06-testing-strategy.md#4-in-game-scenario-catalog).

## Settings

In the game's settings menu, in the mods section. In multiplayer the server's values apply, and only clients with the
*ManageSettings* permission can change them.

| Setting | Label in the menu | Default | Effect |
|---|---|---|---|
| `ntcsbotai.enabled` | NTCS Bot AI Support: enabled | on | Bots give first aid with NTCS Bot AI Support. When turned off, they drop their treatments immediately. |
| `ntcsbotai.nonmedic` | NTCS Bot AI Support: non-medic help | on | With no medic available, other bots treat immediate life threats (for example, a tourniquet on an arterial cut). With no conscious bot medic on the team, the bot with the highest medical skill steps in as acting medic. |
| `ntcsbotai.selfcare` | NTCS Bot AI Support: self-care | on | Injured bots with no medic available treat themselves. |
| `ntcsbotai.speech` | NTCS Bot AI Support: speech | on | Bots announce what they are doing in chat (see [Bot speech](#bot-speech)). |
| `ntcsbotai.debug` | NTCS Bot AI Support: debug commands | off | Enables the `ntcsbotai debug` console subcommands. |

## Console commands

Open the console with F3. The commands work where the mod runs: in multiplayer, that is the server.

- `ntcsbotai status`: whether the mod is active or degraded, the settings, the Neurotrauma probe, whether surgery is
  available, the Neurotrauma version, the intervention catalog (and anything disabled), ownership and assignments, the
  acting medic and the average coordinator tick.
- `ntcsbotai why "<bot>"`: what a bot is doing and why: its mandate, its open treatment session (current step) and its
  last 10 decisions.
- `ntcsbotai patient "<name>"`: triage category, highest threat and prognosis; readings per body part; findings; the last
  treatment choice with the rejected options; surgery in progress (next step) and refused surgeries; recent dose attempts.
- With `ntcsbotai.debug` on: `ntcsbotai debug throw` raises 25 test exceptions to trip degraded mode, and
  `ntcsbotai debug nt-silent` toggles ignoring Neurotrauma's evidence, to simulate a Neurotrauma that stopped responding.

## How it works

NTCS Bot AI Support plugs into the game only through the official plugin API. It registers the factory of the objective
behind the `rescue` order (a subclass of `AIObjectiveRescueAll`), so every bot gets the medical behavior without patches.
A per-round coordinator reads every character's afflictions, turns them into findings with a threat from 0 to 1 and a
MARCH tier, and dispatches one rescuer per patient. Each rescuer runs a treatment session made of steps: approach, secure,
acquire, position, apply, verify, CPR, release. The treatment selector first applies hard filters (contraindications, dose
lockouts, skill-based risk, failure backoff), then lets only the highest threat band compete, scoring threat × benefit ×
chance of success ÷ time with a MARCH tier weight; in cardiac arrest, the options compete on the expected time to return
of circulation (ETR).
Everything specific to Neurotrauma lives in a profile (IDs and protocol packs), apart from a pure core that has no game
types and is tested outside the game.

Principles, one line each:

1. **Shared facts, local execution:** one coordinator per round; each bot executes with authority over its own treatment.
2. **Pure core:** clinical and coordination rules without game types, tested outside the game.
3. **Integration without patching:** public API and inheritance only.
4. **Knowledge isolated per profile:** everything that belongs to Neurotrauma lives in its profile.
5. **Safe, explicit failure:** nothing escapes into the game; uncertainty never becomes success.
6. **Observable:** every decision can be explained (`ntcsbotai why`).
7. **Open for extension:** protocol packs, medical profiles and execution steps are pluggable.

### Documentation

| Document | What it covers | Read it when |
|---|---|---|
| [docs/01-vision-and-requirements.md](docs/01-vision-and-requirements.md) | What and why: goals, scope, `FR`/`NFR` requirements, glossary | First of all |
| [docs/02-architecture.md](docs/02-architecture.md) | How: modules, dependencies, components, flows, **contracts**, **invariants**, extension points | Before writing or reviewing code |
| [docs/03-clinical-model.md](docs/03-clinical-model.md) | Single source of the clinical values: formulas, selection algorithm, ETR, evidence, catalog | When touching any clinical rule |
| [docs/04-extension-guide.md](docs/04-extension-guide.md) | Recipes: new intervention, new pack, new Neurotrauma version, new medical profile, new step… | When extending the project |
| [docs/05-engineering-standards.md](docs/05-engineering-standards.md) | Inviolable rules, code, errors, state, tests, review, definition of done | Always; it is the review checklist |
| [docs/06-testing-strategy.md](docs/06-testing-strategy.md) | Test levels, suite organization, **in-game scenarios** (`CEN-xx`) | When testing or validating a change |
| [docs/07-roadmap.md](docs/07-roadmap.md) | Improvements and expansions (surgery, diagnosis, profiles) | When planning the next step |
| [docs/adr/](docs/adr/README.md) | 20 architecture decisions with context and alternatives | To understand **why** something is the way it is |

**Precedence when documents disagree:** 01 → 02/03 → ADRs.

## Known limitations

- **Simplified physics:** the game switches it on for bots far from every player, and it allows neither dragging nor CPR.
  The mod gives full physics only to the rescuer, while dragging or doing CPR, and restores it afterwards.
- **Player doses still being absorbed cannot be seen** in the patient's state. To avoid a double dose, a bot holds a
  delayed-effect drug (morphine, naloxone, adrenaline, antibiotics) while a player is tending the patient and until the
  drug's delivery time has passed since the player's last touch.
- **Surgery:** no organ transplant or prosthesis yet. The aortic balloon and stent and the chest drain hardly ever appear
  on submarines: the aorta is repaired by open surgery, and without a drain a pneumothorax stays on the needle. With
  Neurotrauma's hard aorta mode, suturing does not cure it: the bot tries once and does not repeat it that round.
  Propofol is rare, so a long procedure on an awake patient waits until the patient passes out or propofol turns up.
- **Outside the submarine,** a patient is treated only by a medic, or by a bot under orders, wearing a diving suit.
- **Wait order:** the other bots leave the bot alone except in the emergency described above, and the bot treats itself
  only for life threats.
- **Corpses:** in multiplayer, a bot may use a dead player's medical equipment before the player comes back for it.
- **Failure handling:** if Neurotrauma stops responding (3 patients in a row with no confirmed effect), the mod disables
  the interventions that depend on it until the end of the round. More than 20 internal errors in 60 seconds turn the mod
  off for the round (degraded mode), without affecting the game.
- **No new orders in the command menu** (such as "treat this crewmate"): they would need synchronized content, which would
  force every player to install the mod.
- **No diagnosis:** bots read the real medical state instead of examining the patient with a scanner.
- **Neurotrauma CS only:** there is no profile for the base game's medicine.

Planned improvements (personal medic kit, more items, carrying stabilized patients to the infirmary, transplants,
diagnosis, a base-game profile) are listed in the [roadmap](docs/07-roadmap.md).

## Building from source

You need the **.NET SDK 8** or later (the projects target `net8.0`) and Barotrauma 1.15.34.1 installed. The plugin
projects reference the game's DLLs (`Barotrauma.dll` or `DedicatedServer.dll`, plus `BarotraumaCore.dll` and
`XNATypes.dll`) through the `GameDir` property in `src/NtcsBotAi.Plugin.props`, which assumes the repository sits inside
the game's `LocalMods/` folder (`Barotrauma/LocalMods/<repository>/`; the game ignores it because it has no
`filelist.xml` at its root). Otherwise, pass `-p:GameDir=/path/to/Barotrauma`. Name the repository folder anything but
`NtcsBotAi`, which `tools/deploy.sh` uses for the built mod.

```bash
# Singleplayer build: build/Client/NtcsBotAi.dll
dotnet build src/NtcsBotAi.Client/NtcsBotAi.Client.csproj -c Release
# Multiplayer build (dedicated server and menu host): build/Server/NtcsBotAi.dll
dotnet build src/NtcsBotAi.Server/NtcsBotAi.Server.csproj -c Release
# Repository outside LocalMods/
dotnet build src/NtcsBotAi.Server/NtcsBotAi.Server.csproj -c Release -p:GameDir=/path/to/Barotrauma
```

Warnings are treated as errors.

### Unit tests

The suite has its own runner, with no NuGet packages, and runs outside the game, without the game DLLs. Only one test
needs installed content: it checks every ID of the profile against the installed Neurotrauma and game content, which
it locates through two environment variables, and it is reported as `SKIPPED` without them.

```bash
NTCS_CONTENT_DIR="$HOME/.local/share/Daedalic Entertainment GmbH/Barotrauma/WorkshopMods/Installed/3744761298" \
BAROTRAUMA_CONTENT_DIR=/path/to/Barotrauma/Content \
dotnet run --project tests/NtcsBotAi.Tests -c Release
```

`NTCS_CONTENT_DIR` is the installed Neurotrauma CS (on Windows, under
`%LOCALAPPDATA%\Daedalic Entertainment GmbH\Barotrauma\WorkshopMods\Installed\`). The run passes when the last line reads
`N tests, 0 failures, 0 skipped` and the exit code is 0. To run a subset, add a filter, a case-insensitive substring of
`Class.Method`: `dotnet run --project tests/NtcsBotAi.Tests -c Release -- Selector`.

### Deploying

`tools/deploy.sh` builds both assemblies, checks that neither references Harmony, MoonSharp or LuaCs, installs the mod
into `LocalMods/NtcsBotAi/` next to the repository and packs `build/release/NTCS-Bot-AI-Support-<version>.zip`. It refuses
to replace a `LocalMods/NtcsBotAi/` folder that is not this mod, and needs `zip`. Run it with the game closed: the game only
reads the mod at startup, and each new build has to be approved again.

### Smoke tests

`tools/smoke-server.sh` deploys the mod, installs a test harness plugin in `LocalMods/NtcsBotAiSmoke/`, starts a private
dedicated server without a user interface and runs a sandbox round with 10 bots. While it runs it edits
`config_player.xml` (enables LuaCs, Neurotrauma CS, the mod and the harness) and `serversettings.xml`; on exit it restores
both and removes the harness. It is written for Linux (bash, python3, Workshop mods under `~/.local/share`), needs
Neurotrauma CS and LuaCs installed from the Workshop and refuses to start while the game or a dedicated server is running.
It prints the `smoke:` and `[NtcsBotAi]` lines, keeps the full log in `build/smoke/server.log`, and fails if the round does
not finish or the mod caught an unexpected exception.

Without a mode, the run covers bleeding, a patient who dies during the approach, cardiac arrest, dragging an unconscious
patient out of an airless hull, a non-medic applying a tourniquet with every medic dead, nobody acting with non-medic help
and self-care off, the acting medic taking a diving suit without oxygen off an unconscious patient, the mod switched off,
Neurotrauma not responding and degraded mode. Other scenarios run with `NTCSBOTAI_SMOKE=<mode> tools/smoke-server.sh`:

| Mode | Scenario |
|---|---|
| `arrest` | A patient on a Wait order goes into cardiac and respiratory arrest with blood loss: the patient is treated despite the order, and no ventilation or transfusion interrupts CPR |
| `mass-casualty` | One medic and four unconscious casualties in different hulls: cardiac arrest, arterial cut, respiratory arrest with the cabinet's empty BVM, drowning |
| `refill` | An AED with a dead battery and a BVM with an empty tank: both are refilled and used |
| `leg` | Arterial cuts on both legs, one blown off below the knee: the tourniquet is confirmed on both |
| `surgery` | Skull fracture, internal bleeding and an arterial cut under tourniquet: everything cured and closed |
| `surgery-fetch` | A skull fracture with the sutures left in the room farthest from the patient: the surgeon fetches them and comes back |
| `gangrene` | A necrotic leg (gangrene 60): amputated and closed |
| `wait-order` | A bleeding crewmate on a Wait order: no other bot is assigned for 40 seconds |
| `surgeon-down` | The surgeon dies after the incision: another one resumes or closes |
| `loot` | Like `surgeon-down`, but the only surgical supplies are on the dead surgeon's body |
| `triage` | Three casualties (minor, severe but recoverable, near death) and one medic: order of care and outcome |
| `triage-no-medic` | The same with no medic: the acting medic steps in |
| `grenade` | A frag grenade hits a lone crewmate far from the medic: full timeline of the care |
| `ballast` | Cardiac arrest inside a half-flooded ballast tank with no suits handed out: the medic fetches gear and drags the patient to a dry hull |

### Repository layout

```
<repository>/                       (ignored by the game: no filelist.xml at the root)
  README.md  CHANGELOG.md  LICENSE
  Directory.Build.props             (shared: C# 12, nullable, warnings as errors)
  src/
    NtcsBotAi.Core/                 pure domain (no game types)
    NtcsBotAi.Profiles.Neurotrauma/ Neurotrauma profile (IDs + protocol packs)
    NtcsBotAi.Plugin/               game adapter (source folder compiled into both builds)
    NtcsBotAi.Client/  NtcsBotAi.Server/   builds: one DLL per side
  tests/
    NtcsBotAi.Tests/                own runner + suite
    NtcsBotAi.Smoke/                dedicated-server smoke harness
  content/                          filelist.xml, plugin.xml
  tools/                            deploy.sh, smoke-server.sh
  docs/                             documentation (above)
```

## License

[MIT](LICENSE). NTCS Bot AI Support contains no code or content from Neurotrauma.

## Credits

Neurotrauma CS is the work of its own authors. NTCS Bot AI Support is an independent addon, not affiliated with or
endorsed by the Neurotrauma team.
