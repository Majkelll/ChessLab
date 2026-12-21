using ChessLab.Core.Chess;
using ChessLab.Core.Contracts;
using ChessLab.Core.Matchmaking;
using ChessLab.Core.Rooms;

namespace ChessLab.Core.Tests.Matchmaking;

public class MatchSeatingTests
{
    private static MatchTicket Ticket(int rating) =>
        new(Guid.NewGuid(), $"p{rating}", "c", GameKind.HandAndBrain, new TimeControl(300, 0), rating, DateTimeOffset.UnixEpoch);

    [Fact]
    public void Assign_TwoPlayers_TakeOppositePlayerSeats()
    {
        var match = new Match(GameKind.CardChess, new TimeControl(300, 0), [Ticket(1500), Ticket(1550)]);

        var seats = MatchSeating.Assign(match, new Random(1));

        Assert.Contains(seats, s => s.Seat == new SeatId(Side.White, SeatRole.Player));
        Assert.Contains(seats, s => s.Seat == new SeatId(Side.Black, SeatRole.Player));
        Assert.Equal(2, seats.Select(s => s.Player.UserId).Distinct().Count());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Assign_FourPlayers_TeamsTheStrongestWithTheWeakest(int seed)
    {
        var weakest = Ticket(1200);
        var strongest = Ticket(1800);
        var match = new Match(GameKind.HandAndBrain, new TimeControl(300, 0), [Ticket(1500), strongest, weakest, Ticket(1450)]);

        var seats = MatchSeating.Assign(match, new Random(seed));

        Assert.Equal(4, seats.Select(s => s.Seat).Distinct().Count());
        var sideOfWeakest = seats.Single(s => s.Player == weakest).Seat.Side;
        var sideOfStrongest = seats.Single(s => s.Player == strongest).Seat.Side;
        Assert.Equal(sideOfWeakest, sideOfStrongest);
    }
}
