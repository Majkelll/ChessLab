using System.Net;
using ChessLab.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ChessLab.Web.Tests;

public sealed class TwitchHubApp : HubApp
{
    protected override IReadOnlyDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>
    {
        ["Authentication:Twitch:ClientId"] = "web-tests-twitch",
        ["Authentication:Twitch:ClientSecret"] = "web-tests-twitch-secret",
    };
}

public sealed class HalfTwitchHubApp : HubApp
{
    protected override IReadOnlyDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>
    {
        ["Authentication:Twitch:ClientId"] = "web-tests-twitch",
        ["Authentication:Twitch:ClientSecret"] = " ",
    };
}

public sealed class Browser : IDisposable
{
    private readonly string baseUrl;
    private readonly HttpClient http;

    public Browser(string baseUrl)
    {
        this.baseUrl = baseUrl;
        http = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false });
    }

    public Task<HttpResponseMessage> GetAsync(string path) => http.GetAsync($"{baseUrl}{path}");

    public Task<HttpResponseMessage> PostAsync(string path) => http.PostAsync($"{baseUrl}{path}", null);

    public Task<HttpResponseMessage> SignInAsync(string provider, string key, string name) =>
        GetAsync($"/TestAuth/Login?provider={provider}&key={key}&name={name}");

    public Task<HttpResponseMessage> LinkAsync(string provider, string key, string name) =>
        GetAsync($"/TestAuth/Link?provider={provider}&key={key}&name={name}");

    public async Task<string> PageAsync(string path) => await (await GetAsync(path)).Content.ReadAsStringAsync();

    public void Dispose() => http.Dispose();
}

[Collection(HubAppCollection.Name)]
public class AccountTests(HubApp app)
{
    private Browser NewBrowser() => new(app.BaseUrl);

