# Spec Delta

## Purpose

Let the host decide whether a room's game is rated and show players' ratings on the seats.

## ADDED Requirements

### Requirement: Rated setting
The system SHALL make every new room rated. Only the host SHALL change it with `SetRated`, and only while the room is unlocked. A matchmade room SHALL stay rated.

#### Scenario: Host makes the game casual
- **WHEN** the host turns rating off and the game is played to the end
- **THEN** no rating changes and the history entry is not rated

#### Scenario: Non-host changes the setting
- **WHEN** a user who is not the host calls `SetRated`
- **THEN** the request is rejected with `Only the room's host can change whether the game is rated.`

#### Scenario: Matchmade room
- **WHEN** rating is turned off in a matchmade room
- **THEN** the request is rejected with `Matchmade games are always rated.`

### Requirement: Ratings on seats
The system SHALL show on each human seat that user's rating in the room's pool, marked provisional when it is, and on each bot seat its fixed rating. Once a rated game is archived, each rated seat SHALL also show its rating change.

#### Scenario: Bot seat
- **WHEN** an Easy bot sits in a room
- **THEN** the room is in the `Bots` pool and the bot's seat shows 1320

#### Scenario: Game archived
- **WHEN** Black resigns a rated game between two new players
- **THEN** White's seat shows a positive change and Black's seat the same amount negative
