using System.Security.Claims;

namespace ChessLab.Web.Client.Accounts;

public sealed record LinkedLogin(string Provider, string ProviderName);

public static class AccountClaims
{
    public const string UserId = "buid";
    public const string Avatar = "urn:chesslab:avatar";
    public const string Login = "urn:chesslab:login";

    public static string? AvatarOf(ClaimsPrincipal user) => user.FindFirst(Avatar)?.Value;

    public static IReadOnlyList<LinkedLogin> LoginsOf(ClaimsPrincipal user) =>
        user.FindAll(Login)
            .Select(c => c.Value.Split('|', 2))
            .Where(parts => parts.Length == 2)
            .Select(parts => new LinkedLogin(parts[0], parts[1]))
            .ToList();

    public static string LoginValue(string provider, string providerName) => $"{provider}|{providerName}";
}
