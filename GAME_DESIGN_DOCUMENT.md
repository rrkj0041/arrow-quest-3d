# Arrow Quest 3D: Game Design Document

## 1. Pitch
A calm, colorful 3D puzzle adventure. Each level is a small board covered in arrow tiles.
Tap an arrow and it slides off the board in its direction, as long as its path is clear.
Work out the right order to clear the board. Travel across five themed worlds on an
adventure map, collecting stars and coins.

Audience: casual players of all ages. Session length: 30 seconds to 3 minutes per level.

## 2. Core rules (baseline)
- The board is a grid. Each arrow occupies one cell and points Up, Right, Down or Left.
- Tapping an arrow checks every cell from the arrow to the board edge in its direction.
  - Path clear: the arrow slides out and is removed (**valid move**).
  - Another arrow or an ice block in the way: the arrow bumps and returns (**blocked move**).
    The blocker wiggles to show the player what is in the way.
- A blocked tap counts as a move (configurable). Undo never refunds wasted taps (configurable).
- The level is won when every arrow is gone.
- From the Medium tier on, levels have a move limit (minimum moves + slack). Running out means retry.

All rules live in `PuzzleRules` so variants can be tried without touching code:
`BlockedBehavior` (Reject, or SlideToBlocker for a sliding variant), `BlockedTapCountsAsMove`,
`UndoRestoresWastedMoves`, `MaxMistakes`.

## 3. Stars
- 3 stars: finish within minimum moves + `ThreeStarSlack` (tutorial levels allow 1 extra).
- 2 stars: within minimum moves + `TwoStarSlack`.
- 1 star: any finish.
Minimum moves is computed by the solver; in the baseline rules it equals the arrow count.

## 4. Level generation
Levels are generated deterministically from a seed by **reverse construction**: arrows are
placed one at a time, each only where its exit path is clear of the arrows already placed.
Removing them in reverse order is therefore always a valid solution, so a generated level can
never be impossible. Every board is then re-checked by `PuzzleValidator` (solver + structure
checks) and a candidate that fails is discarded. `BlockingBias` and `MinDepth` (number of
"waves" needed) control difficulty.

| Levels | Tier | Grid | Arrows | Ice | Move limit |
| --- | --- | --- | --- | --- | --- |
| 1-10 | Tutorial | 3x3 to 5x6 (1-3 hand-made) | 3-11 | 0-1 | none |
| 11-25 | Easy | 5x6 to 6x7 | 11-18 | 1-2 | none |
| 26-50 | Medium | 6x7 to 7x8 | 18-28 | 2-3 | min + slack |
| 51-75 | Advanced | 7x8 to 8x9 | 28-38 | 3-4 | min + slack |
| 76-100 | Expert | 8x9 to 9x10 | 38-54 | 4-6 | min + slack |

The daily challenge is generated from the date, so every player gets the same board each day.

## 5. Worlds
1. **Snow Valley** (levels 1-20): snowy pines, mountains, frozen river with bridges, huts,
   ice crystals, falling snow. Fully built.
2. **Green Forest** (21-40), 3. **Desert Land** (41-60), 4. **Lava Mountain** (61-80),
   5. **Sky Island** (81-100): each is a `WorldData` asset (sky, fog, ground, trees, water/lava,
   islands, accents) rendered by the same environment builder.

A world unlocks when the previous world's last level is cleared.

## 6. Economy
| Source | Coins | Limit |
| --- | --- | --- |
| Starting balance | 100 | once |
| Level first clear | 30-40 | once per level |
| 2-star / 3-star bonus | +10 / +20 | once each per level |
| World complete | 250 | once per world |
| Star chests per world (15/35/60 stars) | 50 / 100 / 200 | once each |
| Daily login streak (day 1-7) | 20, 30, 40, 50, 60, 80, 150 | once per calendar day |
| Daily challenge | 100 | once per date |
| Achievements | 20-100 | once each |

Sink: hints cost 25 coins (free on tutorial levels). All grants go through `CurrencyManager`,
which rejects negative, oversized or already-claimed grants. Moving the device clock backwards
blocks daily claims.

## 7. Screens and flow
Splash -> (first launch: Level 1 tutorial) -> Main Menu -> Worlds -> Level Select (3D map) ->
Gameplay -> Victory / Retry -> next level or map. Popups: Pause, Settings, Daily Reward,
Achievements/Leaderboard. Loading screen during level transitions.

## 8. Tutorial
Level 1 (3 arrows) teaches: tap a free arrow; tap a blocked arrow and watch it bounce; clear
the blocker; finish; then coins and stars are explained on the victory screen. A hand pointer
shows each step and only the highlighted arrow responds. Skippable.

## 9. Presentation
Low-poly procedural 3D, soft winter palette, bright arrow colors per direction (cyan, yellow,
orange, purple). Juice: arrows slide with easing, sparkles when they leave, a bump-and-return
on blocked moves, confetti and star pops on victory, coins flying to the counter. All audio is
synthesized at startup (no audio files).

## 10. Monetization (prepared, not active)
`IAdsProvider` with a test provider. Interstitials only between levels, rate limited by
`AdFrequencyPolicy`; never during gameplay. Rewarded ads could double a level reward. No real
ad network or IDs are included; nothing is live.

## 11. Accessibility and controls
Mouse, touch and keyboard (cursor + Enter, Z/R/H shortcuts). Arrow direction is shown by
shape, not only color. Music, sound and vibration can be turned off.
