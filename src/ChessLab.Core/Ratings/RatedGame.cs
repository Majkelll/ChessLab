using ChessLab.Core.Chess;
using ChessLab.Core.Rooms;

namespace ChessLab.Core.Ratings;

public readonly record struct RatedSeat(SeatId Seat, SeatOccupant Occupant, Glicko2Rating Rating);

public readonly record struct RatingChange(SeatId Seat, Guid UserId, Glicko2Rating Before, Glicko2Rating After)
{
    public int Delta => (int)Math.Round(After.Rating) - (int)Math.Round(Before.Rating);
}

public static class RatedGame
{
    public const double BotDeviation = 60;

    public static RatingPool PoolOf(IEnumerable<SeatOccupant> occupants) =>
        occupants.Any(occupant => occupant.Kind == OccupantKind.Bot) ? RatingPool.Bots : RatingPool.Humans;

    public static bool CountsFor(GameEndResult result) => result.Reason != GameEndReason.BotUnavailable;

    public static Glicko2Rating BotRating(BotDifficulty difficulty) =>
        new(BotDifficultyElo.Approximate(difficulty), BotDeviation, Glicko2Rating.DefaultVolatility);

    public static IReadOnlyList<RatingChange> Rate(IReadOnlyList<RatedSeat> seats, Side? winner)
    {
        var changes = new List<RatingChange>();

        foreach (var seat in seats.Where(seat => seat.Occupant.Kind == OccupantKind.Human))
        {
            var opponents = seats.Where(other => other.Seat.Side != seat.Seat.Side).ToArray();
            if (opponents.Length == 0)
                continue;

            var opponent = new Glicko2Opponent(
                opponents.Average(other => other.Rating.Rating),
                opponents.Average(other => other.Rating.Deviation),
                ScoreFor(seat.Seat.Side, winner));

            var after = Glicko2.Update(seat.Rating, [opponent]);
            changes.Add(new RatingChange(seat.Seat, seat.Occupant.UserId!.Value, seat.Rating, after));
        }

        return changes;
    }

    private static double ScoreFor(Side side, Side? winner) =>
        winner is null ? 0.5 : winner == side ? 1 : 0;
}
