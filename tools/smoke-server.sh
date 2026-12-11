#!/usr/bin/env bash
# Smoke test on the dedicated server, headless: installs NTCS Bot AI Support and the test harness, starts a private
# server, runs a sandbox round with 10 bots and reports bot by bot. Restores the game configuration at the end.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
mods="$(cd "$root/.." && pwd)"
game="$(cd "$mods/.." && pwd)"
harness="$mods/NtcsBotAiSmoke"
work="$root/build/smoke"
log="$work/server.log"

# A running game would overwrite the configuration during the test.
if pgrep -x Barotrauma >/dev/null || pgrep -x DedicatedServer >/dev/null; then
  echo "Error: close Barotrauma and any dedicated server before the smoke test." >&2
  exit 1
fi
if [[ -e "$harness" ]] && ! grep -q 'name="NtcsBotAiSmoke"' "$harness/filelist.xml" 2>/dev/null; then
  echo "Error: $harness exists and is not the smoke harness. Nothing was changed." >&2
  exit 1
fi

"$root/tools/deploy.sh" >/dev/null
dotnet build "$root/tests/NtcsBotAi.Smoke/NtcsBotAi.Smoke.csproj" -c Release --nologo -v quiet >/dev/null

rm -rf "$harness" "$work"
mkdir -p "$harness/bin" "$work"
cp "$root"/tests/NtcsBotAi.Smoke/content/* "$harness/"
cp "$root"/build/Smoke/NtcsBotAiSmoke.{dll,pdb} "$harness/bin/"

cp -p "$game/config_player.xml" "$work/config_player.xml.bak"
cp -p "$game/serversettings.xml" "$work/serversettings.xml.bak"
restore() {
  cp -p "$work/config_player.xml.bak" "$game/config_player.xml"
  cp -p "$work/serversettings.xml.bak" "$game/serversettings.xml"
  rm -rf "$harness"
  if cmp -s "$work/config_player.xml.bak" "$game/config_player.xml" && cmp -s "$work/serversettings.xml.bak" "$game/serversettings.xml"; then
    echo "Game configuration restored."
  else
    echo "ERROR: the game configuration was not restored; the backups are in $work" >&2
  fi
}
trap restore EXIT

# During the test: LuaCs, NT CS, NTCS Bot AI Support (above NT) and the harness are enabled; the server runs sandbox with 10 bots.
python3 -I - "$game/config_player.xml" "$game/serversettings.xml" <<'PY'
import os, re, sys
config, settings = sys.argv[1], sys.argv[2]
installed = os.path.expanduser("~/.local/share/Daedalic Entertainment GmbH/Barotrauma/WorkshopMods/Installed")
nt_path, lua_path = f"{installed}/3744761298/filelist.xml", f"{installed}/2559634234/filelist.xml"
for path in (nt_path, lua_path):
    if not os.path.exists(path): sys.exit(f"Error: {path} does not exist; the smoke test needs Neurotrauma CS and LuaCs installed.")
t = open(config, encoding="utf-8").read()
# Any other copy of the mod (e.g. the Workshop subscription) would load a second plugin next to the build under test.
game_dir = os.path.dirname(config)
def is_other_copy(path):
    if path.replace("\\", "/").endswith("LocalMods/NtcsBotAi/filelist.xml"): return False
    full = path if os.path.isabs(path) else os.path.join(game_dir, path)
    try: return re.search(r'<contentpackage[^>]*\bname="NTCS Bot AI Support"', open(full, encoding="utf-8").read()) is not None
    except OSError: return False
others = [m for m in re.finditer(r'(<!--[^>]*-->\s*)?<package\s+path="([^"]+)"\s*/>\s*', t) if is_other_copy(m.group(2))]
for m in reversed(others):
    print(f"Disabled for the test: {m.group(2)}")
    t = t[:m.start()] + t[m.end():]
def enabled(fragment): return re.search(r'<package\s+path="[^"]*' + re.escape(fragment) + '"', t) is not None
above_nt = [p for p, on in [("LocalMods/NtcsBotAi/filelist.xml", enabled("LocalMods/NtcsBotAi/filelist.xml")),
                            ("LocalMods/NtcsBotAiSmoke/filelist.xml", False),
                            (lua_path, enabled("/2559634234/filelist.xml"))] if not on]
nt = re.search(r'(<!--[^>]*-->\s*)?<package\s+path="[^"]*/3744761298/filelist\.xml"\s*/>', t)
at, paths = (nt.start(), above_nt) if nt else (t.index("</regularpackages>"), above_nt + [nt_path])
open(config, "w", encoding="utf-8").write(t[:at] + "".join(f'<package path="{p}" />\n      ' for p in paths) + t[at:])
s = open(settings, encoding="utf-8").read()
for key, value in {"GameModeIdentifier": "sandbox", "BotCount": "10", "BotSpawnMode": "Normal", "AutoRestart": "False"}.items():
    s, n = re.subn(rf'\b{key}="[^"]*"', f'{key}="{value}"', s)
    if n != 1: sys.exit(f"Error: {key} appears {n} times in serversettings.xml.")
open(settings, "w", encoding="utf-8").write(s)
PY

pw="$(od -An -N8 -tx1 /dev/urandom | tr -d ' \n')"
cd "$game"
timeout 540 ./DedicatedServer -public false -upnp false -name NtcsBotAiSmoke -password "$pw" -port 27115 -queryport 27116 </dev/null >"$log" 2>&1 &
pid=$!
for _ in $(seq 1 520); do
  grep -q 'smoke: end' "$log" && break
  kill -0 "$pid" 2>/dev/null || break
  sleep 1
done
kill "$pid" 2>/dev/null || true
wait "$pid" 2>/dev/null || true

grep -E 'smoke:|\[NtcsBotAi\]' "$log" || true
if ! grep -q 'smoke: end' "$log"; then
  echo "Smoke test incomplete; full log in $log" >&2
  exit 1
fi
# The plugin logs this line only when every game member it uses exists in this game (ADR-0023).
if ! grep -q '\[compat\] built for' "$log"; then
  echo "Smoke test FAILED: the game API check did not pass; full log in $log" >&2
  exit 1
fi
# Exceptions from the degradation test (after the marker) are expected.
if awk '/smoke: expected exceptions/ { exit } /exception caught/ { found = 1 } END { exit !found }' "$log"; then
  echo "Smoke test FAILED: NTCS Bot AI Support caught exceptions; full log in $log" >&2
  exit 1
fi
echo "Smoke test OK; full log in $log"
