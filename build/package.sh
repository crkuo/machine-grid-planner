#!/usr/bin/env bash
# Builds the mod against the game's DLLs and assembles the Workshop folder dist/ModuleOptimizer/:
# manifest.xml at its root, both DLLs, the title-bar icons, the texts in each language and preview.png.
# PS_MANAGED_DIR must point at the game's "Probably Stolen_Data/Managed" folder (a copy works).
set -euo pipefail
cd "$(dirname "$0")/.."
: "${PS_MANAGED_DIR:?Set PS_MANAGED_DIR to the Probably Stolen_Data/Managed folder of the game}"
[ -f "$PS_MANAGED_DIR/Assembly-CSharp.dll" ] || { echo "No Assembly-CSharp.dll in $PS_MANAGED_DIR" >&2; exit 1; }

dotnet_cmd=dotnet
[ -x .dotnet/dotnet ] && dotnet_cmd=.dotnet/dotnet
PS_MANAGED_DIR="$PS_MANAGED_DIR" "$dotnet_cmd" build ModuleOptimizer.Mod -c Release -nologo -v q

out=ModuleOptimizer.Mod/bin/Release/netstandard2.1
dist=dist/ModuleOptimizer
rm -rf "$dist"
mkdir -p "$dist/Textures/Items" "$dist/Localization"
cp ModuleOptimizer.Mod/manifest.xml "$out/ModuleOptimizer.Core.dll" "$out/ModuleOptimizer.Mod.dll" "$dist/"
cp ModuleOptimizer.Mod/Textures/Items/*.png "$dist/Textures/Items/"
cp ModuleOptimizer.Mod/Localization/*.csv "$dist/Localization/"
cp ModuleOptimizer.Mod/preview.png "$dist/"

# A Mod DLL built without the game's DLLs is empty: refuse to package one
mod_size=$(stat -c %s "$dist/ModuleOptimizer.Mod.dll")
[ "$mod_size" -gt 20000 ] || { echo "ModuleOptimizer.Mod.dll is only $mod_size bytes: it was built without the game's DLLs" >&2; exit 1; }
preview_size=$(stat -c %s "$dist/preview.png")
[ "$preview_size" -lt 1000000 ] || { echo "preview.png is $preview_size bytes; Steam wants it under 1 MB" >&2; exit 1; }

echo "Packaged $dist:"
(cd "$dist" && find . -type f | sort | sed 's|^\./|  |')
