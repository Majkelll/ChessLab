using ChessLab.Core.Contracts;
using ChessLab.Core.Rooms;
using ChessLab.Web.Client.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace ChessLab.Web.Tests;

[Collection(HubAppCollection.Name)]
public class MatchmakingHubTests(HubApp app)
{
    [Fact]
    public async Task Two_players_looking_for_the_same_game_and_clock_are_put_in_a_started_rated_game()
    {
        await using var ala = await app.SignInAsync("Ala");
        await using var bob = await app.SignInAsync("Bob");
        var clock = new TimeControl(180, 2);
        var alaFound = ala.NextAsync<MatchFoundDto>("MatchFound");
        var bobFound = bob.NextAsync<MatchFoundDto>("MatchFound");

        var status = await ala.Connection.InvokeAsync<MatchmakingStatusDto>("JoinMatchmaking", GameKind.AliceChess, clock);
        await bob.Connection.InvokeAsync<MatchmakingStatusDto>("JoinMatchmaking", GameKind.AliceChess, clock);
        var found = await alaFound;

        Assert.True(status.Searching);
        Assert.Equal(1500, status.Rating);
        Assert.Equal(found, await bobFound);
        Assert.Equal(GameKind.AliceChess, found.Kind);
        var room = await ala.Connection.InvokeAsync<RoomStateDto?>("JoinRoom", found.RoomCode);
        Assert.True(room!.HasStarted);
        Assert.True(room.IsRated);
        Assert.True(room.IsMatchmade);
        Assert.Equal(180, room.InitialClockSeconds);
        Assert.Equal(2, room.ClockIncrementSeconds);
        Assert.Equal(new[] { ala.UserId, bob.UserId }.Order(), room.Seats.Select(s => s.UserId!.Value).Order());
        Assert.False((await ala.Connection.InvokeAsync<MatchmakingStatusDto>("GetMatchmakingStatus")).Searching);
    }

    [Fact]
    public async Task Leaving_the_queue_stops_the_search()
    {
        await using var ala = await app.SignInAsync("Ala");
        await ala.Connection.InvokeAsync<MatchmakingStatusDto>("JoinMatchmaking", GameKind.MartianChess, new TimeControl(1800, 0));

        var status = await ala.Connection.InvokeAsync<MatchmakingStatusDto>("LeaveMatchmaking");

        Assert.False(status.Searching);
    }

    [Fact]
    public async Task A_time_control_that_is_not_offered_is_rejected()
    {
        await using var ala = await app.SignInAsync("Ala");

        var rejection = await Assert.ThrowsAsync<HubException>(() =>
            ala.Connection.InvokeAsync<MatchmakingStatusDto>("JoinMatchmaking", GameKind.CardChess, new TimeControl(7, 0)));

        Assert.Equal("Pick one of the offered time controls.", HubRejection.MessageOf(rejection));
    }

    [Fact]
    public async Task A_player_in_an_unfinished_game_cannot_look_for_another()
    {
        var (host, guest, code) = await app.TwoPlayerRoomAsync(GameKind.CardChess);
        await host.Connection.InvokeAsync("StartGame", code);

        var rejection = await Assert.ThrowsAsync<HubException>(() =>
            host.Connection.InvokeAsync<MatchmakingStatusDto>("JoinMatchmaking", GameKind.CardChess, new TimeControl(300, 0)));

        Assert.Equal("Finish your current game before looking for a new one.", HubRejection.MessageOf(rejection));
        await host.DisposeAsync();
        await guest.DisposeAsync();
    }

    [Fact]
    public async Task Closing_the_connection_drops_the_ticket()
    {
        var ala = await app.SignInAsync("Ala");
        await ala.Connection.InvokeAsync<MatchmakingStatusDto>("JoinMatchmaking", GameKind.ProgressiveChess, new TimeControl(900, 10));

        await ala.DisposeAsync();
        await using var bob = await app.SignInAsync("Bob");
        var bobFound = bob.NextAsync<MatchFoundDto>("MatchFound");
        await bob.Connection.InvokeAsync<MatchmakingStatusDto>("JoinMatchmaking", GameKind.ProgressiveChess, new TimeControl(900, 10));

        await Assert.ThrowsAsync<TimeoutException>(() => bobFound);
        await bob.Connection.InvokeAsync<MatchmakingStatusDto>("LeaveMatchmaking");
    }
}
