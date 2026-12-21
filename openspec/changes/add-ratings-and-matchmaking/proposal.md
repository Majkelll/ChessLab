# Proposal

## Why

Games end and nothing carries over: there is no way to tell how strong a player is, nothing to climb, and finding an opponent means sending a room code to someone you already know. Chess sites solve both with ratings and a seek queue. ChessLab needs the same, with the twist that its variants play very differently from each other and that many games are played against bots.

## What Changes

- Every signed-in user gets a Glicko-2 rating per game kind and per pool: one pool for games against people, one for games with any bot seat. Both start at 1500 with deviation 350; a rating with deviation above 110 is provisional and shown with a `?`.
- A finished rated game updates the ratings of every human seat when it is archived, in the same database save as the game record. Bots have fixed ratings (their approximate Elo, deviation 60). Hand and Brain players are rated against the opposing team's average. Games ended because the bot service was down never count.
- Rooms get a `Rated` setting the host can switch off while the room is unlocked (default on). Seats show each human's rating for the room's pool and, once the game is archived, the change.
- Game history records whether a game was rated, its pool, and each player's rating before the game and the change.
- New `/leaderboard` page: top 100 established ratings for a chosen game and pool, plus the viewer's own rating.
- New `/play` page and matchmaking: a player picks a game and one of nine time controls and joins a queue. Players in the same queue are paired by rating; the accepted gap starts at 100 points and grows 25 points a second up to 1000. Hand and Brain matches four players, teaming the strongest with the weakest. A match creates a rated, locked room, seats everyone with random colours, starts the clock and tells each player's connection to open the game.

## Capabilities

### New Capabilities
- `ratings`: rating pools, Glicko-2 updates, provisional ratings, the leaderboard.
- `matchmaking`: the queue, pairing rules, matched rooms.

### Modified Capabilities
- `rooms`: the `Rated` setting and ratings on seats.
- `game-history`: rated flag, pool and rating changes on history entries.

### Out of scope
- Separate ratings per time control (bullet, blitz, rapid). One rating per game kind and pool.
- Rating bots from results; bot ratings stay fixed.
- Matchmaking against bots, challenges to a named player, and rematch offers.
- Abort rules for games that end after zero or one move (they are rated like any other).
- Fair-play checks and rating floors.

## Impact

- `src/ChessLab.Core`: `Ratings/` (Glicko-2, pools, rated game rules), `Matchmaking/` (queue, seating), `Room.IsRated`, `Room.IsMatchmade`, rating deltas, new DTOs.
- `src/ChessLab.Data`: `PlayerRating` entity, rating columns on `GameRecord` and `GameRecordPlayer`, `RatingService`, migration `AddPlayerRatings`.
- `src/ChessLab.Web`: `RatingBoard` cache, `GameArchive` rates games, `Matchmaker` hosted service, hub methods `SetRated`, `GetMyRatings`, `GetLeaderboard`, `JoinMatchmaking`, `LeaveMatchmaking`, `GetMatchmakingStatus`, events `MatchFound` and `MatchmakingStatus`.
- `src/ChessLab.Web.Client`: `/play`, `/leaderboard`, ratings in the lobby, game pages and history.
- Matchmaking queues live in server memory, like rooms, and are lost on restart.