    private async Task<List<UserLogin>> LoginsOfOwnerAsync(string provider, string key)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChessLabDbContext>();
        var owner = await db.UserLogins.SingleAsync(l => l.Provider == provider && l.ProviderKey == key);
        return await db.UserLogins.Where(l => l.UserId == owner.UserId).ToListAsync();
    }

    private async Task<Guid> OwnerOfAsync(string provider, string key)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChessLabDbContext>();
        return (await db.UserLogins.SingleAsync(l => l.Provider == provider && l.ProviderKey == key)).UserId;
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    [Fact]
    public async Task Lichess_login_redirects_to_lichess_with_pkce_and_no_secret()
    {
        using var browser = NewBrowser();

        var response = await browser.GetAsync("/Account/Login/lichess?returnUrl=/history");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.StartsWith("https://lichess.org/oauth?", location, StringComparison.Ordinal);
        Assert.Contains("code_challenge_method=S256", location, StringComparison.Ordinal);
        Assert.Contains("client_id=chess.games.witko.net", location, StringComparison.Ordinal);
        Assert.Contains(Uri.EscapeDataString("/signin-lichess"), location, StringComparison.Ordinal);
        Assert.DoesNotContain("client_secret", location, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Google_login_still_redirects_to_google()
    {
        using var browser = NewBrowser();

        var response = await browser.GetAsync("/Account/Login/Google");

        Assert.StartsWith("https://accounts.google.com/", response.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("twitch")]
    [InlineData("github")]
    public async Task Login_with_a_provider_that_is_not_offered_is_not_found(string provider)
    {
        using var browser = NewBrowser();

        var response = await browser.GetAsync($"/Account/Login/{provider}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/room/AAAAAA")]
    [InlineData("/game/AAAAAA")]
    [InlineData("/account")]
    public async Task Anonymous_visitors_of_protected_pages_are_sent_to_the_chooser(string path)
    {
        using var browser = NewBrowser();

        var response = await browser.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith($"{app.BaseUrl}/Account/Login?ReturnUrl={Uri.EscapeDataString(path)}",
            response.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_chooser_offers_google_and_lichess_with_the_return_url()
    {
        using var browser = NewBrowser();

        var page = await browser.PageAsync("/Account/Login?returnUrl=/lobby");

        Assert.Contains("Sign in with Google", page, StringComparison.Ordinal);
        Assert.Contains("Sign in with Lichess", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Sign in with Twitch", page, StringComparison.Ordinal);
        Assert.Contains("Account/Login/google?returnUrl=%2Flobby", page, StringComparison.Ordinal);
        Assert.Contains("Account/Login/lichess?returnUrl=%2Flobby", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_signed_in_visitor_of_the_chooser_goes_to_the_return_url()
    {
        using var browser = NewBrowser();
        await browser.SignInAsync("google", Unique("g"), "Ada");

        var response = await browser.GetAsync("/Account/Login?returnUrl=/lobby");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith("/lobby", response.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Test_sign_in_twice_with_the_same_login_reuses_one_user()
    {
        var key = Unique("l");
        using var first = NewBrowser();
        using var second = NewBrowser();

        await first.SignInAsync("lichess", key, "Ada");
        var ownerAfterFirst = await OwnerOfAsync("lichess", key);
        await second.SignInAsync("lichess", key, "Ada");

        Assert.Single(await LoginsOfOwnerAsync("lichess", key));
        Assert.Equal(ownerAfterFirst, await OwnerOfAsync("lichess", key));
        Assert.DoesNotContain("data-testid=\"link-lichess\"", await second.PageAsync("/account"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_account_page_lists_linked_logins()
    {
        using var browser = NewBrowser();
        await browser.SignInAsync("google", Unique("g"), "Ada");

        var page = await browser.PageAsync("/account");

        Assert.Contains("data-testid=\"account-row-google\"", page, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"link-lichess\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"unlink-google\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("account-row-twitch", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Linking_a_free_login_keeps_the_user_and_adds_the_login()
    {
        var google = Unique("g");
        var lichess = Unique("l");
        using var browser = NewBrowser();
        await browser.SignInAsync("google", google, "Ada");

        var response = await browser.LinkAsync("lichess", lichess, "ada");

        Assert.Equal("/account", response.Headers.Location!.OriginalString);
        Assert.Equal(await OwnerOfAsync("google", google), await OwnerOfAsync("lichess", lichess));
        var page = await browser.PageAsync("/account");
        Assert.Contains("data-testid=\"unlink-lichess\"", page, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"unlink-google\"", page, StringComparison.Ordinal);
        Assert.Contains("Ada", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Linking_an_own_login_changes_nothing()
    {
        var google = Unique("g");
        using var browser = NewBrowser();
        await browser.SignInAsync("google", google, "Ada");

        var response = await browser.LinkAsync("google", google, "Ada");

        Assert.Equal("/account", response.Headers.Location!.OriginalString);
        Assert.Single(await LoginsOfOwnerAsync("google", google));
    }

    [Fact]
    public async Task Linking_a_login_owned_by_another_user_is_refused()
    {
        var googleA = Unique("g");
        var lichessB = Unique("l");
        using var a = NewBrowser();
        using var b = NewBrowser();
        await a.SignInAsync("google", googleA, "Ada");
        await b.SignInAsync("lichess", lichessB, "bob");

        var response = await a.LinkAsync("lichess", lichessB, "bob");

        Assert.Equal("/account?error=taken-lichess", response.Headers.Location!.OriginalString);
        Assert.Single(await LoginsOfOwnerAsync("google", googleA));
        Assert.Single(await LoginsOfOwnerAsync("lichess", lichessB));
        Assert.NotEqual(await OwnerOfAsync("google", googleA), await OwnerOfAsync("lichess", lichessB));
        var page = await a.PageAsync("/account?error=taken-lichess");
        Assert.Contains("This Lichess account is already used by another ChessLab account.", page, StringComparison.Ordinal);
        Assert.Contains("Ada", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Anonymous_link_and_unlink_go_to_the_chooser()
    {
        using var browser = NewBrowser();

        var link = await browser.GetAsync("/Account/Link/lichess");
        var unlink = await browser.PostAsync("/Account/Unlink/google");

        Assert.Contains("/Account/Login", link.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Contains("/Account/Login", unlink.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Linking_an_unknown_provider_is_not_found_and_unlinking_one_goes_back_to_the_account()
    {
        using var browser = NewBrowser();
        await browser.SignInAsync("google", Unique("g"), "Ada");

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Account/Link/github")).StatusCode);
        Assert.Equal("/account", (await browser.PostAsync("/Account/Unlink/github")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Linking_starts_the_provider_challenge_for_a_signed_in_user()
    {
        using var browser = NewBrowser();
        await browser.SignInAsync("google", Unique("g"), "Ada");

        var response = await browser.GetAsync("/Account/Link/lichess");

        Assert.StartsWith("https://lichess.org/oauth?", response.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unlinking_one_of_two_logins_frees_it_and_refreshes_the_session()
    {
        var google = Unique("g");
        var lichess = Unique("l");
        using var browser = NewBrowser();
        await browser.SignInAsync("google", google, "Ada");
        await browser.LinkAsync("lichess", lichess, "ada");

        var response = await browser.PostAsync("/Account/Unlink/lichess");

        Assert.Equal("/account", response.Headers.Location!.OriginalString);
        Assert.Single(await LoginsOfOwnerAsync("google", google));
        Assert.Contains("data-testid=\"link-lichess\"", await browser.PageAsync("/account"), StringComparison.Ordinal);
        using var other = NewBrowser();
        await other.SignInAsync("lichess", lichess, "ada");
        Assert.NotEqual(await OwnerOfAsync("google", google), await OwnerOfAsync("lichess", lichess));
    }

    [Fact]
    public async Task Unlinking_the_last_login_is_refused()
    {
        var google = Unique("g");
        using var browser = NewBrowser();
        await browser.SignInAsync("google", google, "Ada");

        var response = await browser.PostAsync("/Account/Unlink/google");

        Assert.Equal("/account?error=last-login", response.Headers.Location!.OriginalString);
        Assert.Single(await LoginsOfOwnerAsync("google", google));
        Assert.Contains("You cannot unlink your only sign-in method.",
            await browser.PageAsync("/account?error=last-login"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unlinking_a_provider_that_is_not_linked_changes_nothing()
    {
        var google = Unique("g");
        using var browser = NewBrowser();
        await browser.SignInAsync("google", google, "Ada");

        var response = await browser.PostAsync("/Account/Unlink/lichess");

        Assert.Equal("/account", response.Headers.Location!.OriginalString);
        Assert.Single(await LoginsOfOwnerAsync("google", google));
    }

    [Fact]
    public async Task Unlinking_the_primary_login_keeps_the_name_until_the_new_primary_signs_in()
    {
        var google = Unique("g");
        var lichess = Unique("l");
        using var browser = NewBrowser();
        await browser.SignInAsync("google", google, "Ada");
        await browser.LinkAsync("lichess", lichess, "adachess");

        await browser.PostAsync("/Account/Unlink/google");

        Assert.Contains(">Ada</span>", await browser.PageAsync("/account"), StringComparison.Ordinal);
        await browser.SignInAsync("lichess", lichess, "adachess");
        Assert.Contains(">adachess</span>", await browser.PageAsync("/account"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_session_without_login_claims_is_asked_to_sign_in_again()
    {
        using var browser = NewBrowser();
        await browser.GetAsync($"/TestAuth/Login?userId={Guid.NewGuid()}&name=Old");

        var page = await browser.PageAsync("/account");

        Assert.Contains("data-testid=\"account-relogin\"", page, StringComparison.Ordinal);
    }
}

public sealed class TwitchAccountTests : IClassFixture<TwitchHubApp>
{
    private readonly TwitchHubApp app;

    public TwitchAccountTests(TwitchHubApp app) => this.app = app;

    [Fact]
    public async Task Twitch_login_redirects_to_twitch_when_configured()
    {
        using var browser = new Browser(app.BaseUrl);

        var response = await browser.GetAsync("/Account/Login/twitch");

        Assert.StartsWith("https://id.twitch.tv/oauth2/authorize", response.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_chooser_offers_twitch_when_configured()
    {
        using var browser = new Browser(app.BaseUrl);

        var page = await browser.PageAsync("/Account/Login");

        Assert.True(page.IndexOf("Sign in with Lichess", StringComparison.Ordinal) <
                    page.IndexOf("Sign in with Twitch", StringComparison.Ordinal));
    }
}

public sealed class HalfTwitchAccountTests : IClassFixture<HalfTwitchHubApp>
{
    private readonly HalfTwitchHubApp app;

    public HalfTwitchAccountTests(HalfTwitchHubApp app) => this.app = app;

    [Fact]
    public async Task The_host_starts_without_twitch_when_only_one_key_is_set()
    {
        using var browser = new Browser(app.BaseUrl);

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Account/Login/twitch")).StatusCode);
        Assert.DoesNotContain("Sign in with Twitch", await browser.PageAsync("/Account/Login"), StringComparison.Ordinal);
    }
}
