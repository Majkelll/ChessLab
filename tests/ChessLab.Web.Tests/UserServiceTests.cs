using ChessLab.Data;
using Microsoft.EntityFrameworkCore;

namespace ChessLab.Web.Tests;

public sealed class UserServiceTests : IDisposable
{
    private readonly string dbPath = Path.Combine(Path.GetTempPath(), $"chesslab-users-{Guid.NewGuid():N}.db");
    private readonly ShiftableTimeProvider time = new();
    private readonly ChessLabDbContext db;
    private readonly UserService users;

    public UserServiceTests()
    {
        db = new ChessLabDbContext(new DbContextOptionsBuilder<ChessLabDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options);
        db.Database.EnsureCreated();
        users = new UserService(db, time);
    }

    public void Dispose()
    {
        db.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-shm", "-wal" })
            File.Delete(dbPath + suffix);
    }

    private static ExternalLogin Google(string key = "g1", string name = "Ada Lovelace", string? email = "ada@example.com",
        string? avatar = "https://example.com/ada.png") =>
        new("google", key, email ?? name, email, name, avatar);

    private static ExternalLogin Twitch(string key = "t1", string name = "AdaStreams", string? email = "ada@example.com") =>
        new("twitch", key, name, email, name, "https://example.com/twitch.png");

    private static ExternalLogin Lichess(string key = "ada", string name = "Ada") =>
        new("lichess", key, name, null, name, null);

    [Fact]
    public async Task First_sign_in_creates_a_user_with_a_primary_login()
    {
        var user = await users.SignInAsync(Google());

        var stored = await users.FindAsync(user.Id);
        Assert.NotNull(stored);
        Assert.Equal("Ada Lovelace", stored.DisplayName);
        Assert.Equal("https://example.com/ada.png", stored.AvatarUrl);
        Assert.Equal(stored.CreatedAt, stored.LastLoginAt);
        var login = Assert.Single(stored.Logins);
        Assert.True(login.IsPrimary);
        Assert.Equal(("google", "g1", "ada@example.com"), (login.Provider, login.ProviderKey, login.Email));
    }

    [Fact]
    public async Task Returning_sign_in_with_the_primary_login_refreshes_name_and_avatar()
    {
        var first = await users.SignInAsync(Google());
        time.Advance(TimeSpan.FromHours(1));

        var again = await users.SignInAsync(Google(name: "Ada King", avatar: null));

        var stored = await users.FindAsync(first.Id);
        Assert.Equal(first.Id, again.Id);
        Assert.Equal("Ada King", stored!.DisplayName);
        Assert.Null(stored.AvatarUrl);
        Assert.True(stored.LastLoginAt > stored.CreatedAt);
    }

    [Fact]
    public async Task Sign_in_with_a_linked_login_leaves_name_and_avatar()
    {
        var user = await users.SignInAsync(Google());
        await users.LinkAsync(user.Id, Twitch());

        var again = await users.SignInAsync(Twitch(name: "Renamed"));

        Assert.Equal(user.Id, again.Id);
        Assert.Equal("Ada Lovelace", again.DisplayName);
        Assert.Equal("https://example.com/ada.png", again.AvatarUrl);
        Assert.Equal("Renamed", again.Logins.Single(l => l.Provider == "twitch").ProviderName);
    }

    [Fact]
    public async Task The_same_email_on_another_provider_creates_a_separate_user()
    {
        var google = await users.SignInAsync(Google());

        var twitch = await users.SignInAsync(Twitch());

        Assert.NotEqual(google.Id, twitch.Id);
        Assert.Equal(2, await db.Users.CountAsync());
    }

    [Fact]
    public async Task A_login_without_email_is_stored_without_email()
    {
        var user = await users.SignInAsync(Google(name: "ada@example.com", email: null));

        Assert.Null(Assert.Single(user.Logins).Email);
    }

