# Spec Delta

## Purpose

Play Card Chess by the Szaszki rules: piece cards, rerolls with the move, a heart for every turn without a playable card, and no draws.

## ADDED Requirements

### Requirement: Piece cards and hands
The system SHALL give each side a hand of five piece cards (pawn, knight, bishop, rook, queen, king), starting as three pawns and two knights. Every drawn card SHALL be uniform over the piece kinds that side has on the board, so a hand can hold the same kind several times.

#### Scenario: Opening hands
- **WHEN** a game starts
- **THEN** each side holds pawn, pawn, pawn, knight, knight and has 3 HP

#### Scenario: Draw from what is on the board
- **WHEN** a side with only its king and pawns draws a card
- **THEN** the card is a king or a pawn

### Requirement: Losing a heart
The system SHALL take one heart from the side to move when no card in its hand, marked or not, allows a legal move, also when it is in check. That side SHALL then play any legal move without spending a card, and its marked cards are still swapped with that move. A side that loses its third heart SHALL lose the game at once.

#### Scenario: No playable card
- **WHEN** White starts a turn holding only queen and bishop cards in the opening position
- **THEN** White has 2 HP and all 20 legal moves are available
- **AND** the hand is unchanged after the move

#### Scenario: In check without an escaping card
- **WHEN** the side to move is in check and only a king move escapes, but it holds no king card
- **THEN** it loses a heart and the king move is available

#### Scenario: Last heart
- **WHEN** a side with 1 HP starts a turn without a playable card
- **THEN** the game ends with reason HpDepleted and the opponent as winner

## MODIFIED Requirements

### Requirement: Moves allowed by the hand
The system SHALL make available to the side to move the legal chess moves of every piece kind for which it holds an unmarked card. A move that would capture a king SHALL never be available.

#### Scenario: Opening moves
- **WHEN** a game starts
- **THEN** White's available moves are its 16 pawn moves and 4 knight moves

#### Scenario: Move outside the hand
- **WHEN** the side to move submits a legal chess move of a piece kind it holds no unmarked card for, while other cards are playable
- **THEN** the move is rejected with `<from>-<to> is not a legal move right now.`

### Requirement: Playing a card
The system SHALL spend the first unmarked card in hand order whose kind matches the moved piece and draw its replacement into the same slot, keeping the hand at five cards.

#### Scenario: Card consumed
- **WHEN** White plays Ng1-f3 from the opening hand and draws a bishop
- **THEN** White's hand is pawn, pawn, pawn, bishop, knight

#### Scenario: Marked and unmarked card of one kind
- **WHEN** a side marks slot 0 (a pawn) and moves a pawn
- **THEN** the pawn card in slot 1 is spent

### Requirement: Reroll selection
The system SHALL let the side to move mark up to two different hand slots. A new selection SHALL replace the previous one, and an empty selection SHALL clear it. Marked cards SHALL NOT allow moves this turn and SHALL be swapped for new cards together with the side's next move. A `Move` action MAY carry the slots to mark, which replaces the current selection before the move.

#### Scenario: Marking cards
- **WHEN** a side marks slots 2 and 1
- **THEN** the hand is unchanged and slots 1 and 2 are listed as pending reroll

#### Scenario: Reroll resolves
- **WHEN** White marks slots 1 and 2 and plays a knight
- **THEN** after the move the knight's slot and slots 1 and 2 hold new cards and nothing is marked

#### Scenario: Too many cards
- **WHEN** a side marks three slots
- **THEN** the selection is rejected with `Can only mark up to 2 cards for reroll.`

#### Scenario: Selection without cards
- **WHEN** a reroll selection arrives without a list of slots
- **THEN** it is rejected with `A reroll selection needs a list of cards.`

#### Scenario: Selecting again
- **WHEN** a side marks slot 0 and then marks slot 4
- **THEN** only slot 4 is pending

#### Scenario: Duplicate or foreign card
- **WHEN** a side marks the same slot twice or a slot outside 0 to 4
- **THEN** the selection is rejected with `Cannot mark the same card twice.` or `Can only mark cards that are currently in hand.`

#### Scenario: Marking every card of a kind
- **WHEN** White marks both knight cards of the opening hand
- **THEN** only the 16 pawn moves are available

#### Scenario: Marking every card that could move
- **WHEN** only marked cards could produce a move
- **THEN** no moves are available, no heart is lost, and the side must change its selection

### Requirement: Cards for lost pieces
The system SHALL replace, right after every move, each card in either hand whose piece kind that side no longer has on the board, and drop its mark. A card for a piece that is on the board but cannot move SHALL be kept.

#### Scenario: Last bishop captured
- **WHEN** White captures Black's last bishop while Black holds bishop cards
- **THEN** those cards are replaced at once

### Requirement: Game end
The system SHALL end the game by checkmate, stalemate, resignation, timeout or the loss of the last heart, and by nothing else. Stalemate SHALL be a win for the side that caused it. Insufficient material, the fifty-move rule and repetition SHALL NOT end the game. HP SHALL stay between 0 and 3.

#### Scenario: Checkmate
- **WHEN** Black plays Qd8-h4 mate
- **THEN** the game ends by Checkmate with Black as winner

#### Scenario: Stalemate
- **WHEN** White's move leaves Black, not in check, without any legal move
- **THEN** the game ends by Stalemate with White as winner

#### Scenario: Out of HP
- **WHEN** a side that has spent 2 hearts starts a turn without a playable card
- **THEN** it loses at the start of that turn

#### Scenario: Only king captures remain
- **WHEN** every legal move of the side to move would capture the opposing king
- **THEN** the game ends by Checkmate with the side to move as winner

#### Scenario: Bare kings
- **WHEN** only the two kings are left
- **THEN** the game goes on and both hands hold king cards

### Requirement: Published state
The system SHALL publish both hands as piece kinds in slot order, both sets of marked slots, both HP totals and whether the side to move is making a free move, identically to every recipient. Hands are public in Card Chess; Arcane Chess narrows this.

#### Scenario: Opponent's hand
- **WHEN** a Card Chess update is sent
- **THEN** it contains the opponent's hand and marked slots as well as the recipient's own

## REMOVED Requirements

### Requirement: Card to piece mapping
**Reason**: Cards name piece kinds directly.
**Migration**: None; clients read `PieceKind` values from the hands.

### Requirement: Decks and hands
**Reason**: Replaced by fixed opening hands and draws over the piece kinds on the board.
**Migration**: See "Piece cards and hands".

### Requirement: Reroll replacement
**Reason**: A reroll is a plain draw; it no longer prefers a different piece kind.
**Migration**: None.

### Requirement: No playable card
**Reason**: Every turn without a playable card now costs a heart, not only in check.
**Migration**: See "Losing a heart"; `EmergencyMoveAvailable` and `HandHasNoPlayableCard` are replaced by `FreeMove`.
