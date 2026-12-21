using Microsoft.AspNetCore.Components;

namespace ChessLab.Web.Client.Accounts;

public sealed record SignInProvider(string Key, string DisplayName);

public sealed class SignInProviders
{
    public const string Google = "google";
    public const string Lichess = "lichess";
    public const string Twitch = "twitch";

    public static readonly IReadOnlyList<SignInProvider> All =
    [
        new(Google, "Google"),
        new(Lichess, "Lichess"),
        new(Twitch, "Twitch"),
    ];

    [PersistentState]
    public List<string> Enabled { get; set; } = [];

    public IEnumerable<SignInProvider> Offered => All.Where(p => Enabled.Contains(p.Key));

    public SignInProvider? FindOffered(string key) =>
        Offered.SingleOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));

    public static string DisplayNameOf(string key) =>
        All.SingleOrDefault(p => p.Key == key)?.DisplayName ?? key;
}
