using ChessLab.Core.Ratings;

namespace ChessLab.Core.Tests.Ratings;

public class Glicko2Tests
{
    [Fact]
    public void Update_MatchesGlickmansWorkedExample()
    {
        var player = new Glicko2Rating(1500, 200, 0.06);

        var updated = Glicko2.Update(player,
        [
            new Glicko2Opponent(1400, 30, 1),
            new Glicko2Opponent(1550, 100, 0),
            new Glicko2Opponent(1700, 300, 0),
        ]);

        Assert.Equal(1464.06, updated.Rating, 0.5);
        Assert.Equal(151.52, updated.Deviation, 0.5);
        Assert.Equal(0.06, updated.Volatility, 0.001);
    }

    [Fact]
    public void Update_WinAgainstEqualOpponent_RaisesRatingAndShrinksDeviation()
    {
        var updated = Glicko2.Update(Glicko2Rating.Initial, [new Glicko2Opponent(1500, 350, 1)]);

        Assert.True(updated.Rating > 1500);
        Assert.True(updated.Deviation < 350);
    }

    [Fact]
    public void Update_DrawAgainstEqualOpponent_KeepsRating()
    {
        var updated = Glicko2.Update(Glicko2Rating.Initial, [new Glicko2Opponent(1500, 350, 0.5)]);

        Assert.Equal(1500, updated.Rating, 0.001);
    }

    [Fact]
    public void Update_WithNoResults_ReturnsThePlayerUnchanged()
    {
        var player = new Glicko2Rating(1720, 80, 0.06);

        Assert.Equal(player, Glicko2.Update(player, []));
    }

    [Fact]
    public void Update_NeverDropsDeviationBelowTheFloor()
    {
        var player = new Glicko2Rating(1500, 50, 0.06);
        var results = Enumerable.Range(0, 200).Select(i => new Glicko2Opponent(1500, 45, i % 2)).ToArray();

        var updated = Glicko2.Update(player, results);

        Assert.Equal(Glicko2Rating.MinimumDeviation, updated.Deviation);
    }

    [Fact]
    public void AgeDeviation_GrowsWithIdleTimeAndStopsAtTheDefault()
    {
        var player = new Glicko2Rating(1800, 60, 0.06);

        var month = Glicko2.AgeDeviation(player, 30);
        var decades = Glicko2.AgeDeviation(player, 100_000);

        Assert.True(month.Deviation > 60);
        Assert.Equal(Glicko2Rating.DefaultDeviation, decades.Deviation);
        Assert.Equal(1800, month.Rating);
    }

    [Theory]
    [InlineData(350, true)]
    [InlineData(111, true)]
    [InlineData(110, false)]
    [InlineData(60, false)]
    public void IsProvisional_AboveDeviation110(double deviation, bool provisional)
    {
        Assert.Equal(provisional, new Glicko2Rating(1500, deviation, 0.06).IsProvisional);
    }
}
