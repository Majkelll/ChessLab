# Spec Delta

## Purpose

Pair signed-in users who want the same game at the same time control with opponents of similar rating and start a rated game for them.

## ADDED Requirements

### Requirement: Joining the queue
The system SHALL let a signed-in user join the matchmaking queue with `JoinMatchmaking` for a game kind and one of the time controls 1+0, 3+0, 3+2, 5+0, 5+3, 10+0, 10+5, 15+10 and 30+0, using their `Humans` rating for that game. A user SHALL hold at most one ticket; joining again replaces it. `LeaveMatchmaking` and closing the connection SHALL remove the ticket.

#### Scenario: Unknown time control
- **WHEN** a user joins with 7 seconds and no increment
- **THEN** the call is rejected with `Pick one of the offered time controls.`

#### Scenario: Player in a game
- **WHEN** a user seated in a started game that has not ended joins the queue
- **THEN** the call is rejected with `Finish your current game before looking for a new one.`

#### Scenario: Leaving
- **WHEN** a waiting user calls `LeaveMatchmaking`
- **THEN** the returned status is not searching and the user is never matched

### Requirement: Pairing
The system SHALL check the queue every second and match only tickets with the same game kind and time control. Each ticket SHALL accept a rating gap of 100 points, growing by 25 points per second waited up to 1000. A group SHALL match when its rating spread fits every member's range. Hand and Brain SHALL match four players and every other game two.

#### Scenario: Close ratings
- **WHEN** players rated 1500 and 1580 join the same queue
- **THEN** they are matched at the next check

#### Scenario: Wide gap
- **WHEN** players rated 1200 and 1600 join the same queue at the same moment
- **THEN** they are matched after about 12 seconds

#### Scenario: Different clocks
- **WHEN** two players wait for Card Chess, one at 5+0 and one at 10+0
- **THEN** they are never matched with each other

### Requirement: Matched games
The system SHALL start a matched game at once in a new room that is rated, cannot be made casual and uses the queue's time control, with random colours. In Hand and Brain the strongest and weakest player SHALL form one team and roles SHALL be random. Each matched player's connection SHALL receive `MatchFound` with the room code and game kind, and `/play` SHALL open the game.

#### Scenario: Two players matched
- **WHEN** two users wait for Alice Chess at 3+2
- **THEN** both receive the same `MatchFound`, and the room has started with both users seated, 180 seconds and 2 seconds increment, rated and matchmade
