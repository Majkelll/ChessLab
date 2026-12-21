using ChessLab.Core.Contracts;
using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;
using ChessLab.Web.Services;

namespace ChessLab.Web.Hubs;

internal static class GameDtoMapper
{
    public static RoomStateDto ToRoomDto(IRoomSession session, bool botsAvailable, RatingBoard ratings)
    {
        var room = session.Room;
        var pool = RatedGame.PoolOf(room.Seats.Values);
        return new RoomStateDto(
            room.Code,
            room.HostUserId,
            room.Kind,
            room.SeatIds.Select(id => SeatOf(id, room, pool, ratings)).ToArray(),
            session.HasActiveGame,
            room.IsLocked,
            (int)room.InitialClock.TotalSeconds,
            (int)room.ClockIncrement.TotalSeconds,
            botsAvailable,
            room.IsRated,
            pool,
            room.IsMatchmade);
    }

    private static SeatSnapshot SeatOf(SeatId id, Room room, RatingPool pool, RatingBoard ratings)
    {
        var occupant = room.Seats[id];
        var kind = room.Kind;
        var rating = occupant switch
        {
            { Kind: OccupantKind.Human, UserId: { } userId } => ratings.RatingOf(userId, kind, pool),
            { Kind: OccupantKind.Bot, Difficulty: { } difficulty } => RatedGame.BotRating(difficulty),
            _ => (Glicko2Rating?)null,
        };

        return new SeatSnapshot(id, occupant.Kind, occupant.UserId, occupant.DisplayName, occupant.Difficulty,
            rating is { } value ? (int)Math.Round(value.Rating) : null,
            rating is { IsProvisional: true } && occupant.Kind == OccupantKind.Human,
            room.RatingDeltas.TryGetValue(id, out var delta) ? delta : null);
    }
}
