# Вихідний код мода

Код версії 3.28.1. Мод складається з плагінів для [BepInEx](https://github.com/BepInEx/BepInEx) 5.4.23.3, написаних на C#.

| Папка | Що це | Файл | Куди |
| --- | --- | --- | --- |
| `mod/Client` | Арена, карти, скрині, камера глядача в гравця | `HungerGames.Client.dll` | гра |
| `mod/Server` | Матч, зона, режими, лут | `HungerGames.Server.dll` | сервер |
| `mod/Shared` | Спільний код для двох попередніх | | |
| `weapons` | Нова зброя, гранати, бафи, прокляття | `HungerGames.Weapons.dll` | гра й сервер |
| `tablet` | Планшети, лакі-блоки, ігрові автомати | `HungerGames.Tablet.dll` | гра й сервер |
| `vehicles` | БТР, вертоліт, мотоцикл, ракета, клоунська машинка | `HungerGames.Vehicles.dll` | гра й сервер |
| `race` | Перегони | `HungerGames.Race.dll` | гра й сервер |
| `admin` | Адмінська панель | `HungerGames.Admin.dll` | гра й сервер |
| `map-import` | Конвертер карт із CS2 | `TABG-MapImport.exe` | окрема програма |
| `tools/shader` | Збирає шейдер снігу `mod/Client/Shader/Snow.hlsl` у `snow.bundle` (готовий уже лежить поруч) | | |
| `mod/converter` | Перетворює світи Minecraft 1.8 і старіші на файли карт, формат описано у `FORMAT.md` | | |

Код програми оновлення лежить у [updater](../updater), код конвертера карт із Minecraft у [minecraft-maps](../minecraft-maps).

## Як зібрати

Потрібен [.NET SDK](https://dotnet.microsoft.com/download) 8 або новіший. Файлів гри тут немає і бути не може, тож візьми їх зі своєї копії TABG чи сервера:

- `TABG_MANAGED`: папка `..._Data\Managed` гри або сервера;
- `BEPINEX_CORE`: папка `BepInEx\core`;
- `MOD_PLUGINS`: папка, де вже лежить зібраний `HungerGames.Tablet.dll`, потрібна лише для `admin`.

PowerShell, з цієї папки:

```
$env:TABG_MANAGED = "D:\Steam\steamapps\common\TotallyAccurateBattlegroundsDedicatedServer\TABG_Data\Managed"
$env:BEPINEX_CORE = "D:\Steam\steamapps\common\TotallyAccurateBattlegroundsDedicatedServer\BepInEx\core"
$env:MOD_PLUGINS = "$PWD\out"
foreach ($p in "mod\Server", "mod\Client", "weapons\Plugin", "tablet\Plugin", "race\Plugin", "vehicles\Plugin", "admin\Plugin") { dotnet build $p -c Release -o out }
```

Готові файли з `out` клади в `BepInEx\plugins`. Карти, текстури й картинки з котами вже є в копії гри, куди мод поставила програма: `BepInEx\plugins\HungerGames.Maps`, `HungerGames.Textures`, `HungerGames.Cats`.

## Новорічна велика карта

`mod/Client/WinterMap.cs` ставить на карту гри прикраси зі списку `winter.txt` (вид, місце, поворот, розмір), `SnowCover.cs` вкриває її снігом. Список має бути однаковий у всіх гравців, бо тверді речі заважають пройти. У налаштуваннях гри `BepInEx\config\hungergames.client.cfg`, розділ `[Winter]`: `SnowCover` вмикає сніг на землі, `Snowfall` снігопад.

## Якщо робиш свою версію

- Код зброї, планшета, транспорту й панелі має бути однаковий на сервері та в усіх гравців. Якщо міняєш повідомлення між ними, підніми номер версії повідомлень, щоб різні версії не грали разом.
- `HungerGames-TABG.exe` бере оновлення з цього репозиторію і поверне файли до опублікованої версії. Для свого репозиторію зміни адресу `DefaultSource` у `updater/app/Settings.cs` і збери програму.

## Чужа робота

- Текстури Pixel Perfection: XSSheep (Hugh Rutland), доповнення спільноти, https://github.com/Athemis/PixelPerfectionCE, ліцензія CC BY-SA 4.0. Частина пака, самі файли не змінено.
- Карти з Minecraft узято з архіву карт сервера The Hive: https://hivebackup.github.io/survivalgames.html
- Конвертер карт із CS2 завантажує [Source 2 Viewer](https://s2v.app) (ліцензія MIT).
