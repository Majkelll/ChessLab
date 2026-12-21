using ChessLab.Core.Contracts;
using ChessLab.Core.Rooms;

namespace ChessLab.Core.Matchmaking;

public sealed record MatchTicket(
    Guid UserId,
    string DisplayName,
    string ConnectionId,
    GameKind Kind,
    TimeControl TimeControl,
    int Rating,
    DateTimeOffset JoinedAt);

public sealed record Match(GameKind Kind, TimeControl TimeControl, IReadOnlyList<MatchTicket> Players);

public sealed class MatchmakingQueue
{
    public const int InitialRange = 100;
    public const int RangeGrowthPerSecond = 25;
    public const int MaximumRange = 1000;

    private readonly Dictionary<Guid, MatchTicket> tickets = [];
    private readonly Lock gate = new();

    public static int PlayersPerGame(GameKind kind) => kind is GameKind.HandAndBrain ? 4 : 2;

    public static int RangeAfter(TimeSpan waited) =>
        (int)Math.Min(MaximumRange, InitialRange + RangeGrowthPerSecond * Math.Max(0, waited.TotalSeconds));

    public void Enqueue(MatchTicket ticket)
    {
        lock (gate)
            tickets[ticket.UserId] = ticket;
    }

    public bool Remove(Guid userId)
    {
        lock (gate)
            return tickets.Remove(userId);
    }

    public IReadOnlyList<MatchTicket> RemoveConnection(string connectionId)
    {
        lock (gate)
        {
            var dropped = tickets.Values.Where(ticket => ticket.ConnectionId == connectionId).ToArray();
            foreach (var ticket in dropped)
                tickets.Remove(ticket.UserId);
            return dropped;
        }
    }

    public MatchTicket? Find(Guid userId)
    {
        lock (gate)
            return tickets.GetValueOrDefault(userId);
    }

    public IReadOnlyList<MatchTicket> Waiting()
    {
        lock (gate)
            return [.. tickets.Values];
    }

    public int CountWaitingFor(GameKind kind, TimeControl timeControl)
    {
        lock (gate)
            return tickets.Values.Count(ticket => ticket.Kind == kind && ticket.TimeControl == timeControl);
    }

    public IReadOnlyList<Match> TakeMatches(DateTimeOffset now)
    {
        lock (gate)
        {
            var matches = tickets.Values
                .GroupBy(ticket => (ticket.Kind, ticket.TimeControl))
                .SelectMany(queue => MatchesIn(queue.Key.Kind, queue.Key.TimeControl, queue, now))
                .ToArray();

            foreach (var player in matches.SelectMany(match => match.Players))
                tickets.Remove(player.UserId);

            return matches;
        }
    }

    private static IEnumerable<Match> MatchesIn(GameKind kind, TimeControl timeControl, IEnumerable<MatchTicket> queue,
        DateTimeOffset now)
    {
        var size = PlayersPerGame(kind);
        var sorted = queue.OrderBy(ticket => ticket.Rating).ThenBy(ticket => ticket.JoinedAt).ToArray();
        var index = 0;

        while (index + size <= sorted.Length)
        {
            var group = sorted[index..(index + size)];
            if (FitTogether(group, now))
            {
                yield return new Match(kind, timeControl, group);
                index += size;
            }
            else
            {
                index++;
            }
        }
    }

    private static bool FitTogether(IReadOnlyList<MatchTicket> group, DateTimeOffset now)
    {
        var spread = group[^1].Rating - group[0].Rating;
        return group.All(ticket => spread <= RangeAfter(now - ticket.JoinedAt));
    }
}
