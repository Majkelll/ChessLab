using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;

namespace ChessLab.Data;

public class PlayerRating
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public GameKind Kind { get; set; }
    public RatingPool Pool { get; set; }
    public double Rating { get; set; } = Glicko2Rating.DefaultRating;
    public double Deviation { get; set; } = Glicko2Rating.DefaultDeviation;
    public double Volatility { get; set; } = Glicko2Rating.DefaultVolatility;
    public int Games { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Draws { get; set; }
    public DateTimeOffset? LastPlayedAt { get; set; }

    public Glicko2Rating Glicko => new(Rating, Deviation, Volatility);
}
