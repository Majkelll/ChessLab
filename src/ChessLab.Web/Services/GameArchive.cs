using ChessLab.Core.Chess;
using System.Collections.Concurrent;
using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;
using ChessLab.Data;
using Microsoft.EntityFrameworkCore;

namespace ChessLab.Web.Services;

public sealed class GameArchive(IServiceScopeFactory scopeFactory, RatingBoard ratingBoard, TimeProvider time,
    ILogger<GameArchive> logger)
{
    private readonly ConcurrentDictionary<string, byte> archived = new();
    private readonly SemaphoreSlim ratingGate = new(1, 1);

    public async Task RecordIfFinishedAsync(IRoomSession session)
    {
        if (SnapshotOf(session) is not { } snapshot)
            return;

        if (!archived.TryAdd(session.Room.Code, 0))
            return;

        await ratingGate.WaitAsync();
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ChessLabDbContext>();

            if (await db.GameRecords.AnyAsync(g => g.RoomCode == snapshot.Record.RoomCode))
                return;

            db.GameRecords.Add(snapshot.Record);
            IReadOnlyList<RatingChange> changes = [];
            if (snapshot.IsRated)
                changes = await scope.ServiceProvider.GetRequiredService<RatingService>()
                    .RateAsync(snapshot.Record, snapshot.Seats, time.GetUtcNow());

            await db.SaveChangesAsync();
            if (snapshot.Record.RatingPool is { } pool)
                ratingBoard.Record(snapshot.Record.Kind, pool, changes);
            lock (session)
                session.Room.RecordRatingDeltas(changes.Select(change => KeyValuePair.Create(change.Seat, change.Delta)));
        }
        catch (Exception ex)
        {
            archived.TryRemove(session.Room.Code, out _);
            logger.LogError(ex, "Failed to archive finished game in room {RoomCode}.", session.Room.Code);
        }
        finally
        {
            ratingGate.Release();
        }
    }

    public bool IsArchived(string roomCode) => archived.ContainsKey(roomCode);

    public void Forget(string roomCode) => archived.TryRemove(roomCode, out _);

    private static Snapshot? SnapshotOf(IRoomSession session)
    {
        lock (session)
            return session.Game is { IsGameOver: true } game
                ? Take(session.Room, game.EndResult!.Value, game.MoveNotations, game.PositionText)
                : null;
    }

    private static Snapshot Take(Room room, GameEndResult result, IReadOnlyList<string> moves, string finalPosition)
    {
        var seats = room.Seats.Where(seat => seat.Value.Kind != OccupantKind.Empty).ToArray();
        var record = new GameRecord
        {
            Id = Guid.NewGuid(),
            RoomCode = room.Code,
            Kind = room.Kind,
            FinishedAtUtc = DateTime.UtcNow,
            EndReason = result.Reason,
            Winner = result.Winner,
            MoveCount = moves.Count,
            MovesSan = string.Join(' ', moves),
            FinalFen = finalPosition,
            Players = seats
                .Select(seat => new GameRecordPlayer
                {
                    Id = Guid.NewGuid(),
                    Side = seat.Key.Side,
                    Role = seat.Key.Role,
                    UserId = seat.Value.UserId,
                    DisplayName = seat.Value.DisplayName,
                    BotDifficulty = seat.Value.Difficulty,
                })
                .ToList(),
        };

        return new Snapshot(record, seats, room.IsRated && RatedGame.CountsFor(result));
    }

    private sealed record Snapshot(GameRecord Record, IReadOnlyList<KeyValuePair<SeatId, SeatOccupant>> Seats, bool IsRated);
}
