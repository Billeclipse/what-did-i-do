#!/usr/bin/env bash
# Builds build/WhatDidIDo-<version>-alpha-linux.zip: the game for Linux x86_64 (with its own .NET), README.txt and LICENSES.
# The Linux twin of build-release.ps1. Needs: a .NET SDK, zip, the Godot 4.7.2 .NET editor and its export templates. No root.
# Usage: scripts/build-release-linux.sh [path to the Godot editor]   (default: godot)
set -euo pipefail
repo="$(cd "$(dirname "$0")/.." && pwd)"
project="$repo/godot"
godot="${1:-godot}"
case "$("$godot" --headless --version)" in 4.7.2.stable.mono*) ;; *) echo "Godot 4.7.2 .NET is needed." >&2; exit 1 ;; esac

version="$(sed -n 's/^config\/version="\(.*\)"$/\1/p' "$project/project.godot")"
[ -n "$version" ] || { echo "No version in project.godot." >&2; exit 1; }
name="WhatDidIDo-$version-alpha"
folder="$repo/build/linux/$name"
zip="$repo/build/$name-linux.zip"
rm -rf "$repo/build/linux" "$zip" # Godot would leave old files in there
mkdir -p "$folder/LICENSES"

echo "Building..."
dotnet build "$project/WhatDidIDo.Godot.csproj" -v q
echo "Importing..."
"$godot" --headless --path "$project" --import
echo "Exporting..."
"$godot" --headless --path "$project" --export-release "Linux x86_64" "$folder/WhatDidIDo.x86_64"
runtime="$folder/data_WhatDidIDo.Godot_linuxbsd_x86_64"
for needed in "$folder/WhatDidIDo.x86_64" "$folder/WhatDidIDo.pck" "$runtime/WhatDidIDo.Godot.dll" "$runtime/libcoreclr.so"; do
  [ -f "$needed" ] || { echo "The export is not whole: $needed is missing." >&2; exit 1; }
done
chmod +x "$folder/WhatDidIDo.x86_64"

echo "Licences..."
cp "$repo/docs/release/README-linux.txt" "$folder/README.txt"
cp "$repo/LICENSE" "$folder/LICENSES/WhatDidIDo-code-MIT.txt"
cp "$repo/docs/release/key-art-and-music.txt" "$folder/LICENSES/Key-art-and-music.txt"
for pack in "$project"/assets/*/; do
  if [ -f "$pack/License.txt" ]; then cp "$pack/License.txt" "$folder/LICENSES/Kenney-$(basename "$pack").txt"; fi
done
"$godot" --headless --path "$project" --script "$repo/scripts/godot-licenses.gd" -- "$folder/LICENSES/Godot-and-its-parts.txt"
# The notices of exactly the runtime that was packed: its version is in the build's own list of parts.
dotnet="$(sed -n 's/.*runtimepack\.Microsoft\.NETCore\.App\.Runtime\.linux-x64\/\([0-9.]*\)".*/\1/p' "$runtime/WhatDidIDo.Godot.deps.json" | head -1)"
[ -n "$dotnet" ] || { echo "The packed .NET is not Microsoft's linux-x64 one." >&2; exit 1; }
pack="${NUGET_PACKAGES:-$HOME/.nuget/packages}/microsoft.netcore.app.runtime.linux-x64/$dotnet"
cp "$pack/LICENSE.TXT" "$folder/LICENSES/DotNet-$dotnet.txt"
cp "$pack/THIRD-PARTY-NOTICES.TXT" "$folder/LICENSES/DotNet-$dotnet-third-party.txt"

echo "Zipping..."
(cd "$repo/build/linux" && zip -q -r -X "$zip" "$name") # zip keeps the permission to run the game
echo "$zip"
echo "Size:    $(stat -c %s "$zip") bytes"
echo "SHA-256: $(sha256sum "$zip" | cut -d' ' -f1)"
