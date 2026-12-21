using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;

namespace ChessLab.Core.Contracts;

public sealed record PlayerRatingDto(
    GameKind Kind,
    RatingPool Pool,
    int Rating,
    int Deviation,
    bool Provisional,
    int Games,
    int Wins,
    int Losses,
    int Draws);

public sealed record LeaderboardEntryDto(
    int Rank,
    Guid UserId,
    string DisplayName,
    string? AvatarUrl,
    int Rating,
    int Deviation,
    int Games);

public sealed record LeaderboardDto(
    GameKind Kind,
    RatingPool Pool,
    IReadOnlyList<LeaderboardEntryDto> Entries,
    PlayerRatingDto? Mine);

public sealed record TimeControl(int InitialSeconds, int IncrementSeconds)
{
    public static IReadOnlyList<TimeControl> Presets { get; } =
    [
        new(60, 0),
        new(180, 0),
        new(180, 2),
        new(300, 0),
        new(300, 3),
        new(600, 0),
        new(600, 5),
        new(900, 10),
        new(1800, 0),
    ];

    public override string ToString() => $"{InitialSeconds / 60}+{IncrementSeconds}";
}

public sealed record MatchmakingStatusDto(
    bool Searching,
    GameKind? Kind,
    TimeControl? TimeControl,
    int Rating,
    int WaitedSeconds,
    int RatingRange,
    int PlayersInQueue);

public sealed record MatchFoundDto(string RoomCode, GameKind Kind);
