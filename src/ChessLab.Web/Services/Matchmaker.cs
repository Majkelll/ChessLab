using ChessLab.Core.Contracts;
using ChessLab.Core.Matchmaking;
using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;
using ChessLab.Web.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace ChessLab.Web.Services;

public sealed class Matchmaker(
    RoomRegistry registry,
    RatingBoard ratings,
    IServiceScopeFactory scopeFactory,
    IHubContext<GameHub> hub,
    TimeProvider time,
    ILogger<Matchmaker> logger) : BackgroundService
{
    public const string MatchFound = "MatchFound";
    public const string StatusChanged = "MatchmakingStatus";

    private readonly MatchmakingQueue queue = new();

    public async Task<MatchmakingStatusDto> JoinAsync(Guid userId, string displayName, string connectionId, GameKind kind,
        TimeControl timeControl)
    {
        if (!TimeControl.Presets.Contains(timeControl))
            throw new HubException("Pick one of the offered time controls.");
        if (registry.HasUnfinishedGameFor(userId))
            throw new HubException("Finish your current game before looking for a new one.");

        await ratings.EnsureLoadedAsync(userId, kind);
        var rating = (int)Math.Round(ratings.RatingOf(userId, kind, RatingPool.Humans).Rating);
        queue.Enqueue(new MatchTicket(userId, displayName, connectionId, kind, timeControl, rating, time.GetUtcNow()));
        return StatusOf(userId);
    }

    public void Leave(Guid userId) => queue.Remove(userId);

    public void ConnectionClosed(string connectionId) => queue.RemoveConnection(connectionId);

    public MatchmakingStatusDto StatusOf(Guid userId)
    {
        if (queue.Find(userId) is not { } ticket)
            return new MatchmakingStatusDto(false, null, null, 0, 0, 0, 0);

        var waited = time.GetUtcNow() - ticket.JoinedAt;
        return new MatchmakingStatusDto(true, ticket.Kind, ticket.TimeControl, ticket.Rating, (int)waited.TotalSeconds,
            MatchmakingQueue.RangeAfter(waited), queue.CountWaitingFor(ticket.Kind, ticket.TimeControl));
    }

    public async Task TickAsync(CancellationToken ct = default)
    {
        foreach (var match in queue.TakeMatches(time.GetUtcNow()))
            await StartAsync(match, ct);

        foreach (var ticket in queue.Waiting())
            await hub.Clients.Client(ticket.ConnectionId).SendAsync(StatusChanged, StatusOf(ticket.UserId), ct);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await TickAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Matchmaking tick failed.");
            }
        }
    }

    private async Task StartAsync(Match match, CancellationToken ct)
    {
        var seating = MatchSeating.Assign(match, Random.Shared);
        var session = await CreateRoomAsync(match.Kind, seating[0].Player.UserId);
        var initial = TimeSpan.FromSeconds(match.TimeControl.InitialSeconds);
        var increment = TimeSpan.FromSeconds(match.TimeControl.IncrementSeconds);

        lock (session)
        {
            session.Room.SetClockSettings(initial, increment);
            session.Room.MarkMatchmade();
            foreach (var (seat, player) in seating)
                session.Room.ClaimSeat(seat, player.UserId, player.DisplayName);
            session.Start(initial, increment, time.GetUtcNow());
        }

        var found = new MatchFoundDto(session.Room.Code, match.Kind);
        await Task.WhenAll(match.Players.Select(player =>
            hub.Clients.Client(player.ConnectionId).SendAsync(MatchFound, found, ct)));
    }

    private async Task<IRoomSession> CreateRoomAsync(GameKind kind, Guid hostUserId)
    {
        while (true)
        {
            var session = registry.CreateRoom(kind, hostUserId);
            using var scope = scopeFactory.CreateScope();
            var history = scope.ServiceProvider.GetRequiredService<GameHistoryService>();
            if (!await history.HasRecordForRoomCodeAsync(session.Room.Code))
                return session;

            registry.Remove(session.Room.Code);
        }
    }
}
