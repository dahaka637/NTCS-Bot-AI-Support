# ADR-0023 — Check the game API at load; incompatible means off, with the reason
- **Status:** Accepted (2026-12-11).
- **Context:**
  1. Barotrauma 1.15.38.1 added a parameter to `HumanAIController.IsFriendly`. The 1.1.0 DLL, compiled against 1.15.34.1,
     still loaded, but every target check threw `MissingMethodException`: bots found no patient, the circuit breaker tripped
     every round and recovered at the next one, and players saw a mod that did nothing, with the cause buried in the console.
  2. The source still compiled unchanged against the new game: optional parameters keep the call valid in C#, but the
     compiled call names the old signature. A rebuild fixes it; nothing in the mod can make an old binary call a new signature.
  3. The plugin loader checks only that `GameVersion` is present, not that it matches.
- **Decision:**
  1. At load, before any hook, factory or objective is registered, `LinkCheck` resolves every type and member the plugin
     references from other assemblies (`Module.ResolveType`/`ResolveMember` over the TypeRef and MemberRef tables), as the
     runtime does on the first call.
  2. All resolved: the console logs `[compat] built for Barotrauma X, running on Y: N references resolved`, and the mod runs.
     A different game version alone changes nothing.
  3. Anything unresolved: the console logs each missing member under `[compat]`, and the mod degrades for the session with the
     reason (`ntcsbotai status` shows it): the bots are left as the game and Neurotrauma leave them, never half treated.
  4. Composition sits in its own method, so the runtime compiles it only after the check.
  5. The smoke run fails without the `[compat] built for` line.
- **Alternatives considered:**
  - Compare `GameVersion` with the running game and refuse any other: blocks updates that changed nothing the mod uses.
  - Call fragile game methods by reflection: protects only the calls someone thought of, and loses compile-time checking.
  - Keep relying on the circuit breaker: it degrades for one round and recovers, so the mod flickers instead of stopping.
- **Consequences:**
  - (+) A game update that breaks the mod is reported at once, by name, instead of as bots that stopped treating.
  - (+) An update that does not touch what the mod uses keeps working without a rebuild.
  - (−) Members of generic types instantiated over the plugin's own type parameters cannot be resolved without a context and
    are skipped; game API in that position would only fail at the call, as before.
  - (−) Behaviour changes with the same signature are not detected; the smoke runs remain the check for those.
- **References:** [02 §9](../02-architecture.md#9-resilience-and-errors); `LinkCheck`, `NtcsBotAiPlugin.GameApiMatches`.
