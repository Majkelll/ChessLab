using ChessLab.Core.Chess;
using ChessLab.Core.Rooms;

namespace ChessLab.Core.Tests.Rooms;

public class RoomRatingTests
{
    private static readonly SeatId White = new(Side.White, SeatRole.Player);
    private static readonly SeatId Black = new(Side.Black, SeatRole.Player);

    private static Room FullCardChessRoom()
    {
        var room = new Room("ABCDEF", Guid.NewGuid(), GameKind.CardChess);
        room.ClaimSeat(White, Guid.NewGuid(), "a");
        room.ClaimSeat(Black, Guid.NewGuid(), "b");
        return room;
    }

    [Fact]
    public void NewRoom_IsRatedAndNotMatchmade()
    {
        var room = new Room("ABCDEF", Guid.NewGuid());

        Assert.True(room.IsRated);
        Assert.False(room.IsMatchmade);
    }

    [Fact]
    public void SetRated_False_MakesTheGameCasual()
    {
        var room = new Room("ABCDEF", Guid.NewGuid());

        room.SetRated(false);

        Assert.False(room.IsRated);
    }

    [Fact]
    public void SetRated_AfterLock_IsRejected()
    {
        var room = FullCardChessRoom();
        room.Lock();

        var ex = Assert.Throws<InvalidOperationException>(() => room.SetRated(false));

        Assert.Equal("The room is locked because the game has already started.", ex.Message);
    }

    [Fact]
    public void MatchmadeRoom_CannotBeMadeCasual()
    {
        var room = new Room("ABCDEF", Guid.NewGuid());
        room.SetRated(false);

        room.MarkMatchmade();
        var ex = Assert.Throws<InvalidOperationException>(() => room.SetRated(false));

        Assert.True(room.IsRated);
        Assert.Equal("Matchmade games are always rated.", ex.Message);
    }

    [Fact]
    public void RecordRatingDeltas_WorksOnALockedRoom()
    {
        var room = FullCardChessRoom();
        room.Lock();

        room.RecordRatingDeltas([KeyValuePair.Create(White, 8), KeyValuePair.Create(Black, -8)]);

        Assert.Equal(8, room.RatingDeltas[White]);
        Assert.Equal(-8, room.RatingDeltas[Black]);
    }
}
