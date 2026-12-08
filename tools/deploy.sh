#!/usr/bin/env bash
# Builds the Client and Server assemblies, installs the mod into LocalMods/NtcsBotAi and packs a release zip in build/release.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dest="$(cd "$root/.." && pwd)/NtcsBotAi"
package='name="NTCS Bot AI Support"'

# Only ever replace a folder that holds this mod: its filelist.xml names the package.
if [[ -e "$dest" ]] && ! grep -q "$package" "$dest/filelist.xml" 2>/dev/null; then
  echo "Error: $dest exists and is not NTCS Bot AI Support (no filelist.xml with $package). Nothing was changed." >&2
  exit 1
fi

for side in Client Server; do
  dotnet build "$root/src/NtcsBotAi.$side/NtcsBotAi.$side.csproj" -c Release --nologo -v quiet
done

# Rule 4 of docs/02 §3.2: no forbidden runtime dependency.
for dll in "$root"/build/{Client,Server}/NtcsBotAi.dll; do
  if grep -a -q -E '0Harmony|MoonSharp|LuaCs' "$dll"; then
    echo "Error: $dll references Harmony, MoonSharp or LuaCs." >&2
    exit 1
  fi
done

rm -rf "$dest"
mkdir -p "$dest/bin/Client" "$dest/bin/Server"
cp "$root"/content/* "$dest/"
cp "$root/LICENSE" "$dest/"
for side in Client Server; do
  cp "$root/build/$side"/NtcsBotAi.{dll,pdb} "$dest/bin/$side/"
done

version="$(grep -o 'modversion="[^"]*"' "$root/content/filelist.xml" | cut -d'"' -f2)"
zipfile="$root/build/release/NTCS-Bot-AI-Support-$version.zip"
mkdir -p "$root/build/release"
rm -f "$zipfile"
(cd "$(dirname "$dest")" && zip -qr "$zipfile" "$(basename "$dest")")
echo "Deploy OK: $dest"
echo "Release zip: $zipfile"
