<p align="center">
  <img width="800" alt="Neurotrauma Bot Support" src="https://github.com/user-attachments/assets/f5ca522a-b1d6-4a08-817f-56607599874d" />
</p>

Makes Barotrauma's bots treat injuries when you play with
[Neurotrauma CS](https://steamcommunity.com/sharedfiles/filedetails/?id=3744761298).

Neurotrauma replaces the game's medical system, and vanilla bots cannot treat its injuries. With this mod, bot medics
stop bleeding, do CPR, defibrillate, transfuse blood, treat fractures and poisonings, and perform surgery.
Other bots help when no medic is available.

It is a C# plugin built on the game's official plugin API. It does not use LuaCs or Harmony and does not modify
Neurotrauma. In multiplayer, only the server needs it.

## Requirements

- Barotrauma 1.15.38.1
- Neurotrauma CS 2.1.0h1, with the LuaCs plugin it depends on

At the start of each round the mod checks every item and affliction it uses against the installed content and disables
what is missing. With a different Neurotrauma version it logs a warning.

## Installation

1. Subscribe to Neurotrauma CS and NTCS Bot AI Support on the Steam Workshop.
2. Enable both, with NTCS Bot AI Support above Neurotrauma CS in the mod list.
3. Approve the plugin when the game asks. It asks again after every update.

To check that it is running, open the console (F3) and type `ntcsbotai status`.

Manual install: download the zip from [Releases](https://github.com/dahaka637/NTCS-Bot-AI-Support/releases) and
extract it into `Barotrauma/LocalMods/`.

### Multiplayer

Only the server needs the mod: the dedicated server, or the player who hosts. Clients join without it, and a client
that has it installed leaves it inactive. Settings and bot chat messages come from the server.

## What the bots do

Treatment:

- Bleeding: tourniquet on arterial cuts; bandages, sutures, plastiseal and antibiotic glue on wounds.
- Cardiac arrest: CPR, adrenaline, defibrillator or AED.
- Breathing: BVM ventilation in respiratory arrest, naloxone for opioid overdose, needle decompression for pneumothorax
  and cardiac tamponade.
- Blood loss: transfusion of compatible blood (O− when the patient's type is unknown), saline or Ringer's solution.
- Fractures: bandage, then plaster cast on limbs; bandages for neck and rib fractures. Dislocations are reduced with a
  wrench.
- Pain, burns and foreign bodies: morphine, ointment, tweezers.
- Poisoning, husk infection, radiation sickness and sepsis: the matching antidote or drug.
- Wound care: replace dirty bandages, remove the tourniquet once the artery is repaired, treat infected wounds.
- Surgery: artery repair, carotid and aorta, internal bleeding, stroke, chest drain, fracture fixation, spinal implant,
  amputation of a necrotic limb.
- Equipment: refill an empty BVM, AED, defibrillator or antiseptic spray.
- Safety: carry an unconscious patient out of a flooded, airless or burning room; replace an empty diving suit tank, or
  take the suit off where there is air.

Coordination:

- Each patient gets one bot, picked by severity and distance. Two bots never go for the same item.
- Medics treat first, anywhere on the submarine. Other bots only handle life threats, and only when no medic is free.
- If no bot medic is alive and conscious, the bot with the highest medical skill takes over and says so in chat.
- Injured bots treat themselves when no medic is available.
- With several casualties, the medic treats first the patients who can still be saved. The others are not abandoned.
- CPR is only interrupted to defibrillate, give adrenaline or stop massive bleeding.
- Every treatment is checked against the patient's state. A dose that cannot be confirmed is not repeated right away.
- Bots can use a dead crewmate's supplies. They never take items from the living.

Supplies:

- Minor injuries that heal on their own are watched instead of treated: a small burn or foreign body, a bleed that is
  clotting, mild blood loss with no bleeding, an isolated flare of pain. The moment one gets worse, or the patient is not
  well enough to handle it (low pressure, low immunity, infection), it is treated as usual. Life threats are never held back.
- Bots count the submarine's stock. Optional care for a minor injury is given only by a free medic, when nobody else needs
  care and the item is not running low; among similar options, the scarce item is saved.

Players:

- If a player medic on the team is fit to operate, bots don't operate: they stabilize the patient and say surgery is
  needed.
- Bots leave a patient to a player who had the patient's health interface open or was dragging them in the last
  10 seconds, unless a bot was already treating them. A surgery a player started is left alone until 60 seconds after
  the player's last action.
- A bot on a Wait order is left alone, unless it is down with a life threat and no player is treating it.
- Between patients equally urgent, a real player comes first. A player's minor injury is worth more when deciding on
  optional care, and a medic tells the player when it is left to heal on its own.

Surgery:

- The submarine needs a surgical kit.
- The bot medic operates. A non-medic operates only if no bot medic is alive and conscious and its medical skill is at
  least 60, or if its skill is higher than the best medic's.
- The surgeon gives morphine or propofol when the procedure needs anesthesia. Players are only operated on while
  unconscious.
- After two attempts without effect on the same step, traumatic shock above 35, or missing supplies or anesthesia, the
  surgeon tries to close the incision. If the surgeon goes down, another bot resumes or closes.

Bots announce important actions and problems in chat, in Portuguese when the game is in Portuguese and in English
otherwise.

## Settings

In the game's settings menu, under mods. In multiplayer the server's values apply, and changing them requires the
ManageSettings permission.

| Setting | Default | Effect |
|---|---|---|
| Enabled (`ntcsbotai.enabled`) | on | Off: bots stop treating immediately. |
| Non-medic help (`ntcsbotai.nonmedic`) | on | Non-medics treat life threats when no medic is available, and one takes over when all bot medics are down. |
| Self-care (`ntcsbotai.selfcare`) | on | Injured bots treat themselves when no medic is available. |
| Conserve supplies (`ntcsbotai.conserve`) | on | Minor injuries that heal on their own are watched instead of treated, and scarce supplies are kept for those who need them. |
| Speech (`ntcsbotai.speech`) | on | Bots announce their actions in chat. |
| Debug commands (`ntcsbotai.debug`) | off | Enables the `ntcsbotai debug` commands. |

## Console commands

Commands run where the mod runs; in multiplayer, on the server.

| Command | Shows |
|---|---|
| `ntcsbotai status` | Mod state, settings, Neurotrauma version and checks, disabled treatments, assignments |
| `ntcsbotai why "<bot>"` | What the bot is doing and its last 10 decisions |
| `ntcsbotai patient "<name>"` | Triage, threats, findings, last treatment choice, surgery in progress, recent doses |
| `ntcsbotai debug throw` | Raises test errors to trigger degraded mode |
| `ntcsbotai debug nt-silent` | Simulates Neurotrauma not responding |

## Known limitations

- Bots read the patient's real condition. They don't use the health scanner.
- A drug a player just gave doesn't show until it takes effect, so bots hold morphine, naloxone, adrenaline and
  antibiotics for a while after a player treats the patient.
- No organ transplants or prostheses.
- The aortic balloon, stent and chest drain are rare on submarines. Bots repair the aorta by open surgery and use the
  needle on a pneumothorax when there is no drain.
- A surgery that is completed without curing the condition (for example the aorta in Neurotrauma's hard mode, which a
  suture does not cure) is not repeated on that patient in the same round.
- Propofol is rare. A long surgery on a conscious patient waits until the patient passes out or propofol is found.
- Outside the submarine, only a medic or a bot under orders treats patients, and only in a diving suit.
- In multiplayer, a bot may use a dead player's medical items before the player respawns.
- No new orders in the command menu: they would require every player to install the mod.
- No support for the vanilla medical system.
- A game update can change something the mod calls. The mod checks this when it loads: if anything is missing, it turns
  itself off and `ntcsbotai status` says what changed. A new build of the mod is needed then.
- If Neurotrauma stops responding, the treatments that depend on it are disabled for the rest of the round. More than 20
  internal errors in 60 seconds disable the mod for the round.

## Building

Requires the .NET SDK 8 or later and Barotrauma 1.15.38.1.

The projects reference the game's DLLs through `GameDir` in `src/NtcsBotAi.Plugin.props`, which assumes the repository
is inside `Barotrauma/LocalMods/`. Otherwise pass `-p:GameDir=/path/to/Barotrauma`. Don't name the repository folder
`NtcsBotAi`: the deploy script installs the mod under that name.

```bash
dotnet build src/NtcsBotAi.Client/NtcsBotAi.Client.csproj -c Release   # singleplayer
dotnet build src/NtcsBotAi.Server/NtcsBotAi.Server.csproj -c Release   # server and hosted games
dotnet run --project tests/NtcsBotAi.Tests -c Release                   # unit tests, no game needed
```

One test checks the profile's IDs against the installed content. It is skipped unless `NTCS_CONTENT_DIR` (the
installed Neurotrauma CS folder) and `BAROTRAUMA_CONTENT_DIR` (the game's `Content` folder) are set.

`tools/deploy.sh` builds both DLLs, installs the mod into a `NtcsBotAi/` folder next to the repository and writes the
release zip to `build/release/`. `tools/smoke-server.sh` runs scenarios on a local dedicated server (Linux only); see
[Testing strategy](docs/06-testing-strategy.md#6-dedicated-server-smoke-runs). Run both with the game closed.

```
src/NtcsBotAi.Core/                 rules, no game types
src/NtcsBotAi.Profiles.Neurotrauma/ Neurotrauma IDs and treatment protocols
src/NtcsBotAi.Plugin/               game integration, compiled into both DLLs
src/NtcsBotAi.Client/  .Server/     the two builds
tests/NtcsBotAi.Tests/              unit tests
tests/NtcsBotAi.Smoke/              dedicated-server scenarios
content/                            filelist.xml, plugin.xml
tools/                              deploy and smoke scripts
```

## Documentation

- [Vision and requirements](docs/01-vision-and-requirements.md)
- [Architecture](docs/02-architecture.md)
- [Clinical model](docs/03-clinical-model.md)
- [Extension guide](docs/04-extension-guide.md)
- [Engineering standards](docs/05-engineering-standards.md)
- [Testing strategy](docs/06-testing-strategy.md)
- [Roadmap](docs/07-roadmap.md)
- [Architecture decision records](docs/adr/README.md)

## License

[MIT](LICENSE). Contains no code or content from Neurotrauma. Not affiliated with the Neurotrauma team.
