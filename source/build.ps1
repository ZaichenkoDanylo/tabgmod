# Builds the whole mod and puts it into ../package, which is laid out like the game's and the server's folders.
#
#   .\build.ps1 -Managed "D:\Steam\steamapps\common\TotallyAccurateBattlegroundsDedicatedServer\TABG_Data\Managed"
#
# -Managed   the ..._Data\Managed folder of your own TABG or its dedicated server. Those files are Landfall's, so they aren't here.
# -Programs  builds the updater and both map converters too.
# -Export    writes the models (.obj) and sounds (.wav) into ../models and ../sounds again.
param(
    [Parameter(Mandatory = $true)] [string] $Managed,
    [switch] $Programs,
    [switch] $Export
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$out = Join-Path $PSScriptRoot "out"
$libraries = Join-Path $PSScriptRoot "libraries"

if (!(Test-Path (Join-Path $Managed "Assembly-CSharp.dll"))) { throw "There is no Assembly-CSharp.dll in $Managed" }

# BepInEx, from its own releases, checked by its sum.
$core = Join-Path $libraries "BepInEx/core"
if (!(Test-Path (Join-Path $core "BepInEx.dll"))) {
    New-Item -ItemType Directory -Force $libraries | Out-Null
    $zip = Join-Path $libraries "BepInEx.zip"
    Invoke-WebRequest "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.3/BepInEx_win_x64_5.4.23.3.zip" -OutFile $zip -UseBasicParsing
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne "41a089e5b1b1f0713b331346baf6677b1184c69eabebf51101097954e854c749") { throw "BepInEx.zip is damaged" }
    Expand-Archive $zip $libraries -Force
}

function Build([string] $project, [string] $to) {
    dotnet build (Join-Path $root $project) -c Release -o $to -v quiet -nologo
    if ($LASTEXITCODE -ne 0) { throw "$project doesn't build" }
    Write-Host "built $project"
}

$env:TABG_MANAGED = (Resolve-Path $Managed).Path
$env:BEPINEX_CORE = $core
$env:MOD_PLUGINS = $out
# The admin panel needs the tablet's DLL, so it comes last.
foreach ($project in "mod/Server", "mod/Client", "weapons/Plugin", "tablet/Plugin", "race/Plugin", "vehicles/Plugin", "admin/Plugin") { Build "source/$project" $out }

foreach ($side in "client", "server") {
    $plugins = Join-Path $root "package/$side/BepInEx/plugins"
    New-Item -ItemType Directory -Force $plugins | Out-Null
    $own = if ($side -eq "client") { "Client" } else { "Server" }
    foreach ($name in $own, "Weapons", "Tablet", "Race", "Vehicles", "Admin") { Copy-Item (Join-Path $out "HungerGames.$name.dll") $plugins }
}

if ($Programs) {
    $exes = Join-Path $out "programs"
    Build "updater/app" $exes
    Build "source/map-import/app" $exes
    Build "minecraft-maps/app" $exes
}
if ($Export) {
    dotnet run --project (Join-Path $PSScriptRoot "tools/export") -c Release -- $out (Join-Path $root "models") (Join-Path $root "sounds")
    if ($LASTEXITCODE -ne 0) { throw "the export failed" }
}
Write-Host "Done: $(Join-Path $root 'package')"
