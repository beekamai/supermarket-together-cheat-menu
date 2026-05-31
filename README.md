# Supermarket Together — Cheat Menu

<div align="center">

![BepInEx](https://img.shields.io/badge/BepInEx-5.4.x-blue)
![Unity](https://img.shields.io/badge/Unity-2023.2%20Mono-black)
![.NET](https://img.shields.io/badge/.NET-Framework%204.8-512BD4)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-lightgrey)
![License](https://img.shields.io/badge/license-MIT-green)

🇬🇧 [English](#english) · 🇷🇺 [Русский](#русский)

</div>

---

## English

A feature-rich [BepInEx](https://github.com/BepInEx/BepInEx) cheat menu for **Supermarket Together** with an in-game IMGUI overlay, rebindable hotkeys, persistent settings and on-map zone visualization.

> ⚠️ Single-player and co-op tool for fun. Most actions are networked — others in the lobby will see the effects. Use responsibly.

### ✨ Features

| Tab | What it does |
|-----|--------------|
| 💰 **Money** | Add money (+1K…+1M / custom), set exact balance |
| 🏪 **Shop** | Unlock all franchises & perks, give franchise points, multiply prices, auto-expand the store, auto-fill shelves (assigned product **or** new product from boxes), demolish walls |
| 🏃 **Player** | Speedhack, noclip, fly, teleport to look point |
| 🌀 **Chaos** | Infinite box, recycle/teleport boxes (scatter/exact/**stack by type**), gravity well (orbit boxes, optional NavMesh wall-avoidance, pull players), beat loot out of thieves, collect dropped products, push everyone, auto-knock, clean trash/debris, custom no-entry zones, **auto-checkout** |
| 👁 **ESP** | Wallhack markers: thieves, customers, players, dropped products, boxes — with distance |
| 👑 **Host** | (host only) end day, employee speed, checkout multiplier, max customers, kick / jail / teleport players; auto-reconnect after kick (returns to your position) |
| ⌨️ **Binds** | Rebind any action to a key (disabled while typing in chat) |

Extras: **player list** with clickable Steam profiles (top-right), **zone overlays** drawn on the map (gravity radius, delivery zone, custom zones), settings auto-saved between sessions.

### 🚀 Quick install (from Release)

1. Install **[BepInEx 5.4.x (x64)](https://github.com/BepInEx/BepInEx/releases)** into the game folder, run the game once so it generates `BepInEx/plugins/`.
2. Download `BoxRecyclerPlugin.dll` from the [latest Release](../../releases/latest).
3. Drop it into `…\Supermarket Together\BepInEx\plugins\`.
4. Launch the game — press **F1** to open the menu.

Default hotkeys: **F1** menu · **F6** teleport to aim · **F8** recycle boxes · **F9** collect products · **F7** diagnostics. Everything is rebindable in the **Binds** tab.

### 🔨 Build from source

Requires .NET SDK (8 or newer) and a local copy of the game.

```sh
# Option A: point at your game via env var
setx SUPERMARKET_DIR "C:\Path\to\Supermarket Together"
dotnet build BoxRecyclerPlugin/BoxRecyclerPlugin.csproj -c Release

# Option B: pass the path inline
dotnet build BoxRecyclerPlugin/BoxRecyclerPlugin.csproj -c Release -p:GameDir="C:\Path\to\Supermarket Together"
```

The plugin references the game's managed assemblies (`Assembly-CSharp`, `Mirror`, `UnityEngine.*`, `PlayMaker`, Steamworks). The build copies the `.dll` into `BepInEx/plugins` automatically if that folder exists.

### 🧩 Project layout

```
BoxRecyclerPlugin/
├─ Plugin.cs            — entry point, hotkeys, OnGUI orchestration
├─ CheatActions.cs      — networked cheat actions
├─ PlayerMods.cs        — speedhack / noclip / fly
├─ Esp.cs               — ESP overlay
├─ GravityWell.cs       — gravity field
├─ CustomZones.cs       — user no-entry zones
├─ ZoneOverlay.cs       — on-map zone circles
├─ PlayerListPanel.cs   — player list + Steam links
├─ CheatMenu.cs         — IMGUI menu
├─ HotkeyManager.cs     — rebindable hotkeys
├─ SettingsStore.cs     — config persistence
├─ AutoReconnectPatch.cs— Harmony auto-reconnect
└─ InfiniteBoxPatch.cs  — Harmony infinite box
```

---

## Русский

Многофункциональное чит-меню на [BepInEx](https://github.com/BepInEx/BepInEx) для **Supermarket Together** — игровое IMGUI-окно, назначаемые хоткеи, сохранение настроек и визуализация зон на карте.

> ⚠️ Инструмент для одиночной игры и кооператива в своё удовольствие. Большинство действий сетевые — эффекты видят все в лобби. Используй с умом.

### ✨ Возможности

| Вкладка | Что делает |
|---------|------------|
| 💰 **Деньги** | Добавить деньги (+1K…+1M / своя сумма), выставить точный баланс |
| 🏪 **Магазин** | Разблокировать все франшизы и перки, выдать очки франшизы, умножить цены, авторасширение, автозаполнение полок (назначенным **или** новым товаром из коробок), снос стен |
| 🏃 **Игрок** | Speedhack, noclip, полёт, телепорт к точке взгляда |
| 🌀 **Хаос** | Бесконечная коробка, переработка/телепорт коробок (разброс/точно/**штабель по типам**), гравиполе (орбита коробок, опц. обход стен по NavMesh, притяжение игроков), выбить награбленное из воров, собрать упавшие товары, толкнуть всех, автокнок, очистка мусора/завалов, свои зоны запрета, **автопробив касс** |
| 👁 **ESP** | Маркеры сквозь стены: воры, покупатели, игроки, упавшие товары, коробки — с дистанцией |
| 👑 **Хост** | (только хост) завершить день, скорость сотрудников, множитель кассы, макс. покупателей, кик / тюрьма / телепорт игроков; авто-реконнект после кика (с возвратом на место) |
| ⌨️ **Бинды** | Назначить любое действие на клавишу (не срабатывают при печати в чат) |

Дополнительно: **список игроков** со ссылками на Steam-профили (справа сверху), **визуализация зон** на карте (радиус гравиполя, зона доставки, свои зоны), настройки сохраняются между сессиями.

### 🚀 Быстрая установка (из релиза)

1. Установи **[BepInEx 5.4.x (x64)](https://github.com/BepInEx/BepInEx/releases)** в папку игры, запусти игру один раз — создастся `BepInEx/plugins/`.
2. Скачай `BoxRecyclerPlugin.dll` из [последнего релиза](../../releases/latest).
3. Закинь его в `…\Supermarket Together\BepInEx\plugins\`.
4. Запусти игру — **F1** открывает меню.

Хоткеи по умолчанию: **F1** меню · **F6** телепорт к взгляду · **F8** переработка коробок · **F9** собрать товары · **F7** диагностика. Всё переназначается во вкладке **Бинды**.

### 🔨 Сборка из исходников

Нужен .NET SDK (8+) и локальная копия игры.

```sh
# Вариант A: путь к игре через переменную окружения
setx SUPERMARKET_DIR "C:\Path\to\Supermarket Together"
dotnet build BoxRecyclerPlugin/BoxRecyclerPlugin.csproj -c Release

# Вариант B: путь аргументом сборки
dotnet build BoxRecyclerPlugin/BoxRecyclerPlugin.csproj -c Release -p:GameDir="C:\Path\to\Supermarket Together"
```

Плагин ссылается на managed-сборки игры (`Assembly-CSharp`, `Mirror`, `UnityEngine.*`, `PlayMaker`, Steamworks). Сборка автоматически копирует `.dll` в `BepInEx/plugins`, если папка существует.

---

## License

MIT — see [LICENSE](LICENSE).
