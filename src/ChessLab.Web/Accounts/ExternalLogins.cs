using System.Security.Claims;
using ChessLab.Data;
using ChessLab.Web.Client.Accounts;

namespace ChessLab.Web.Accounts;

public static class ExternalLogins
{
    public const string GooglePicture = "urn:google:picture";
    public const string TwitchDisplayName = "urn:twitch:displayname";
    public const string TwitchProfileImage = "urn:twitch:profileimageurl";

    public static ExternalLogin From(string provider, ClaimsPrincipal principal)
    {
        var key = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException($"The {provider} profile has no identifier.");
        var email = principal.FindFirstValue(ClaimTypes.Email);
        var name = principal.FindFirstValue(ClaimTypes.Name);

        return provider switch
        {
            SignInProviders.Google => FromGoogle(key, email, name, principal.FindFirstValue(GooglePicture)),
            SignInProviders.Lichess => new ExternalLogin(provider, key, name ?? key, email, name ?? key, null),
            SignInProviders.Twitch => FromTwitch(key, email, principal.FindFirstValue(TwitchDisplayName) ?? name ?? key,
                principal.FindFirstValue(TwitchProfileImage)),
            _ => throw new InvalidOperationException($"Unknown sign-in provider {provider}."),
        };
    }

    private static ExternalLogin FromGoogle(string key, string? email, string? name, string? picture)
    {
        var displayName = name ?? email ?? "";
        return new ExternalLogin(SignInProviders.Google, key, email ?? displayName, email, displayName, picture);
    }

    private static ExternalLogin FromTwitch(string key, string? email, string displayName, string? image) =>
        new(SignInProviders.Twitch, key, displayName, email, displayName, string.IsNullOrEmpty(image) ? null : image);
}
