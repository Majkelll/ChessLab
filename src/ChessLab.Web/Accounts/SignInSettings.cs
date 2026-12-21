using ChessLab.Web.Client.Accounts;

namespace ChessLab.Web.Accounts;

public sealed record SignInSettings(
    string GoogleClientId,
    string GoogleClientSecret,
    string LichessClientId,
    string? TwitchClientId,
    string? TwitchClientSecret)
{
    public const string DefaultLichessClientId = "chess.games.witko.net";

    public bool TwitchEnabled =>
        !string.IsNullOrWhiteSpace(TwitchClientId) && !string.IsNullOrWhiteSpace(TwitchClientSecret);

    public IReadOnlyList<string> EnabledProviders =>
        TwitchEnabled
            ? [SignInProviders.Google, SignInProviders.Lichess, SignInProviders.Twitch]
            : [SignInProviders.Google, SignInProviders.Lichess];

    public string? FindEnabled(string provider) =>
        EnabledProviders.SingleOrDefault(p => string.Equals(p, provider, StringComparison.OrdinalIgnoreCase));

    public static SignInSettings From(IConfiguration configuration) => new(
        Required(configuration, "Authentication:Google:ClientId"),
        Required(configuration, "Authentication:Google:ClientSecret"),
        Optional(configuration, "Authentication:Lichess:ClientId") ?? DefaultLichessClientId,
        Optional(configuration, "Authentication:Twitch:ClientId"),
        Optional(configuration, "Authentication:Twitch:ClientSecret"));

    private static string? Optional(IConfiguration configuration, string key) =>
        string.IsNullOrWhiteSpace(configuration[key]) ? null : configuration[key];

    private static string Required(IConfiguration configuration, string key) =>
        Optional(configuration, key) ?? throw new InvalidOperationException($"Missing configuration: {key}");
}
