#!/bin/sh
# Needs TABG_MANAGED (the server's), BEPINEX_CORE, MOD_PLUGINS (the mod's other DLLs of the same side), dotnet and mono.
# CLIENT_CSHARP: a folder with the Assembly-CSharp.dll of the player's game, to test against that too.
set -e
here=$(dirname "$(readlink -f "$0")")
out=$(mktemp -d)
dotnet build "$here/../Plugin" -c Release -v q -o "$out" >/dev/null
mcs -langversion:latest -out:"$out/Tests.exe" "$here/Tests.cs" -r:"$out/HungerGames.Admin.dll" -r:"$MOD_PLUGINS/HungerGames.Tablet.dll" -r:"$BEPINEX_CORE/0Harmony.dll" -r:"$BEPINEX_CORE/Mono.Cecil.dll" \
  -r:"$TABG_MANAGED/netstandard.dll" -r:"$TABG_MANAGED/UnityEngine.CoreModule.dll" -r:"$TABG_MANAGED/Assembly-CSharp.dll"
cp "$BEPINEX_CORE"/Mono.Cecil*.dll "$out" # needed before the tests can say where to look
mono "$out/Tests.exe" "$(mktemp -d)" "$out" "$MOD_PLUGINS" "$BEPINEX_CORE" $CLIENT_CSHARP "$TABG_MANAGED"