    [Fact]
    public async Task Linking_a_free_login_adds_it_as_a_secondary_login()
    {
        var user = await users.SignInAsync(Google());

        var result = await users.LinkAsync(user.Id, Lichess());

        Assert.Equal(LinkResult.Linked, result);
        var stored = await users.FindAsync(user.Id);
        Assert.False(stored!.Logins.Single(l => l.Provider == "lichess").IsPrimary);
        Assert.Equal(user.Id, (await users.SignInAsync(Lichess())).Id);
    }

    [Fact]
    public async Task Linking_an_own_login_changes_nothing()
    {
        var user = await users.SignInAsync(Google());

        var result = await users.LinkAsync(user.Id, Google());

        Assert.Equal(LinkResult.AlreadyMine, result);
        Assert.Single((await users.FindAsync(user.Id))!.Logins);
    }

    [Fact]
    public async Task Linking_a_second_account_of_a_linked_provider_is_refused()
    {
        var user = await users.SignInAsync(Google());
        await users.LinkAsync(user.Id, Twitch());

        var result = await users.LinkAsync(user.Id, Twitch(key: "t2"));

        Assert.Equal(LinkResult.ProviderAlreadyLinked, result);
        Assert.Equal("t1", (await users.FindAsync(user.Id))!.Logins.Single(l => l.Provider == "twitch").ProviderKey);
    }

    [Fact]
    public async Task Linking_a_login_owned_by_another_user_changes_neither_user()
    {
        var a = await users.SignInAsync(Google());
        var b = await users.SignInAsync(Lichess());

        var result = await users.LinkAsync(a.Id, Lichess());

        Assert.Equal(LinkResult.OwnedByOther, result);
        Assert.Single((await users.FindAsync(a.Id))!.Logins);
        Assert.Single((await users.FindAsync(b.Id))!.Logins);
    }

    [Fact]
    public async Task Unlinking_one_of_two_logins_frees_it_for_a_new_user()
    {
        var user = await users.SignInAsync(Google());
        await users.LinkAsync(user.Id, Twitch());

        var result = await users.UnlinkAsync(user.Id, "twitch");

        Assert.Equal(UnlinkResult.Unlinked, result);
        Assert.NotEqual(user.Id, (await users.SignInAsync(Twitch())).Id);
    }

    [Fact]
    public async Task Unlinking_the_last_login_is_refused()
    {
        var user = await users.SignInAsync(Google());

        var result = await users.UnlinkAsync(user.Id, "google");

        Assert.Equal(UnlinkResult.LastLogin, result);
        Assert.Single((await users.FindAsync(user.Id))!.Logins);
    }

    [Fact]
    public async Task Unlinking_a_provider_that_is_not_linked_changes_nothing()
    {
        var user = await users.SignInAsync(Google());

        Assert.Equal(UnlinkResult.NotLinked, await users.UnlinkAsync(user.Id, "lichess"));
        Assert.Equal(UnlinkResult.NotLinked, await users.UnlinkAsync(Guid.NewGuid(), "google"));
    }

    [Fact]
    public async Task Unlinking_the_primary_login_hands_primary_to_the_oldest_remaining_login()
    {
        var user = await users.SignInAsync(Google());
        time.Advance(TimeSpan.FromMinutes(1));
        await users.LinkAsync(user.Id, Lichess());
        time.Advance(TimeSpan.FromMinutes(1));
        await users.LinkAsync(user.Id, Twitch());

        await users.UnlinkAsync(user.Id, "google");

        var stored = await users.FindAsync(user.Id);
        Assert.True(stored!.Logins.Single(l => l.Provider == "lichess").IsPrimary);
        Assert.False(stored.Logins.Single(l => l.Provider == "twitch").IsPrimary);
        Assert.Equal("Ada Lovelace", stored.DisplayName);

        await users.SignInAsync(Lichess(name: "AdaChess"));
        Assert.Equal("AdaChess", (await users.FindAsync(user.Id))!.DisplayName);
    }
}
