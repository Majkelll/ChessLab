using ChessLab.Core.Chess;
using ChessLab.Core.Contracts;
using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;
using Microsoft.EntityFrameworkCore;

namespace ChessLab.Data;

public class RatingService(ChessLabDbContext db)
{
    public const int LeaderboardSize = 100;

    public async Task<IReadOnlyList<PlayerRatingDto>> ForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var ratings = await db.PlayerRatings.AsNoTracking().Where(r => r.UserId == userId).ToListAsync(ct);
        return ratings.OrderBy(r => r.Kind).ThenBy(r => r.Pool).Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyDictionary<RatingPool, Glicko2Rating>> CurrentAsync(Guid userId, GameKind kind,
        CancellationToken ct = default)
    {
        var ratings = await db.PlayerRatings.AsNoTracking()
            .Where(r => r.UserId == userId && r.Kind == kind)
            .ToListAsync(ct);
        return ratings.ToDictionary(r => r.Pool, r => r.Glicko);
    }

    public async Task<LeaderboardDto> LeaderboardAsync(GameKind kind, RatingPool pool, Guid? viewer,
        CancellationToken ct = default)
    {
        var rows = await db.PlayerRatings.AsNoTracking()
            .Where(r => r.Kind == kind && r.Pool == pool && r.Deviation <= Glicko2Rating.ProvisionalDeviation)
            .OrderByDescending(r => r.Rating)
            .ThenByDescending(r => r.Games)
            .Take(LeaderboardSize)
            .Join(db.Users, r => r.UserId, u => u.Id, (r, u) => new { r.UserId, u.DisplayName, u.AvatarUrl, r.Rating, r.Deviation, r.Games })
            .ToListAsync(ct);

        var entries = rows
            .OrderByDescending(row => row.Rating)
            .ThenByDescending(row => row.Games)
            .Select((row, index) => new LeaderboardEntryDto(index + 1, row.UserId, row.DisplayName, row.AvatarUrl,
                Rounded(row.Rating), Rounded(row.Deviation), row.Games))
            .ToArray();

        PlayerRatingDto? mine = null;
        if (viewer is { } userId &&
            await db.PlayerRatings.AsNoTracking().SingleOrDefaultAsync(r => r.UserId == userId && r.Kind == kind && r.Pool == pool, ct) is { } own)
            mine = ToDto(own);

        return new LeaderboardDto(kind, pool, entries, mine);
    }

    public async Task<IReadOnlyList<RatingChange>> RateAsync(GameRecord record, IReadOnlyList<KeyValuePair<SeatId, SeatOccupant>> seats,
        DateTimeOffset now, CancellationToken ct = default)
    {
        var pool = RatedGame.PoolOf(seats.Select(seat => seat.Value));
        var humans = seats.Where(seat => seat.Value.Kind == OccupantKind.Human).Select(seat => seat.Value.UserId!.Value).Distinct().ToArray();
        var stored = await db.PlayerRatings
            .Where(r => r.Kind == record.Kind && r.Pool == pool && humans.Contains(r.UserId))
            .ToDictionaryAsync(r => r.UserId, ct);

        foreach (var userId in humans.Where(id => !stored.ContainsKey(id)))
        {
            var created = new PlayerRating { Id = Guid.NewGuid(), UserId = userId, Kind = record.Kind, Pool = pool };
            db.PlayerRatings.Add(created);
            stored[userId] = created;
        }

        var ratedSeats = seats.Select(seat => new RatedSeat(seat.Key, seat.Value, seat.Value.Kind switch
        {
            OccupantKind.Human => Aged(stored[seat.Value.UserId!.Value], now),
            _ => RatedGame.BotRating(seat.Value.Difficulty!.Value),
        })).ToArray();

        var changes = RatedGame.Rate(ratedSeats, record.Winner);
        foreach (var change in changes)
        {
            Apply(stored[change.UserId], change.After, ScoreOf(change.Seat.Side, record.Winner), now);
            if (record.Players.SingleOrDefault(p => p.Side == change.Seat.Side && p.Role == change.Seat.Role) is { } player)
            {
                player.RatingBefore = Rounded(change.Before.Rating);
                player.RatingDelta = change.Delta;
            }
        }

        record.IsRated = true;
        record.RatingPool = pool;
        return changes;
    }

    private static Glicko2Rating Aged(PlayerRating rating, DateTimeOffset now) =>
        rating.LastPlayedAt is { } last
            ? Glicko2.AgeDeviation(rating.Glicko, (now - last).TotalDays)
            : rating.Glicko;

    private static void Apply(PlayerRating rating, Glicko2Rating after, GameOutcome outcome, DateTimeOffset now)
    {
        rating.Rating = after.Rating;
        rating.Deviation = after.Deviation;
        rating.Volatility = after.Volatility;
        rating.Games++;
        rating.LastPlayedAt = now;
        switch (outcome)
        {
            case GameOutcome.Win: rating.Wins++; break;
            case GameOutcome.Loss: rating.Losses++; break;
            default: rating.Draws++; break;
        }
    }

    private static GameOutcome ScoreOf(Side side, Side? winner) =>
        winner is null ? GameOutcome.Draw : winner == side ? GameOutcome.Win : GameOutcome.Loss;

    private static int Rounded(double value) => (int)Math.Round(value);

    private static PlayerRatingDto ToDto(PlayerRating rating) => new(
        rating.Kind, rating.Pool, Rounded(rating.Rating), Rounded(rating.Deviation), rating.Glicko.IsProvisional,
        rating.Games, rating.Wins, rating.Losses, rating.Draws);

    private enum GameOutcome
    {
        Win,
        Loss,
        Draw,
    }
}
