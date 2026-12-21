# Spec Delta

## Purpose

Give every signed-in user a rating per game kind, kept apart for games against people and games with bots, update it after rated games and rank established ratings on a leaderboard.

## ADDED Requirements

### Requirement: Rating pools
The system SHALL keep one Glicko-2 rating per user, game kind and pool. A game with any bot seat SHALL count for the `Bots` pool and a game with only human seats for the `Humans` pool. A user without a stored rating SHALL be treated as 1500 with deviation 350 and volatility 0.06.

#### Scenario: Game against a bot
- **WHEN** a user finishes a rated Draft Chess game against an Easy bot
- **THEN** only the user's Draft Chess `Bots` rating changes

#### Scenario: Game between people
- **WHEN** two users finish a rated Alice Chess game
- **THEN** both users' Alice Chess `Humans` ratings change and no `Bots` rating does

### Requirement: Rating updates
The system SHALL update the rating of every human seat when a finished rated game is archived, in the same save as the game record. Each human SHALL be rated against the averaged rating and deviation of the opposing side's seats, scoring 1 for a win, 0.5 for a draw and 0 for a loss. Bots SHALL count as their approximate Elo with deviation 60 and SHALL never be rated.

#### Scenario: Winner and loser
- **WHEN** two players rated 1500 finish a rated game and White wins
- **THEN** White's rating rises, Black's falls by the same amount, and their win and loss counts go up by one

#### Scenario: Hand and Brain teams
- **WHEN** a team of 1600 and 1400 draws against a team of 1500 and 1500, all with deviation 80
- **THEN** the 1600 player loses points, the 1400 player gains points and the other team's ratings stay the same

#### Scenario: Bot service failure
- **WHEN** a game ends with reason `BotUnavailable`
- **THEN** no rating changes

### Requirement: Rating deviation
The system SHALL grow a rating's deviation by one Glicko-2 rating period for each day since that rating's last game, up to 350, before applying a new result, and SHALL never lower a deviation below 45. A rating with deviation above 110 SHALL be provisional and shown with a trailing `?`.

#### Scenario: New player
- **WHEN** a user has played one rated game in a pool
- **THEN** that rating is provisional

### Requirement: Leaderboard
The system SHALL serve `/leaderboard` to signed-in users. For a chosen game kind and pool it SHALL list at most 100 non-provisional ratings, highest first, with rank, display name, avatar, rating and games played, and SHALL show the viewer's own rating in that pool when they have one.

#### Scenario: Provisional players
- **WHEN** a user's only rating in a pool is provisional
- **THEN** the user is not listed on that leaderboard but sees their own rating above it

#### Scenario: Ranking
- **WHEN** two users have established ratings of 2150 and 1450 in the same game and pool
- **THEN** the 2150 player is ranked above the 1450 player
