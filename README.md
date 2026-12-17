# Arrow Quest 3D

An original casual 3D arrow-escape puzzle game made with **Unity 6 LTS (URP, C#)**.
Tap an arrow and it slides off the board in the direction it points, but only if nothing
is in its way. Clear every arrow with as few moves as possible to earn three stars.

- **Primary target:** WebGL (desktop and mobile browsers)
- **Secondary target:** Android (portrait)
- **Everything is procedural and original:** meshes, UI sprites, textures, sound effects and
  music are generated in code. The project has no third-party art, audio or fonts beyond Unity's
  own TextMeshPro default font.

| Main menu | Tutorial | Level 30 | Victory | World map | Worlds |
| --- | --- | --- | --- | --- | --- |
| ![](docs/screenshots/main_menu.png) | ![](docs/screenshots/tutorial_level1.png) | ![](docs/screenshots/gameplay_level30.png) | ![](docs/screenshots/victory.png) | ![](docs/screenshots/level_select_map.png) | ![](docs/screenshots/world_select.png) |

Screenshots were captured automatically from a Windows build (`ArrowQuest3D.exe -screenshotTour <folder>`).

## Features (current build)

| Area | What's there |
| --- | --- |
| Puzzle | Arrow tiles in 4 directions, ice-block obstacles, valid exit / blocked bounce, configurable rules (`PuzzleRules`) |
| Levels | 100 generated levels in 5 worlds (tutorial, easy, medium, advanced, expert), every level proven solvable at generation time, daily challenge level per date |
| Tools | Undo, restart, hint (costs coins, free in tutorial levels), pause, move counter, optional move limit |
| Progression | 3-star rating, level and world unlocking, world completion %, star chests, achievements |
| Economy | Start with 100 coins, 30 per level + star bonuses, daily login streak (7 days), daily challenge reward, world rewards. Every one-time reward has a claim key, so it can never be paid twice |
| World | Snow Valley built out fully (snowy pines, mountains, frozen river, huts, crystals, snowfall). The other 4 worlds reuse the same systems with their own `WorldData` theme |
| Screens | Splash, Main Menu, World Selection, Level Selection (3D adventure map), Gameplay, Pause, Victory, Retry, Daily Rewards, Settings, Achievements/Leaderboard, Loading |
| Tutorial | Interactive level 1 with a hand pointer, skippable |
| Save | Versioned, checksummed JSON with automatic backup |
| Ads | Abstraction only (`IAdsProvider`) with a test provider. No real ad SDK or IDs, and no ads during gameplay |
| Leaderboard | Abstraction only (`ILeaderboardProvider`). The offline provider shows no fake data |

## Project layout

```
Assets/
  Scripts/
    Logic/        Pure C# (no UnityEngine): puzzle rules, solver, generator, levels, economy, save
    Core/         GameBootstrapper (composition root), GameManager, state machine
    Gameplay/     PuzzleManager, ArrowController, selection, camera, 3D world map
    Visuals/      Procedural meshes/textures, environment builder, effects, tweens
    UI/           All screens, built in code (uGUI + TextMeshPro)
    Audio/        Procedural sound effects and music
    Data/         ScriptableObjects (GameConfig, WorldData, LevelDatabase), save service
    Monetization/ Ads abstraction (test mode)
    Editor/       Project setup, build scripts, level validator
  Tests/
    EditMode/     Logic tests (movement, undo, stars, coins, unlocking, save, generation of all 100 levels)
    PlayMode/     Smoke test: boots the game and solves level 1
```

## Quick start

1. Open the folder with **Unity 6000.3.x** (Unity Hub > Add > select this folder).
2. The first time it opens, `Arrow Quest > Run Project Setup` runs automatically. It sets up
   URP, TextMeshPro, the materials/configs in `Assets/Resources/ArrowQuest` and `Assets/Scenes/Main.unity`.
3. Open `Assets/Scenes/Main.unity` and press **Play**. (The bootstrapper creates itself even in an empty scene.)

Controls: mouse click or touch to tap arrows; drag/scroll the world map. Keyboard: arrow keys
to move the cursor, Enter/Space to tap, `Z` undo, `R` restart, `H` hint, `Esc` pause/back.

See [BUILD_GUIDE.md](BUILD_GUIDE.md) for WebGL and Android builds,
[GAME_DESIGN_DOCUMENT.md](GAME_DESIGN_DOCUMENT.md) for the design and
[DEVELOPMENT_STATUS.md](DEVELOPMENT_STATUS.md) for what is done, tested and still pending.
