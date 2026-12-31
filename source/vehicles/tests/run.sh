#!/bin/sh
# tests/run.sh <folder with the other plugins' DLLs>. Needs TABG_MANAGED, BEPINEX_CORE, dotnet and mono.
set -e
here=$(dirname "$(readlink -f "$0")")
out=$(mktemp -d)
dotnet build "$here/../Plugin" -c Release -v q -o "$out" >/dev/null
cp "$1"/HungerGames.Weapons.dll "$1"/HungerGames.Server.dll "$1"/HungerGames.Tablet.dll "$1"/HungerGames.Race.dll "$out"
mcs -langversion:latest -out:"$out/Tests.exe" "$here/Tests.cs" -r:"$out/HungerGames.Vehicles.dll" -r:"$BEPINEX_CORE/0Harmony.dll" \
  -r:"$TABG_MANAGED/Assembly-CSharp.dll" -r:"$TABG_MANAGED/UnityEngine.CoreModule.dll" -r:"$TABG_MANAGED/netstandard.dll" -r:"$TABG_MANAGED/UnityEngine.dll" -r:"$TABG_MANAGED/Sirenix.Serialization.dll"
cp "$TABG_MANAGED/netstandard.dll" "$out"
mono "$out/Tests.exe" "$out" "$out" "$BEPINEX_CORE" "$TABG_MANAGED"
echo "$out"
