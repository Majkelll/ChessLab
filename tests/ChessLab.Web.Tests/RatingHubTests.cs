using ChessLab.Core.Chess;
using ChessLab.Core.Contracts;
using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;
using ChessLab.Data;
using ChessLab.Web.Client.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace ChessLab.Web.Tests;

[Collection(HubAppCollection.Name)]
public class RatingHubTests(HubApp app)
{
    private static readonly SeatId White = new(Side.White, SeatRole.Player);
    private static readonly SeatId Black = new(Side.Black, SeatRole.Player);

    [Fact]
    public async Task A_rated_game_between_people_moves_both_human_ratings()
    {
        var (host, guest, code) = await app.TwoPlayerRoomAsync(GameKind.AliceChess);
        await host.Connection.InvokeAsync("StartGame", code);

        await guest.Connection.InvokeAsync("Resign", code);

        var winner = Assert.Single(await host.Connection.InvokeAsync<IReadOnlyList<PlayerRatingDto>>("GetMyRatings"));
        var loser = Assert.Single(await guest.Connection.InvokeAsync<IReadOnlyList<PlayerRatingDto>>("GetMyRatings"));
        Assert.Equal((GameKind.AliceChess, RatingPool.Humans, 1, 0), (winner.Kind, winner.Pool, winner.Wins, winner.Losses));
        Assert.Equal((0, 1), (loser.Wins, loser.Losses));
        Assert.True(winner.Rating > 1500);
        Assert.True(loser.Rating < 1500);
        Assert.True(winner.Provisional);
        await host.DisposeAsync();
        await guest.DisposeAsync();
    }

    [Fact]
    public async Task The_room_shows_each_players_rating_change_once_the_game_is_archived()
    {
        var (host, guest, code) = await app.TwoPlayerRoomAsync(GameKind.AbsorptionChess);
        await host.Connection.InvokeAsync("StartGame", code);

        await guest.Connection.InvokeAsync("Resign", code);
        var room = await host.Connection.InvokeAsync<RoomStateDto?>("JoinRoom", code);

        var white = room!.Seats.Single(s => s.Id == White);
        var black = room.Seats.Single(s => s.Id == Black);
        Assert.True(white.RatingDelta > 0);
        Assert.Equal(-white.RatingDelta, black.RatingDelta);
        Assert.True(white.Rating > 1500);
        Assert.True(white.RatingProvisional);
        await host.DisposeAsync();
        await guest.DisposeAsync();
    }

    [Fact]
    public async Task The_history_entry_records_the_rating_before_and_the_change()
    {
        var (host, guest, code) = await app.TwoPlayerRoomAsync(GameKind.ProgressiveChess);
        await host.Connection.InvokeAsync("StartGame", code);

        await host.Connection.InvokeAsync("Resign", code);

        var detail = await guest.Connection.InvokeAsync<GameHistoryDetailDto?>("GetGameHistoryByRoomCode", code);
        Assert.True(detail!.Summary.IsRated);
        Assert.Equal(RatingPool.Humans, detail.Summary.Pool);
        var black = detail.Summary.Players.Single(p => p.Side == Side.Black);
        Assert.Equal(1500, black.RatingBefore);
        Assert.True(black.RatingDelta > 0);
        await host.DisposeAsync();
        await guest.DisposeAsync();
    }

    [Fact]
    public async Task A_casual_game_leaves_ratings_alone()
    {
        var (host, guest, code) = await app.TwoPlayerRoomAsync(GameKind.MartianChess);
        await host.Connection.InvokeAsync("SetRated", code, false);
        await host.Connection.InvokeAsync("StartGame", code);

        await guest.Connection.InvokeAsync("Resign", code);

        Assert.Empty(await host.Connection.InvokeAsync<IReadOnlyList<PlayerRatingDto>>("GetMyRatings"));
        var detail = await host.Connection.InvokeAsync<GameHistoryDetailDto?>("GetGameHistoryByRoomCode", code);
        Assert.False(detail!.Summary.IsRated);
        await host.DisposeAsync();
        await guest.DisposeAsync();
    }

