namespace ChessLab.E2E.Tests.Tests;

[Collection(AppCollection.Name)]
public sealed class AuthenticationTests(WebAppFixture app, PlaywrightFixture playwright)
{
    [Fact]
    public async Task Anonymous_visitor_sees_the_landing_pitch_and_a_sign_in_link()
    {
        await using var context = await playwright.Browser.NewContextAsync();
        var page = await context.NewPageAsync();

        await page.GotoAsync(app.BaseUrl);

        var home = new HomePage(page);
        await home.AnonymousHeading.WaitForAsync();
        await Expect(page.GetByTestId("login-link")).ToHaveTextAsync("Sign in");
    }

    [Fact]
    public async Task Signing_in_shows_the_users_name_and_a_log_out_button()
    {
        await using var player = await TestPlayer.SignInAsync(playwright.Browser, app.BaseUrl, "Ada");

        await Expect(player.Home.Heading).ToContainTextAsync("Welcome, Ada!");
        await Expect(player.Page.GetByTestId("logged-in-name")).ToHaveTextAsync("Ada");
        await Expect(player.Page.GetByTestId("logout-btn")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Logging_out_returns_to_the_anonymous_landing_page()
    {
        await using var player = await TestPlayer.SignInAsync(playwright.Browser, app.BaseUrl, "Grace");

        await player.Page.GetByTestId("logout-btn").ClickAsync();

        await player.Home.AnonymousHeading.WaitForAsync();
    }

    [Theory]
    [InlineData("/room/AAAAAA")]
    [InlineData("/game/AAAAAA")]
    public async Task Anonymous_visitor_is_sent_to_the_provider_chooser_when_opening_a_protected_page(string path)
    {
        await using var context = await playwright.Browser.NewContextAsync();
        var page = await context.NewPageAsync();

        await page.GotoAsync($"{app.BaseUrl}{path}");

        await Expect(page.GetByTestId("login-heading")).ToBeVisibleAsync();
        Assert.StartsWith($"{app.BaseUrl}/Account/Login?ReturnUrl={Uri.EscapeDataString(path)}", page.Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_chooser_lists_the_providers_with_the_return_url()
    {
        await using var context = await playwright.Browser.NewContextAsync();
        var page = await context.NewPageAsync();

        await page.GotoAsync($"{app.BaseUrl}/Account/Login?returnUrl=/history");

        await Expect(page.GetByTestId("login-google")).ToHaveTextAsync("Sign in with Google");
        await Expect(page.GetByTestId("login-lichess")).ToHaveTextAsync("Sign in with Lichess");
        await Expect(page.GetByTestId("login-twitch")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("login-lichess")).ToHaveAttributeAsync("href", "Account/Login/lichess?returnUrl=%2Fhistory");
    }

    [Fact]
    public async Task The_header_name_links_to_the_account_page()
    {
        await using var player = await TestPlayer.SignInWithLoginAsync(playwright.Browser, app.BaseUrl, "google", $"g-{Guid.NewGuid():N}", "Ada");

        await player.Page.GetByTestId("logged-in-name").ClickAsync();

        await Expect(player.Page.GetByTestId("account-name")).ToHaveTextAsync("Ada");
        await Expect(player.Page.GetByTestId("account-login-google")).ToHaveTextAsync("Ada");
    }

    [Fact]
    public async Task Linking_and_unlinking_a_provider_on_the_account_page()
    {
        await using var player = await TestPlayer.SignInWithLoginAsync(playwright.Browser, app.BaseUrl, "google", $"g-{Guid.NewGuid():N}", "Ada");
        var page = player.Page;

        await page.GotoAsync($"{app.BaseUrl}/account");
        await Expect(page.GetByTestId("link-lichess")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("unlink-google")).ToHaveCountAsync(0);

        await page.GotoAsync($"{app.BaseUrl}/TestAuth/Link?provider=lichess&key=l-{Guid.NewGuid():N}&name=adachess");
        await Expect(page.GetByTestId("account-login-lichess")).ToHaveTextAsync("adachess");
        await Expect(page.GetByTestId("unlink-google")).ToBeVisibleAsync();

        await page.GetByTestId("unlink-lichess").ClickAsync();
        await Expect(page.GetByTestId("link-lichess")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("unlink-google")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Linking_a_login_owned_by_someone_else_shows_why_it_was_refused()
    {
        var taken = $"l-{Guid.NewGuid():N}";
        await using var owner = await TestPlayer.SignInWithLoginAsync(playwright.Browser, app.BaseUrl, "lichess", taken, "bob");
        await using var player = await TestPlayer.SignInWithLoginAsync(playwright.Browser, app.BaseUrl, "google", $"g-{Guid.NewGuid():N}", "Ada");

        await player.Page.GotoAsync($"{app.BaseUrl}/TestAuth/Link?provider=lichess&key={taken}&name=bob");

        await Expect(player.Page.GetByTestId("account-error"))
            .ToHaveTextAsync("This Lichess account is already used by another ChessLab account.");
        await Expect(player.Page.GetByTestId("account-name")).ToHaveTextAsync("Ada");
    }
}
