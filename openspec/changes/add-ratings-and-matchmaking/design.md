# Design

## Decisions

### Glicko-2, one game per rating period
Ratings use Glicko-2 (tau 0.75) and are updated after every game, the way Lichess does it. Between games the deviation grows by one rating period per idle day, capped at 350, so a returning player moves quickly again. Deviation never drops below 45. The maths lives in `ChessLab.Core/Ratings` with no dependencies, tested against Glickman's worked example.

### Pools
A game with any bot seat goes to the `Bots` pool, otherwise `Humans`. Beating a bot must not inflate a rating used to pair people, and a game against an Expert bot says little about play against people. Bots use their approximate Elo as a fixed rating with deviation 60.

### Teams
Each human is rated against one opponent whose rating and deviation are the averages of the other side's seats. Team mates do not affect each other's change.

### Where ratings are written
`GameArchive` already runs once per finished game. It now loads the players' rating rows, computes the changes and saves them in the same `SaveChanges` as the game record, so a game is either archived and rated or neither. A semaphore serialises archiving so two games finishing together cannot both read the same rating row. The app runs as a single instance, so an in-process lock is enough.

### Who sees ratings
Ratings are public: every viewer of a room sees every seated human's rating for the room's pool. Room DTOs are built under the session lock where no database call is allowed, so `RatingBoard` keeps an in-memory copy filled when a user claims a seat or joins a room and updated after each rated game.

### Matchmaking
`MatchmakingQueue` (Core) holds one ticket per user, keyed by game kind and time control. A one-second `Matchmaker` tick sorts each queue by rating and takes neighbouring groups of 2 (or 4 for Hand and Brain) whose spread fits inside every member's current range. Tickets die with their connection. A matched room is created with the first player as host, marked matchmade (always rated, cannot be made casual) and started at once; the players' pages navigate there on `MatchFound`.

## Risks

- Ratings shown in a room come from the cache and can be stale if the database is changed by hand while the server runs.
- A player who leaves `/play` without the page disposing (closed tab) keeps a ticket until the connection drops.
