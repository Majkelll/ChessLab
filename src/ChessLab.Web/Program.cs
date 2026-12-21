using System.Security.Claims;
using ChessLab.Data;
using ChessLab.Web.Accounts;
using ChessLab.Web.Client.Accounts;
using ChessLab.Web.Client.Pages;
using ChessLab.Web.Components;
using ChessLab.Web.HealthChecks;
using ChessLab.Web.Hubs;
using ChessLab.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

var app = Program.CreateApp(args);
app.Run();

public partial class Program
{
    public static WebApplication CreateApp(
        string[] args,
        Action<WebApplicationBuilder>? configureForTests = null,
        string? environment = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            EnvironmentName = environment,
            ApplicationName = typeof(Program).Assembly.GetName().Name,
        });
        configureForTests?.Invoke(builder);

        builder.Services.AddRazorComponents()
            .AddInteractiveWebAssemblyComponents()
            .RegisterPersistentService<SignInProviders>(RenderMode.InteractiveWebAssembly)
            .AddAuthenticationStateSerialization(options => options.SerializeAllClaims = true);

        builder.Services.AddCascadingAuthenticationState();

        var connectionString = builder.Configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing configuration: ConnectionStrings:Default");
        var useSqlite = connectionString.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase);
        builder.Services.AddDbContext<ChessLabDbContext>(options =>
        {
            if (useSqlite)
                options.UseSqlite(connectionString);
            else
                options.UseNpgsql(connectionString);
        });
        builder.Services.AddScoped<UserService>();
        builder.Services.AddScoped<GameHistoryService>();
        builder.Services.AddScoped<RatingService>();

        builder.Services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database")
            .AddCheck<BotServiceHealthCheck>("bots");

        builder.Services.AddDataProtection().PersistKeysToDbContext<ChessLabDbContext>();

        builder.Services.AddSignalR(options =>
            {
                options.AddFilter<HubRateLimitFilter>();
                options.AddFilter<HubErrorFilter>();
            })
            .AddMessagePackProtocol();
        builder.Services.AddSingleton<RoomRegistry>();
        builder.Services.AddSingleton<RoomConnections>();
        builder.Services.AddSingleton<GameBroadcaster>();
        builder.Services.AddSingleton<GameArchive>();
        builder.Services.AddSingleton<RatingBoard>();
        builder.Services.AddSingleton<Matchmaker>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Matchmaker>());
        builder.Services.TryAddSingleton(TimeProvider.System);
        var botServiceSettings = BotServiceSettings.From(builder.Configuration);
        builder.Services.AddSingleton(botServiceSettings);
        builder.Services.AddHttpClient<BotServiceClient>(http => http.Timeout = BotServiceSettings.RequestLimit)
            .ConfigurePrimaryHttpMessageHandler(botServiceSettings.CreateHandler);
        builder.Services.AddSingleton<BotAvailability>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<BotAvailability>());
        builder.Services.AddSingleton<BotRunner>();
        builder.Services.AddHostedService<ClockWatchdog>();
        builder.Services.AddScoped<ChessLab.Web.Client.Services.GameClient>();
        builder.Services.AddScoped<ChessLab.Web.Client.Services.CurrentGameContext>();

        var signInSettings = SignInSettings.From(builder.Configuration);
        builder.Services.AddSingleton(signInSettings);
        builder.Services.AddScoped<AccountFlow>();
        builder.Services.AddScoped(_ => new SignInProviders { Enabled = [.. signInSettings.EnabledProviders] });

        builder.Services.AddAuthorization();
        var authentication = builder.Services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(options =>
            {
                options.LoginPath = "/Account/Login";
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            })
            .AddGoogle(SignInProviders.Google, options =>
            {
                options.ClientId = signInSettings.GoogleClientId;
                options.ClientSecret = signInSettings.GoogleClientSecret;
                options.CallbackPath = "/signin-google";
                options.ClaimActions.MapJsonKey(ExternalLogins.GooglePicture, "picture");
                ConfigureExternal(options, SignInProviders.Google);
            })
            .AddLichess(SignInProviders.Lichess, options =>
            {
                options.ClientId = signInSettings.LichessClientId;
                options.ClientSecret = LichessUnusedSecret;
                options.AuthorizationEndpoint = "https://lichess.org/oauth";
                options.CallbackPath = "/signin-lichess";
                options.Backchannel = LichessBackchannel();
                ConfigureExternal(options, SignInProviders.Lichess);
            });

        if (signInSettings.TwitchEnabled)
        {
            authentication.AddTwitch(SignInProviders.Twitch, options =>
            {
                options.ClientId = signInSettings.TwitchClientId!;
                options.ClientSecret = signInSettings.TwitchClientSecret!;
                options.CallbackPath = "/signin-twitch";
                ConfigureExternal(options, SignInProviders.Twitch);
            });
        }

        var app = builder.Build();

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChessLabDbContext>();
            if (useSqlite)
                db.Database.EnsureCreated();
            else
                db.Database.Migrate();
        }

        var forwardedHeaders = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        };
        forwardedHeaders.KnownIPNetworks.Clear();
        forwardedHeaders.KnownProxies.Clear();
        app.UseForwardedHeaders(forwardedHeaders);

        if (app.Environment.IsDevelopment())
        {
            app.UseWebAssemblyDebugging();
        }
        else
        {
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
            app.UseHsts();
        }
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        app.Use(async (context, next) =>
        {
            if (!HttpMethods.IsGet(context.Request.Method) && context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
                statusCodePages.Enabled = false;
            await next();
        });
        app.UseHttpsRedirection();

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();

        app.MapHealthChecks("/hc", new HealthCheckOptions { ResponseWriter = HealthReportWriter.WriteAsync }).AllowAnonymous();

        app.MapStaticAssets();
        app.MapRazorComponents<App>()
            .AddInteractiveWebAssemblyRenderMode()
            .AddAdditionalAssemblies(typeof(ChessLab.Web.Client._Imports).Assembly);

        app.MapHub<GameHub>("/hubs/game");

        app.MapGet("/Account/Login/{provider}", (string provider, string? returnUrl, SignInSettings settings) =>
            settings.FindEnabled(provider) is { } scheme
                ? Results.Challenge(new AuthenticationProperties { RedirectUri = LocalUrlOrHome(returnUrl) }, [scheme])
                : Results.NotFound());

        app.MapGet("/Account/Link/{provider}", (string provider, ClaimsPrincipal user, SignInSettings settings) =>
            settings.FindEnabled(provider) is { } scheme
                ? Results.Challenge(LinkProperties(user), [scheme])
                : Results.NotFound())
            .RequireAuthorization();

        app.MapPost("/Account/Unlink/{provider}", async (string provider, HttpContext http, AccountFlow flow, SignInSettings settings) =>
        {
            if (settings.FindEnabled(provider) is not { } key || AccountPrincipal.UserIdOf(http.User) is not { } userId)
                return Results.LocalRedirect(AccountFlow.AccountPage);
            return Results.LocalRedirect(await flow.UnlinkAsync(http, userId, key));
        })
            .RequireAuthorization();

        app.MapPost("/Account/Logout", async (HttpContext http, string? returnUrl) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.LocalRedirect(LocalUrlOrHome(returnUrl));
        });

        if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("E2E_TEST_AUTH"))
        {
            MapTestAuth(app);
        }

        return app;
    }

    private const string LichessUnusedSecret = "lichess-public-client";

    private static void ConfigureExternal(OAuthOptions options, string provider)
    {
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Events.OnCreatingTicket = async context =>
        {
            var login = ExternalLogins.From(provider, context.Principal!);
            var flow = context.HttpContext.RequestServices.GetRequiredService<AccountFlow>();
            context.Principal = await flow.CompleteExternalAsync(context.HttpContext, context.Properties, login);
        };
    }

    private static HttpClient LichessBackchannel()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ChessLab (+https://chess.games.witko.net)");
        return client;
    }

    private static AuthenticationProperties LinkProperties(ClaimsPrincipal user)
    {
        var properties = new AuthenticationProperties { RedirectUri = AccountFlow.AccountPage };
        properties.Items[AccountFlow.LinkUserItem] = AccountPrincipal.UserIdOf(user)?.ToString();
        return properties;
    }

    private static void MapTestAuth(WebApplication app)
    {
        app.MapGet("/TestAuth/Login", async (HttpContext http, AccountFlow flow, string name, string? userId, string? provider, string? key) =>
        {
            var principal = provider is not null && key is not null
                ? await flow.SignInAsync(TestLogin(provider, key, name))
                : LegacyTestPrincipal(userId ?? "", name);
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
            return Results.Redirect("/");
        });

        app.MapGet("/TestAuth/Link", async (HttpContext http, AccountFlow flow, string provider, string key, string name) =>
        {
            if (AccountPrincipal.UserIdOf(http.User) is not { } userId)
                return Results.Unauthorized();
            var outcome = await flow.LinkAsync(userId, TestLogin(provider, key, name));
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, outcome.Principal);
            return Results.Redirect(outcome.RedirectUri);
        });
    }

    private static ExternalLogin TestLogin(string provider, string key, string name) =>
        new(provider, key, name, null, name, null);

    private static ClaimsPrincipal LegacyTestPrincipal(string userId, string name)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, $"test-{userId}"),
            new Claim(ClaimTypes.Name, name),
            new Claim(AccountClaims.UserId, userId),
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    private static string LocalUrlOrHome(string? returnUrl) => ReturnUrls.LocalOrHome(returnUrl);
}
