using ChessLab.Core.Contracts;
using ChessLab.Core.Matchmaking;
using ChessLab.Core.Rooms;

namespace ChessLab.Core.Tests.Matchmaking;

public class MatchmakingQueueTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeControl Blitz = new(300, 0);
    private static readonly TimeControl Rapid = new(600, 0);

    private static MatchTicket Ticket(int rating, GameKind kind = GameKind.CardChess, TimeControl? clock = null,
        DateTimeOffset? joinedAt = null) =>
        new(Guid.NewGuid(), $"p{rating}", $"c{Guid.NewGuid():N}", kind, clock ?? Blitz, rating, joinedAt ?? Start);

    [Fact]
    public void RangeAfter_StartsAt100_Grows25PerSecond_StopsAt1000()
    {
        Assert.Equal(100, MatchmakingQueue.RangeAfter(TimeSpan.Zero));
        Assert.Equal(350, MatchmakingQueue.RangeAfter(TimeSpan.FromSeconds(10)));
        Assert.Equal(1000, MatchmakingQueue.RangeAfter(TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void TakeMatches_PairsTwoCloseRatingsAtOnce()
    {
        var queue = new MatchmakingQueue();
        queue.Enqueue(Ticket(1500));
        queue.Enqueue(Ticket(1580));

        var match = Assert.Single(queue.TakeMatches(Start));

        Assert.Equal(2, match.Players.Count);
        Assert.Empty(queue.Waiting());
    }

    [Fact]
    public void TakeMatches_WaitsUntilTheRangeCoversAWideGap()
    {
        var queue = new MatchmakingQueue();
        queue.Enqueue(Ticket(1200));
        queue.Enqueue(Ticket(1600));

        Assert.Empty(queue.TakeMatches(Start));
        Assert.Empty(queue.TakeMatches(Start.AddSeconds(11)));
        Assert.Single(queue.TakeMatches(Start.AddSeconds(12)));
    }

    [Fact]
    public void TakeMatches_TheNewestPlayersRangeLimitsTheGap()
    {
        var queue = new MatchmakingQueue();
        queue.Enqueue(Ticket(1200, joinedAt: Start.AddSeconds(-60)));
        queue.Enqueue(Ticket(1600, joinedAt: Start));

        Assert.Empty(queue.TakeMatches(Start));
    }

    [Fact]
    public void TakeMatches_NeverMixesGamesOrClocks()
    {
        var queue = new MatchmakingQueue();
        queue.Enqueue(Ticket(1500, GameKind.CardChess, Blitz));
        queue.Enqueue(Ticket(1500, GameKind.AliceChess, Blitz));
        queue.Enqueue(Ticket(1500, GameKind.CardChess, Rapid));

        Assert.Empty(queue.TakeMatches(Start.AddMinutes(5)));
        Assert.Equal(3, queue.Waiting().Count);
    }

    [Fact]
    public void TakeMatches_PairsNeighboursByRating()
    {
        var queue = new MatchmakingQueue();
        var low = Ticket(1000);
        var lowish = Ticket(1050);
        var high = Ticket(2000);
        var highish = Ticket(2040);
        foreach (var ticket in new[] { high, low, highish, lowish })
            queue.Enqueue(ticket);

        var matches = queue.TakeMatches(Start);

        Assert.Equal(2, matches.Count);
        Assert.Contains(matches, m => m.Players.Contains(low) && m.Players.Contains(lowish));
        Assert.Contains(matches, m => m.Players.Contains(high) && m.Players.Contains(highish));
    }

    [Fact]
    public void TakeMatches_HandAndBrainNeedsFourPlayers()
    {
        var queue = new MatchmakingQueue();
        for (var i = 0; i < 3; i++)
            queue.Enqueue(Ticket(1500 + i, GameKind.HandAndBrain));

        Assert.Empty(queue.TakeMatches(Start));

        queue.Enqueue(Ticket(1510, GameKind.HandAndBrain));
        var match = Assert.Single(queue.TakeMatches(Start));
        Assert.Equal(4, match.Players.Count);
    }

    [Fact]
    public void Enqueue_SameUserTwice_KeepsOnlyTheLatestTicket()
    {
        var queue = new MatchmakingQueue();
        var first = Ticket(1500);
        queue.Enqueue(first);
        queue.Enqueue(first with { Kind = GameKind.AliceChess });

        var waiting = Assert.Single(queue.Waiting());
        Assert.Equal(GameKind.AliceChess, waiting.Kind);
    }

    [Fact]
    public void RemoveConnection_DropsThatConnectionsTicket()
    {
        var queue = new MatchmakingQueue();
        var ticket = Ticket(1500);
        queue.Enqueue(ticket);
        queue.Enqueue(Ticket(1500));

        queue.RemoveConnection(ticket.ConnectionId);

        Assert.Null(queue.Find(ticket.UserId));
        Assert.Single(queue.Waiting());
    }
}
