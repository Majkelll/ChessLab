using System.Security.Claims;
using ChessLab.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ChessLab.Web.Accounts;

public sealed record LinkOutcome(ClaimsPrincipal Principal, string RedirectUri);

public sealed class AccountFlow(UserService users)
{
    public const string LinkUserItem = "link-user";
    public const string AccountPage = "/account";

    public async Task<ClaimsPrincipal> SignInAsync(ExternalLogin login, CancellationToken ct = default) =>
        AccountPrincipal.For(await users.SignInAsync(login, ct));

    public async Task<LinkOutcome> LinkAsync(Guid userId, ExternalLogin login, CancellationToken ct = default)
    {
        var result = await users.LinkAsync(userId, login, ct);
        var user = await users.FindAsync(userId, ct)
            ?? throw new InvalidOperationException($"User {userId} does not exist.");
        var redirect = result == LinkResult.OwnedByOther
            ? $"{AccountPage}?error=taken-{login.Provider}"
            : AccountPage;
        return new LinkOutcome(AccountPrincipal.For(user), redirect);
    }

    public async Task<ClaimsPrincipal> CompleteExternalAsync(
        HttpContext http, AuthenticationProperties properties, ExternalLogin login)
    {
        if (properties.Items.TryGetValue(LinkUserItem, out var linkUser) && Guid.TryParse(linkUser, out var linkUserId))
        {
            var current = await http.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            if (AccountPrincipal.UserIdOf(current.Principal) == linkUserId)
            {
                var outcome = await LinkAsync(linkUserId, login, http.RequestAborted);
                properties.RedirectUri = outcome.RedirectUri;
                return outcome.Principal;
            }
        }

        return await SignInAsync(login, http.RequestAborted);
    }

    public async Task<string> UnlinkAsync(HttpContext http, Guid userId, string provider)
    {
        var result = await users.UnlinkAsync(userId, provider, http.RequestAborted);
        if (result == UnlinkResult.LastLogin)
            return $"{AccountPage}?error=last-login";

        if (result == UnlinkResult.Unlinked && await users.FindAsync(userId, http.RequestAborted) is { } user)
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, AccountPrincipal.For(user));

        return AccountPage;
    }
}
