#!/usr/bin/env bash
# Compila as builds Client e Server e instala o mod em LocalMods/NtcsBotAi.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dest="$(cd "$root/.." && pwd)/NtcsBotAi"

# Só substitui uma pasta que seja do NtcsBotAi: o filelist.xml marca o pacote.
if [[ -e "$dest" ]] && ! grep -q 'name="NtcsBotAi"' "$dest/filelist.xml" 2>/dev/null; then
  echo "Erro: $dest existe e não é o NtcsBotAi (falta filelist.xml com name=\"NtcsBotAi\"). Nada foi alterado." >&2
  exit 1
fi

for side in Client Server; do
  dotnet build "$root/src/NtcsBotAi.$side/NtcsBotAi.$side.csproj" -c Release --nologo -v quiet
done

# Regra 4 de 02 §3.2: nenhuma dependência proibida no runtime.
for dll in "$root"/build/{Client,Server}/NtcsBotAi.dll; do
  if grep -a -q -E '0Harmony|MoonSharp|LuaCs' "$dll"; then
    echo "Erro: $dll referencia Harmony, MoonSharp ou LuaCs." >&2
    exit 1
  fi
done

rm -rf "$dest"
mkdir -p "$dest/bin/Client" "$dest/bin/Server"
cp "$root"/content/* "$dest/"
for side in Client Server; do
  cp "$root/build/$side"/NtcsBotAi.{dll,pdb} "$dest/bin/$side/"
done
echo "Deploy OK: $dest"
