using System.Security.Claims;
using ChessLab.Data;
using ChessLab.Web.Client.Accounts;

namespace ChessLab.Web.Accounts;

public static class AccountPrincipal
{
    public const string AuthenticationType = "ChessLab";

    public static ClaimsPrincipal For(AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(AccountClaims.UserId, user.Id.ToString()),
        };
        if (!string.IsNullOrEmpty(user.AvatarUrl))
            claims.Add(new Claim(AccountClaims.Avatar, user.AvatarUrl));
        claims.AddRange(user.Logins
            .OrderBy(l => l.CreatedAt)
            .Select(l => new Claim(AccountClaims.Login, AccountClaims.LoginValue(l.Provider, l.ProviderName))));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, AuthenticationType));
    }

    public static Guid? UserIdOf(ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(AccountClaims.UserId), out var id) ? id : null;
}
