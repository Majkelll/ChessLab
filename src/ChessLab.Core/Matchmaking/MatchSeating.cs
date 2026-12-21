using ChessLab.Core.Chess;
using ChessLab.Core.Rooms;

namespace ChessLab.Core.Matchmaking;

public static class MatchSeating
{
    public static IReadOnlyList<(SeatId Seat, MatchTicket Player)> Assign(Match match, Random random)
    {
        var players = match.Players.OrderBy(player => player.Rating).ToArray();
        var whiteFirst = random.Next(2) == 0;

        if (players.Length == 2)
        {
            var (white, black) = whiteFirst ? (players[0], players[1]) : (players[1], players[0]);
            return
            [
                (new SeatId(Side.White, SeatRole.Player), white),
                (new SeatId(Side.Black, SeatRole.Player), black),
            ];
        }

        var teamA = new[] { players[0], players[3] };
        var teamB = new[] { players[1], players[2] };
        var (whiteTeam, blackTeam) = whiteFirst ? (teamA, teamB) : (teamB, teamA);
        return [.. TeamSeats(Side.White, whiteTeam, random), .. TeamSeats(Side.Black, blackTeam, random)];
    }

    private static IEnumerable<(SeatId, MatchTicket)> TeamSeats(Side side, MatchTicket[] team, Random random)
    {
        var brainFirst = random.Next(2) == 0;
        yield return (new SeatId(side, SeatRole.Brain), brainFirst ? team[0] : team[1]);
        yield return (new SeatId(side, SeatRole.Hand), brainFirst ? team[1] : team[0]);
    }
}