    [Fact]
    public async Task Only_the_host_can_make_a_game_casual()
    {
        var (host, guest, code) = await app.TwoPlayerRoomAsync(GameKind.CardChess);

        var rejection = await Assert.ThrowsAsync<HubException>(() => guest.Connection.InvokeAsync("SetRated", code, false));

        Assert.Equal("Only the room's host can change whether the game is rated.", HubRejection.MessageOf(rejection));
        await host.DisposeAsync();
        await guest.DisposeAsync();
    }

    [Fact]
    public async Task A_game_against_a_bot_counts_only_for_the_bot_rating()
    {
        await using var host = await app.SignInAsync("Ala");
        var created = await host.Connection.InvokeAsync<RoomStateDto>("CreateRoom", GameKind.DraftChess);
        await host.Connection.InvokeAsync("ClaimSeat", created.Code, White);
        await host.Connection.InvokeAsync("SetSeatBot", created.Code, Black, BotDifficulty.Easy);
        var lobby = await host.Connection.InvokeAsync<RoomStateDto?>("JoinRoom", created.Code);
        await host.Connection.InvokeAsync("StartGame", created.Code);

        await host.Connection.InvokeAsync("Resign", created.Code);

        Assert.Equal(RatingPool.Bots, lobby!.Pool);
        Assert.Equal(1320, lobby.Seats.Single(s => s.Id == Black).Rating);
        var rating = Assert.Single(await host.Connection.InvokeAsync<IReadOnlyList<PlayerRatingDto>>("GetMyRatings"));
        Assert.Equal((GameKind.DraftChess, RatingPool.Bots, 1), (rating.Kind, rating.Pool, rating.Losses));
        Assert.True(rating.Rating < 1500);
    }

    [Fact]
    public async Task Provisional_ratings_stay_off_the_leaderboard_but_the_player_still_sees_their_own()
    {
        var (host, guest, code) = await app.TwoPlayerRoomAsync(GameKind.BiddingChess);
        await host.Connection.InvokeAsync("StartGame", code);
        await guest.Connection.InvokeAsync("Resign", code);

        var board = await host.Connection.InvokeAsync<LeaderboardDto>("GetLeaderboard", GameKind.BiddingChess, RatingPool.Humans);

        Assert.DoesNotContain(board.Entries, e => e.UserId == host.UserId || e.UserId == guest.UserId);
        Assert.True(board.Mine!.Provisional);
        Assert.Equal(1, board.Mine.Games);
        await host.DisposeAsync();
        await guest.DisposeAsync();
    }

    [Fact]
    public async Task The_leaderboard_ranks_established_ratings_from_the_top()
    {
        var strong = await SeedRatingAsync("Strong", GameKind.HandAndBrain, RatingPool.Bots, 2150, 70);
        var weak = await SeedRatingAsync("Weak", GameKind.HandAndBrain, RatingPool.Bots, 1450, 90);
        var unsettled = await SeedRatingAsync("Unsettled", GameKind.HandAndBrain, RatingPool.Bots, 2600, 200);
        await using var viewer = await app.SignInAsync("Viewer");

        var board = await viewer.Connection.InvokeAsync<LeaderboardDto>("GetLeaderboard", GameKind.HandAndBrain, RatingPool.Bots);

        var ranked = board.Entries.Where(e => e.UserId == strong || e.UserId == weak).ToArray();
        Assert.Equal(["Strong", "Weak"], ranked.Select(e => e.DisplayName));
        Assert.True(ranked[0].Rank < ranked[1].Rank);
        Assert.Equal(2150, ranked[0].Rating);
        Assert.DoesNotContain(board.Entries, e => e.UserId == unsettled);
        Assert.Null(board.Mine);
    }

    private async Task<Guid> SeedRatingAsync(string name, GameKind kind, RatingPool pool, double rating, double deviation)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChessLabDbContext>();
        var user = new AppUser { Id = Guid.NewGuid(), DisplayName = name };
        db.Users.Add(user);
        db.PlayerRatings.Add(new PlayerRating
        {
            Id = Guid.NewGuid(), UserId = user.Id, Kind = kind, Pool = pool, Rating = rating, Deviation = deviation, Games = 30,
        });
        await db.SaveChangesAsync();
        return user.Id;
    }
}
