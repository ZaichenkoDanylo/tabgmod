# Вихідний код мода

Код версії 3.28.2. Мод складається з плагінів для [BepInEx](https://github.com/BepInEx/BepInEx) 5.4.23.3, написаних на C#.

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

## Решта файлів

| Папка | Що там |
| --- | --- |
| [package](../package) | Готовий мод 3.28.2: `client` для гри, `server` для сервера. Тут і карти (`HungerGames.Maps`), текстури (`HungerGames.Textures`), картинки з котами (`HungerGames.Cats`) |
| [models](../models) | Усі моделі як `.obj`, відкриваються у Blender. Колеса, гвинти й парашути лежать окремо від машин |
| [sounds](../sounds) | Усі звуки як `.wav` |
| [pictures](../pictures) | Зображення моделей |

Моделі й звуки мод створює кодом під час запуску. Тож `.obj` і `.wav` потрібні лише для перегляду чи інших проєктів: щоб змінити модель у грі, міняй код, наприклад `weapons/Plugin/Models.cs`.

## Як зібрати

Потрібен [.NET SDK](https://dotnet.microsoft.com/download) 8 або новіший і папка `Managed` з твоєї TABG або її сервера. PowerShell, з цієї папки:

```
powershell -ExecutionPolicy Bypass -File build.ps1 -Managed "D:\Steam\steamapps\common\TotallyAccurateBattlegroundsDedicatedServer\TABG_Data\Managed"
```

Скрипт сам завантажить BepInEx, збере всі плагіни й покладе їх у `package`. З `-Programs` збере ще програму оновлення та обидва конвертери (у `source/out/programs`), а з `-Export` наново запише `models` і `sounds`.

Щоб поставити зібране, скопіюй вміст `package/client` у копію гри з BepInEx (стандартно `%APPDATA%\tabg\client`), а `package/server` у папку сервера з BepInEx. Папки з'єднай, нічого не видаляй.

## Чого тут немає

| Що | Де взяти |
| --- | --- |
| Файли TABG, зокрема `Assembly-CSharp.dll` | Це файли Landfall. Гра: папка `TotallyAccurateBattlegrounds_Data\Managed`. Сервер: `TABG_Data\Managed` |
| Сервер TABG | Безкоштовно у Steam: Бібліотека, Інструменти, Totally Accurate Battlegrounds Dedicated Server |
| BepInEx 5.4.23.3 | Завантажує `build.ps1` або програма оновлення |
| Карти з CS2 | Кожен робить сам зі своєї CS2: [КАРТИ-CS2.md](../КАРТИ-CS2.md) |
| `admin.key` | Ключ власника сервера. Сервер створює його сам, показувати його нікому не можна |

## Новорічна велика карта

`mod/Client/WinterMap.cs` ставить на карту гри прикраси зі списку `winter.txt` (вид, місце, поворот, розмір), `SnowCover.cs` вкриває її снігом. Список має бути однаковий у всіх гравців, бо тверді речі заважають пройти. У налаштуваннях гри `BepInEx\config\hungergames.client.cfg`, розділ `[Winter]`: `SnowCover` вмикає сніг на землі, `Snowfall` снігопад.

## Якщо робиш свою версію

Як додати карту, зброю, прокляття, транспорт чи режим, із прикладами: [ЯК-ДОДАВАТИ.md](../ЯК-ДОДАВАТИ.md).

- Код зброї, планшета, транспорту й панелі має бути однаковий на сервері та в усіх гравців. Якщо міняєш повідомлення між ними, підніми номер версії повідомлень, щоб різні версії не грали разом.
- Щоб випустити свою версію для програми оновлення, підніми номер: `python3 updater/tools/publish.py --package package --version 3.29.0 --notes "Що нового" --out update`.
- `HungerGames-TABG.exe` бере оновлення з цього репозиторію і поверне файли до опублікованої версії. Для свого репозиторію зміни адресу `DefaultSource` у `updater/app/Settings.cs` і збери програму.

## Чужа робота

- Текстури Pixel Perfection: XSSheep (Hugh Rutland), доповнення спільноти, https://github.com/Athemis/PixelPerfectionCE, ліцензія CC BY-SA 4.0. Частина пака, самі файли не змінено.
- Карти з Minecraft узято з архіву карт сервера The Hive: https://hivebackup.github.io/survivalgames.html
- Конвертер карт із CS2 завантажує [Source 2 Viewer](https://s2v.app) (ліцензія MIT).
