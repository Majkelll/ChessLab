# Tasks

## 1. Core

- [x] 1.1 Replace `CardRank` and `Deck` with piece cards and `ICardDealer`/`RandomCardDealer`
- [x] 1.2 Rewrite `CardChess/GameState`: fixed opening hand, slot replacement, rerolls with the move, heart per missing card, stalemate win; verify with `CardChess/GameStateTests`
- [x] 1.3 Add `GeraChessRulesEngine.WithoutDrawRules` and use it for Card and Arcane Chess sessions
- [x] 1.4 Switch actions, spell targets and the Card Chess section to slots and `FreeMove`
- [x] 1.5 Adapt Arcane spells; verify with `ArcaneChess/GameStateTests`

## 2. Browser client

- [x] 2.1 Show piece cards by slot, the reroll hint and the free-move banner on the Card and Arcane Chess pages
- [x] 2.2 Update the home page and README descriptions

## 3. Arena

- [x] 3.1 Slot notation for rerolls and Snap Swap; moves may carry rerolls
- [x] 3.2 Regenerate openings, perft, bench and tactics for card-chess and arcane-chess

## 4. Not covered by automated checks

- [x] 4.1 Run the Card and Arcane Chess end-to-end tests in `tests/ChessLab.E2E.Tests`
