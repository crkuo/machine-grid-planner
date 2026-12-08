#!/usr/bin/env bash
# Builds the mod against the game's DLLs and assembles the Workshop folder dist/MachineGridPlanner/:
# manifest.xml at its root, both DLLs, the title-bar icons, the texts in each language and preview.png.
# PS_MANAGED_DIR must point at the game's "Probably Stolen_Data/Managed" folder (a copy works).
set -euo pipefail
cd "$(dirname "$0")/.."
: "${PS_MANAGED_DIR:?Set PS_MANAGED_DIR to the Probably Stolen_Data/Managed folder of the game}"
[ -f "$PS_MANAGED_DIR/Assembly-CSharp.dll" ] || { echo "No Assembly-CSharp.dll in $PS_MANAGED_DIR" >&2; exit 1; }

dotnet_cmd=dotnet
[ -x .dotnet/dotnet ] && dotnet_cmd=.dotnet/dotnet
PS_MANAGED_DIR="$PS_MANAGED_DIR" "$dotnet_cmd" build MachineGridPlanner.Mod -c Release -nologo -v q

out=MachineGridPlanner.Mod/bin/Release/netstandard2.1
dist=dist/MachineGridPlanner
rm -rf "$dist"
mkdir -p "$dist/Textures/Items" "$dist/Localization"
cp MachineGridPlanner.Mod/manifest.xml "$out/MachineGridPlanner.Core.dll" "$out/MachineGridPlanner.Mod.dll" "$dist/"
cp MachineGridPlanner.Mod/Textures/Items/*.png "$dist/Textures/Items/"
cp MachineGridPlanner.Mod/Localization/*.csv "$dist/Localization/"
cp MachineGridPlanner.Mod/preview.png "$dist/"

# A Mod DLL built without the game's DLLs is empty: refuse to package one
mod_size=$(stat -c %s "$dist/MachineGridPlanner.Mod.dll")
[ "$mod_size" -gt 20000 ] || { echo "MachineGridPlanner.Mod.dll is only $mod_size bytes: it was built without the game's DLLs" >&2; exit 1; }
preview_size=$(stat -c %s "$dist/preview.png")
[ "$preview_size" -lt 1000000 ] || { echo "preview.png is $preview_size bytes; Steam wants it under 1 MB" >&2; exit 1; }

echo "Packaged $dist:"
(cd "$dist" && find . -type f | sort | sed 's|^\./|  |')
