# Development Status

Last updated: 2026-12-17. Unity 6000.3.30f1, URP 17.3.

## Verified (actually run on the development laptop)
| Check | Result |
| --- | --- |
| Unity batch-mode project setup (`ProjectSetup.RunBatch`) | OK: URP asset, TMP essentials, materials, configs, 5 world assets, Main scene created |
| Script compilation (Logic, Runtime, Editor, both test assemblies) | OK, 0 errors |
| EditMode tests (`-runTests -testPlatform EditMode`) | 39 / 39 passed |
| PlayMode smoke test (boots game, solves level 1 through the real board, reaches victory) | Passed |
| All 100 levels + daily level validated (generator + solver + validator) | 0 invalid |
| First 20 levels solved by replaying the solver's solution through `PuzzleSession` | Passed (all 3 stars) |
| Windows standalone build (`BuildScript.BuildWindows`) | Succeeded, 93 MB |
| Automated screenshot tour in the Windows build (`-screenshotTour <folder>`) | 14 screens captured: splash, tutorial, blocked move, victory, main menu, daily reward, settings, achievements, worlds, level map, gameplay, hint, pause, level 30 |

## Not verified yet
| Item | Why | What to do |
| --- | --- | --- |
| WebGL build | The **WebGL Build Support** module is not installed in this Unity version | Unity Hub > Installs > 6000.3.30f1 > Add modules > WebGL Build Support, then `Arrow Quest > Build > WebGL` (see BUILD_GUIDE.md) |
| Android APK/AAB build on this project | Android module is installed but no build was run for this project yet | `Arrow Quest > Build > Android APK (test)` |
| Real phone / touch testing | No device testing done yet | Install the APK, or open the WebGL build on a phone |
| Performance on low-end phones | Not measured | Profile on a device; `GameConfig` has frame-rate, shadow and snow-particle knobs |

## 2.1.0 (versionCode 11) feature batch
Added on top of 2.0.0: long-press path preview (green clear / red blocked, blockers pulse), idle
hint after 20 s, colourblind mode (Okabe-Ito colours + a head shape per colour), arrow skins
(coins), Magic Wand and Rotate boosters, buy back a heart after a wrong tap (30 coins, no stars),
win-streak free boosters, special levels (Hard x3, Super Hard x6, Extreme x8, Boss x0, Super Extreme
every 50th) with a warning screen and bigger rewards, 3D picture reveal (puffy model rises, then
floats above the victory panel), daily challenge streak + gems + streak freeze, weekly event (5
levels a week), Time Attack (60 s, unlocks after level 20), 11 new achievements with gems (scrolling
list), share result text (Android share sheet), tutorial lessons on levels 2 (long-press) and 3
(boosters), shop tabs, cloud save code (needs docs/PLAY_GAMES_SETUP.md).
Logic tests: `Assets/Tests/EditMode/FeatureTests.cs`.

## Feature checklist
- [x] Main menu with logo, Play/Continue, worlds, daily challenge, daily reward, achievements, settings, coins, stars, sound toggle
- [x] Snow Valley 3D environment (procedural pines, mountains, frozen river + bridges, huts, crystals, snowfall)
- [x] Board with arrows in 4 directions, ice-block obstacles, valid exits and blocked bounces
- [x] Undo, restart, hint (coin cost), pause, move counter, move limits from Medium tier
- [x] Completion, 3-star rating, coins, victory screen with star and coin animations
- [x] 100 generated levels across 5 worlds, difficulty tiers, daily challenge level
- [x] Level and world unlocking, world completion %, star chests
- [x] 3D adventure map per world with level nodes, stars, locks, scrolling
- [x] Interactive skippable tutorial with hand pointer
- [x] Daily login reward (7-day streak), daily challenge reward, achievements (7)
- [x] Save system (versioned, checksummed, backup)
- [x] Procedural audio (SFX + music) with music/sound/vibration settings
- [x] Ads abstraction in test mode (no real SDK/IDs, never during gameplay); test banner off by default
- [x] Leaderboard abstraction (offline provider, no fake data)
- [x] Build scripts: WebGL, Android APK/AAB (signing from env vars), Windows
- [x] Docs: README, GDD, BUILD_GUIDE, this file
- [ ] Green Forest / Desert / Lava / Sky worlds: playable with their own palette and scenery style, but without the hand-tuned extras Snow Valley has (unique props, special obstacles)
- [ ] Online leaderboard provider (needs a backend or platform SDK)
- [ ] Real ad network integration (needs SDK, account and IDs; nothing is live)
- [ ] Localization (English only)

## Known issues / polish ideas
- Gameplay camera looks almost straight down, so the world scenery is mostly visible on menus and the map, less behind the board.
- Large title text on very bright snow backgrounds is readable but low in contrast.
- The victory backdrop dims the scene to grey; a world-tinted backdrop would look nicer.
- `TotalLevelsCompleted` counts replays too (achievement "Trailblazer" correctly uses distinct levels).

## How the work was checked
- Pure-logic layer also compiled and exercised outside Unity with the .NET SDK (all 100 levels valid in ~70 ms).
- Unity tests: `Assets/Tests/EditMode/PuzzleTests.cs`, `Assets/Tests/EditMode/ProgressionTests.cs`, `Assets/Tests/PlayMode/GameSmokeTests.cs`.
