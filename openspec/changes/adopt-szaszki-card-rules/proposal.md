# Proposal

## Why

Card Chess should play by the Szaszki rules (staging.szaszki.com): the hand holds piece cards instead of playing-card ranks, the opening hand is always the same, rerolls happen with the move, and a missing card always costs a heart. These rules have been played in hundreds of games against the Szaszki server bots, so they are known to give a balanced, decisive game. Arcane Chess is Card Chess plus spells and follows the same card rules.

## What Changes

- **BREAKING** A card names a piece kind (pawn, knight, bishop, rook, queen, king). Every hand starts as 3 pawns and 2 knights. A drawn card is uniform over the piece kinds the side still has on the board, duplicates allowed. The played card is replaced in its own slot.
- **BREAKING** Up to two cards, never the played one, can be marked and are swapped for new cards together with the move, not at the start of the next turn. Marks are hand slots, not card ranks, in `SelectReroll`, in the optional `Slots` of a `Move` action and in the published state.
- **BREAKING** When no card in hand allows a legal move, in check or not, the side loses a heart and moves any piece without spending a card. Losing the third heart loses the game at once.
- **BREAKING** Stalemate wins for the side that caused it. Card and Arcane Chess have no draw rules: no insufficient material, fifty-move rule or repetition.
- Cards of piece kinds a side no longer has are replaced right after every move, for both sides.
- The Card Chess section publishes `FreeMove` instead of `EmergencyMoveAvailable` and `HandHasNoPlayableCard`.
- Arcane Chess: Snap Swap names a hand slot; Feint stops the opponent from rerolling with its next move; Deep Breath gives back the heart lost at the start of the current turn; spells that change the board no longer resolve the caster's marks early.

## Capabilities

### Modified Capabilities
- `card-chess`: cards, hands, rerolls, hearts, game end.
- `arcane-chess`: Snap Swap, Feint, Deep Breath, Reshuffle, Peek wording, Extra Turn bookkeeping.

### Out of scope
- Szaszki time controls and lobby presets.
- Bots for the new rules: the Stockfish bot keeps choosing among the available moves and never rerolls. A dedicated engine is a separate change.

## Impact

- `src/ChessLab.Core`: `CardChess/GameState`, `CardChess/CardDealer` (replaces `Deck` and `CardRank`), `GeraChessRulesEngine.WithoutDrawRules`, `GameAction.Slots`, `SpellTarget.HandSlot`, `CardChessSectionDto`, Arcane spells.
- `src/ChessLab.Web.Client`: Card and Arcane Chess pages show piece cards by slot and the free-move banner.
- `tools/ChessLab.Arena`: reroll notation `reroll=0+3`, moves with rerolls `e2e4/0+3`, Snap Swap `cast=SnapSwap#2`; regenerated openings, perft, bench and tactics for card-chess and arcane-chess.
