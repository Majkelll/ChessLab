# Spec Delta

## MODIFIED Requirements

### Requirement: Optional configuration
The system SHALL read `Bots:StockfishPath` (default `stockfish`), `Game:InitialClockSeconds` (default 600), `Game:ClockIncrementSeconds` (default 0), `E2E_TEST_AUTH` (default false, honoured only in the Development environment), `Authentication:Lichess:ClientId` (default `chess.games.witko.net`), and `Authentication:Twitch:ClientId` with `Authentication:Twitch:ClientSecret` (no default; Twitch sign-in is offered only when both are set and not blank).

#### Scenario: Defaults
- **WHEN** none of the optional keys is set
- **THEN** new rooms get a 600 second clock with no increment, bots look for `stockfish` on `PATH`, and the test sign-in endpoint is not mapped
- **AND** Lichess sign-in uses client id `chess.games.witko.net` and Twitch sign-in is not offered

#### Scenario: Only one Twitch key set
- **WHEN** `Authentication:Twitch:ClientId` is set and `Authentication:Twitch:ClientSecret` is blank
- **THEN** the host starts and Twitch sign-in is not offered

#### Scenario: Compose with Twitch credentials
- **WHEN** `docker compose up --build` is run with `TWITCH_CLIENT_ID` and `TWITCH_CLIENT_SECRET` set
- **THEN** the application offers Twitch sign-in

#### Scenario: Compose without Twitch credentials
- **WHEN** `TWITCH_CLIENT_ID` or `TWITCH_CLIENT_SECRET` is not set
- **THEN** compose starts the application without Twitch sign-in

### Requirement: Persisted data model
The system SHALL persist users, the external logins of each user, finished game records, the players of each record, and ASP.NET data protection keys. Game records SHALL be indexed by finish time and player rows by user. Text columns SHALL be limited to 16 characters for room code, seat role, bot difficulty and login provider, 32 for game kind and end reason, 8 for winner and side, and 128 for player display name.

#### Scenario: User uniqueness
- **WHEN** two logins would share a provider and provider account identifier
- **THEN** the database rejects the second through a unique index

#### Scenario: One login per provider per user
- **WHEN** a user would get a second login from the same provider
- **THEN** the database rejects it through a unique index

#### Scenario: Existing Google users after the upgrade
- **WHEN** PostgreSQL migrations are applied to a database whose users were created by Google sign-in
- **THEN** every user keeps their identifier, display name, avatar and game history
- **AND** every user has their Google login, with its subject identifier and email, as their primary login

#### Scenario: Game record uniqueness
- **WHEN** two game records would share a room code
- **THEN** the database rejects the second through a unique index

#### Scenario: Deleting a game record
- **WHEN** a game record is deleted
- **THEN** its player rows are deleted with it

#### Scenario: Deleting a user
- **WHEN** a user is deleted
- **THEN** their logins are deleted with it

#### Scenario: Enum storage
- **WHEN** a game record or player row is stored
- **THEN** game kind, end reason, winner, side, seat role and bot difficulty are stored as text
