using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;

namespace ChessLab.Core.Contracts;

public sealed record SeatSnapshot(
    SeatId Id,
    OccupantKind Kind,
    Guid? UserId,
    string? DisplayName,
    BotDifficulty? Difficulty,
    int? Rating = null,
    bool RatingProvisional = false,
    int? RatingDelta = null);

public sealed record RoomStateDto(
    string Code,
    Guid HostUserId,
    GameKind Kind,
    IReadOnlyList<SeatSnapshot> Seats,
    bool HasStarted,
    bool IsLocked,
    int InitialClockSeconds,
    int ClockIncrementSeconds,
    bool BotsAvailable,
    bool IsRated = true,
    RatingPool Pool = RatingPool.Humans,
    bool IsMatchmade = false);
