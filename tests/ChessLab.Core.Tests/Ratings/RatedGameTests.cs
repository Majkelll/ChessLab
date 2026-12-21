using ChessLab.Core.Chess;
using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;

namespace ChessLab.Core.Tests.Ratings;

public class RatedGameTests
{
    private static readonly SeatId White = new(Side.White, SeatRole.Player);
    private static readonly SeatId Black = new(Side.Black, SeatRole.Player);

    private static RatedSeat Human(SeatId seat, double rating = 1500, double deviation = 350) =>
        new(seat, SeatOccupant.Human(Guid.NewGuid(), seat.ToString()), new Glicko2Rating(rating, deviation, 0.06));

    private static RatedSeat Bot(SeatId seat, BotDifficulty difficulty) =>
        new(seat, SeatOccupant.Bot(difficulty), RatedGame.BotRating(difficulty));

    [Fact]
    public void PoolOf_OnlyHumans_IsHumans()
    {
        var occupants = new[] { SeatOccupant.Human(Guid.NewGuid(), "a"), SeatOccupant.Human(Guid.NewGuid(), "b") };

        Assert.Equal(RatingPool.Humans, RatedGame.PoolOf(occupants));
    }

    [Fact]
    public void PoolOf_AnyBot_IsBots()
    {
        var occupants = new[] { SeatOccupant.Human(Guid.NewGuid(), "a"), SeatOccupant.Bot(BotDifficulty.Easy) };

        Assert.Equal(RatingPool.Bots, RatedGame.PoolOf(occupants));
    }

    [Theory]
    [InlineData(GameEndReason.BotUnavailable, false)]
    [InlineData(GameEndReason.Resignation, true)]
    [InlineData(GameEndReason.Timeout, true)]
    [InlineData(GameEndReason.Stalemate, true)]
    public void CountsFor_SkipsOnlyGamesEndedByTheBotService(GameEndReason reason, bool counts)
    {
        Assert.Equal(counts, RatedGame.CountsFor(new GameEndResult(reason, null)));
    }

    [Fact]
    public void BotRating_UsesTheApproximateEloWithALowDeviation()
    {
        var rating = RatedGame.BotRating(BotDifficulty.Hard);

        Assert.Equal(2100, rating.Rating);
        Assert.Equal(RatedGame.BotDeviation, rating.Deviation);
    }

    [Fact]
    public void Rate_WinnerGainsWhatTheLoserLosesBetweenEqualPlayers()
    {
        var changes = RatedGame.Rate([Human(White), Human(Black)], Side.White);

        var white = changes.Single(c => c.Seat == White);
        var black = changes.Single(c => c.Seat == Black);
        Assert.True(white.Delta > 0);
        Assert.Equal(-white.Delta, black.Delta);
    }

    [Fact]
    public void Rate_RatesOnlyHumansAgainstAFixedBot()
    {
        var changes = RatedGame.Rate([Human(White), Bot(Black, BotDifficulty.Easy)], Side.Black);

        var only = Assert.Single(changes);
        Assert.Equal(White, only.Seat);
        Assert.True(only.Delta < 0);
    }

    [Fact]
    public void Rate_BeatingAStrongerBotGainsMoreThanBeatingAWeakerOne()
    {
        var easy = RatedGame.Rate([Human(White), Bot(Black, BotDifficulty.Easy)], Side.White).Single();
        var hard = RatedGame.Rate([Human(White), Bot(Black, BotDifficulty.Hard)], Side.White).Single();

        Assert.True(hard.Delta > easy.Delta);
    }

    [Fact]
    public void Rate_HandAndBrainRatesEveryHumanAgainstTheOpposingTeamAverage()
    {
        var seats = new[]
        {
            Human(new SeatId(Side.White, SeatRole.Brain), 1600, 80),
            Human(new SeatId(Side.White, SeatRole.Hand), 1400, 80),
            Human(new SeatId(Side.Black, SeatRole.Brain), 1500, 80),
            Human(new SeatId(Side.Black, SeatRole.Hand), 1500, 80),
        };

        var changes = RatedGame.Rate(seats, null);

        Assert.Equal(4, changes.Count);
        Assert.True(changes.Single(c => c.Seat.Side == Side.White && c.Seat.Role == SeatRole.Brain).Delta < 0);
        Assert.True(changes.Single(c => c.Seat.Side == Side.White && c.Seat.Role == SeatRole.Hand).Delta > 0);
        Assert.All(changes.Where(c => c.Seat.Side == Side.Black), c => Assert.Equal(0, c.Delta));
    }
}
