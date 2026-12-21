# Tasks

## 1. Core

- [x] 1.1 Add `Glicko2` and `Glicko2Rating` in `ChessLab.Core/Ratings`; verify with `Glicko2Tests` (Glickman's example, draws, deviation floor, idle ageing, provisional threshold)
- [x] 1.2 Add `RatingPool` and `RatedGame` (pool of a game, which end reasons count, fixed bot ratings, team averages); verify with `RatedGameTests`
- [x] 1.3 Add `Room.IsRated`, `SetRated`, `MarkMatchmade` and `RatingDeltas`; verify with `RoomRatingTests`
- [x] 1.4 Add `MatchmakingQueue` and `MatchSeating`; verify with `MatchmakingQueueTests` and `MatchSeatingTests`

## 2. Data

- [x] 2.1 Add `PlayerRating` (unique per user, kind and pool), rating columns on `GameRecord` and `GameRecordPlayer`, and the `AddPlayerRatings` PostgreSQL migration
- [x] 2.2 Add `RatingService` (rate a game, a user's ratings, leaderboard)

## 3. Host

- [x] 3.1 Rate games in `GameArchive` in the same save as the record and store the deltas on the room; verify with `RatingHubTests`
- [x] 3.2 Add `RatingBoard` and put ratings, pool, rated flag and deltas in room DTOs
- [x] 3.3 Add the `Matchmaker` hosted service and hub methods; verify with `MatchmakingHubTests`

## 4. Browser client

- [x] 4.1 Add `/play` and `/leaderboard`, links from the home page
- [x] 4.2 Show ratings and deltas in the lobby, on game pages and in history; add the rated toggle to the lobby

## 5. Not covered by automated checks

- [ ] 5.1 End-to-end tests for `/play` and `/leaderboard` in `tests/ChessLab.E2E.Tests`
- [ ] 5.2 Apply the `AddPlayerRatings` migration to a PostgreSQL copy of production
