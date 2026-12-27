# TABG-MinecraftMaps

Makes .hgmap files (HGM6) out of Minecraft: Java Edition worlds. Shares `Files`, `Steam` and `Settings` with the updater.

- `core`: reading worlds (Beta to the newest), blocks (`Catalogue`), finding the middle, pedestals and border (`Finder`), the map (`Converter`, `Walker`, `Spots`). No Windows needed.
- `app`: the window. `dotnet build -c Release minecraft-maps/app`
- `tests`: `dotnet run -c Release --project minecraft-maps/tests -- <world up to 1.12 with a ring of pedestals> <empty folder>`

The same world and settings always give the same file with the same build of the program; players compare it by hash.
