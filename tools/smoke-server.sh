#!/usr/bin/env bash
# Smoke no servidor dedicado, sem interface: instala o NtcsBotAi e o harness de teste, sobe um servidor privado,
# inicia uma rodada sandbox com 10 bots e relata a injeção bot a bot. Restaura a configuração do jogo no fim.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
mods="$(cd "$root/.." && pwd)"
game="$(cd "$mods/.." && pwd)"
harness="$mods/NtcsBotAiSmoke"
work="$root/build/smoke"
log="$work/server.log"

# O jogo aberto regravaria a configuração durante o teste.
if pgrep -x Barotrauma >/dev/null || pgrep -x DedicatedServer >/dev/null; then
  echo "Erro: feche o Barotrauma e qualquer servidor dedicado antes do smoke." >&2
  exit 1
fi
if [[ -e "$harness" ]] && ! grep -q 'name="NtcsBotAiSmoke"' "$harness/filelist.xml" 2>/dev/null; then
  echo "Erro: $harness existe e não é o harness de smoke. Nada foi alterado." >&2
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
    echo "Configuração do jogo restaurada."
  else
    echo "ERRO: a configuração do jogo não foi restaurada; os backups estão em $work" >&2
  fi
}
trap restore EXIT

# Durante o teste: LuaCs, NT CS, NtcsBotAi (acima do NT) e harness habilitados; o servidor vira sandbox com 10 bots.
python3 -I - "$game/config_player.xml" "$game/serversettings.xml" <<'PY'
import os, re, sys
config, settings = sys.argv[1], sys.argv[2]
installed = os.path.expanduser("~/.local/share/Daedalic Entertainment GmbH/Barotrauma/WorkshopMods/Installed")
nt_path, lua_path = f"{installed}/3744761298/filelist.xml", f"{installed}/2559634234/filelist.xml"
for path in (nt_path, lua_path):
    if not os.path.exists(path): sys.exit(f"Erro: {path} não existe; o smoke precisa do Neurotrauma CS e do LuaCs instalados.")
t = open(config, encoding="utf-8").read()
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
    if n != 1: sys.exit(f"Erro: {key} aparece {n} vezes no serversettings.xml.")
open(settings, "w", encoding="utf-8").write(s)
PY

pw="$(od -An -N8 -tx1 /dev/urandom | tr -d ' \n')"
cd "$game"
timeout 540 ./DedicatedServer -public false -upnp false -name NtcsBotAiSmoke -password "$pw" -port 27115 -queryport 27116 </dev/null >"$log" 2>&1 &
pid=$!
for _ in $(seq 1 520); do
  grep -q 'smoke: fim' "$log" && break
  kill -0 "$pid" 2>/dev/null || break
  sleep 1
done
kill "$pid" 2>/dev/null || true
wait "$pid" 2>/dev/null || true

grep -E 'smoke:|\[NtcsBotAi\]' "$log" || true
if ! grep -q 'smoke: fim' "$log"; then
  echo "Smoke incompleto; log completo em $log" >&2
  exit 1
fi
# As exceções do teste de degradação (depois do marcador) são esperadas.
if awk '/smoke: exceções esperadas/ { exit } /exceção capturada/ { found = 1 } END { exit !found }' "$log"; then
  echo "Smoke FALHOU: o NtcsBotAi capturou exceções; log completo em $log" >&2
  exit 1
fi
echo "Smoke OK; log completo em $log"
