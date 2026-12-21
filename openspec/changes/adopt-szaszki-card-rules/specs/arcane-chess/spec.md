# Spec Delta

## Purpose

Adapt the spells that touch cards and hearts to the Szaszki card rules.

## MODIFIED Requirements

### Requirement: Board-altering spells
The system SHALL change the position directly for Swap, Teleport, Mind Swap and Execution (restarting the repetition count, see chess-rules), and SHALL reject any of them after which the caster's king is in check, including when it was already in check before the cast. A change that touches a king or rook home square SHALL revoke the matching castling rights and any en passant opportunity SHALL be cleared.

#### Scenario: Swap
- **WHEN** a side casts Swap on two different pieces of its own, neither a king
- **THEN** the two pieces exchange squares

#### Scenario: Teleport
- **WHEN** a side casts Teleport on one of its own non-king pieces and an empty square
- **THEN** the piece stands on the empty square

#### Scenario: Mind Swap
- **WHEN** a side casts Mind Swap on one of its own non-king pieces
- **THEN** the king and that piece exchange squares

#### Scenario: Execution
- **WHEN** a side casts Execution on an opposing pawn
- **THEN** the pawn is removed from the board

#### Scenario: Execution on a non-pawn
- **WHEN** a side casts Execution on an opposing knight
- **THEN** the cast is rejected with `<square> is not a pawn.`

#### Scenario: Pawn sent to a back rank
- **WHEN** Swap, Teleport or Mind Swap would place a pawn on rank 1 or rank 8
- **THEN** the cast is rejected with `A pawn can't end up on the back rank.`

#### Scenario: King as Swap target
- **WHEN** Swap or Teleport targets the caster's king
- **THEN** the cast is rejected with `The king can't be targeted this way.`

#### Scenario: Caster's reroll resolves early
- **WHEN** a side with cards marked for reroll casts Swap, Teleport, Mind Swap or Execution
- **THEN** its marks stay and the cards are only swapped with its move

#### Scenario: Execution takes the last pawn
- **WHEN** Execution removes the opponent's last pawn while it holds pawn cards
- **THEN** those cards are replaced at once


### Requirement: Hand and resource spells
The system SHALL apply Peek, Snap Swap, Feint, Jam, Reshuffle, Mend, Restoration and Deep Breath as follows.

#### Scenario: Peek
- **WHEN** a side casts Peek
- **THEN** the caster receives the opponent's piece-card hand and marked slots until the caster's next turn begins

#### Scenario: Snap Swap
- **WHEN** a side casts Snap Swap naming slot 2 of its own hand
- **THEN** the card in slot 2 is replaced immediately by a new draw and its mark is dropped

#### Scenario: Snap Swap without a card
- **WHEN** a side casts Snap Swap without naming a slot
- **THEN** the cast is rejected with `Snap Swap needs a hand card.`

#### Scenario: Feint
- **WHEN** White casts Feint and Black then tries to mark cards on its next turn
- **THEN** the selection is rejected with `A Feint stops you from rerolling cards this turn.`

#### Scenario: Jam
- **WHEN** a side casts Jam
- **THEN** the opponent gains no mana when its next turn begins

#### Scenario: Reshuffle
- **WHEN** a side casts Reshuffle
- **THEN** the card in one random slot of the opponent's hand is replaced

#### Scenario: Mend
- **WHEN** a side with 3 HP casts Mend
- **THEN** it still has 3 HP

#### Scenario: Restoration
- **WHEN** a side with 1 HP casts Restoration
- **THEN** it has 3 HP

#### Scenario: Deep Breath
- **WHEN** a side lost a heart at the start of its turn and casts Deep Breath
- **THEN** the heart is given back

#### Scenario: Deep Breath unused
- **WHEN** a side casts Deep Breath on a turn that cost no heart
- **THEN** the cast is rejected with `Deep Breath only works on a turn that cost you a heart.`

#### Scenario: Spell with nothing to gain
- **WHEN** a side casts Mend or Restoration at full HP
- **THEN** the cast succeeds and the mana is spent

### Requirement: Extra Turn
The system SHALL let a side that cast Extra Turn move again immediately after its move, without the opponent moving in between, unless that move ended the game. The bonus turn SHALL begin like any turn, so a hand without a playable card costs a heart. During the bonus turn the side SHALL NOT gain mana and SHALL NOT be able to cast a spell.

#### Scenario: Bonus turn
- **WHEN** White casts Extra Turn and moves
- **THEN** White is to move again
- **AND** a spell cast by White during that bonus turn is rejected

#### Scenario: First move ends the game
- **WHEN** White casts Extra Turn and then delivers checkmate
- **THEN** the game stays over and no bonus turn is given

### Requirement: Published state
The system SHALL publish, alongside the Card Chess section, both mana totals, whether each side currently sees the other's card hand, and the list of active effects with the affected side, kind and square. A side's spell hand SHALL be sent only to that side. A side's card hand and marked slots SHALL be sent only to that side and to an opponent whose Peek is active. Available moves SHALL be sent only to the side to move. Once the game is over everything SHALL be sent to everyone.

#### Scenario: Cast flag
- **WHEN** the side to move has cast a spell this turn
- **THEN** the published state says so until that side's turn ends

#### Scenario: Opponent's view
- **WHEN** an update is built for White while no Peek is active
- **THEN** it contains White's spell hand and card hand, and Black's are empty

#### Scenario: Spectator's view
- **WHEN** an update is built for a user without a seat during the game
- **THEN** both spell hands, both card hands and the available moves are empty

#### Scenario: Game over
- **WHEN** an update is built after the game ended
- **THEN** it contains both sides' spell hands and card hands

#### Scenario: Active effect listed
- **WHEN** Freeze Square is cast
- **THEN** the effect appears in the active effects until the opponent's turn resolves
