# Design

## Context

See proposal.md for motivation and specs for behavior. Current shape that the design has to bend:

- `Program.CreateApp` registers cookie plus Google, with `DefaultChallengeScheme = Google`. `GET /Account/Login` challenges Google directly. `OnCreatingTicket` calls `UserService.UpsertFromGoogleLoginAsync` and adds the `buid` claim. The name claim comes straight from Google.
- `AppUser` holds `GoogleSubjectId` (unique index) and a required `Email`. `Email` is written but never read anywhere. `GameRecordPlayer.UserId` points at `AppUser.Id`, so keeping `AppUser.Id` stable keeps history.
- The browser client is WebAssembly with all claims serialized (`SerializeAllClaims = true`). It has no `HttpClient` to the host and reads everything from claims (`buid`, name, `urn:google:picture`). `GameHub` takes the display name from the name claim.
- Tests cannot drive real OAuth. `tests/ChessLab.Web.Tests/HubApp.cs` and the E2E fixture supply fake Google credentials and use `/TestAuth/Login`.

## Goals / Non-Goals

**Goals:**
- One ticket handler shared by all three providers, so sign-in and linking behave identically whatever the provider.
- `/account` works without adding an HTTP API or an `HttpClient` to the WebAssembly client.
- Linking can never sign the user in as someone else, and a link intent cannot be replayed onto a different session.

**Non-Goals:**
- Storing provider access tokens. Only the profile read during the callback is used.
- Antiforgery tokens on the new POST endpoint (see Risks).

## Decisions

### Provider packages
Use `AspNet.Security.OAuth.Lichess` and `AspNet.Security.OAuth.Twitch` from the AspNet.Security.OAuth.Providers project, 10.x line to match .NET 10. They already know the endpoints and map the profile to claims (Lichess `/api/account`: `id`, `username`; Twitch Helix users: `id`, `display_name`, `profile_image_url`, `email`).
Alternative: generic `AddOAuth` with hand-written user info calls. Rejected: more code for the same result, and these packages are maintained next to the ASP.NET Core releases.

Lichess: `UsePkce = true`, client id from `Authentication:Lichess:ClientId` (default `chess.games.witko.net`, Lichess accepts any unique id for public clients), no secret. If the package's option validation insists on a secret, a fixed non-empty placeholder is set, since Lichess ignores it. No `email:read` scope is requested: email is unused. Requests to lichess.org carry a `User-Agent` naming ChessLab, as the Lichess API requires.
Twitch: `Authentication:Twitch:ClientId` and `ClientSecret`; the scheme is registered only when both are set. The default `user:read:email` scope stays so the email shown on `/account` matches what Google provides.

Scheme names and URL segments: `google`, `lichess`, `twitch`, matched case-insensitively. A small provider catalogue (scheme, display name, path segment, enabled) feeds the endpoints, the chooser and `/account`, so "is Twitch offered" is decided in one place.

### Data model
```
AppUser                       UserLogin
  Id (PK)                       Id (PK)
  DisplayName                   UserId (FK -> AppUser, cascade)
  AvatarUrl?                    Provider (16)       unique (Provider, ProviderKey)
  CreatedAt                     ProviderKey         unique (UserId, Provider)
  LastLoginAt                   ProviderName        account name shown on /account
                                Email?
                                IsPrimary
                                CreatedAt, LastLoginAt
```
`GoogleSubjectId` and `Email` leave `AppUser`. Email belongs to a login: Google and Twitch report different ones and Lichess none.
Alternative: one nullable column per provider on `AppUser`. Rejected: three unique nullable indexes, no place for per-login email and name, and a fourth provider means another migration of `AppUser`.
Alternative: ASP.NET Core Identity's `AspNetUserLogins`. Rejected: pulls in the whole Identity schema and its user manager for a feature that is a single table.

### Primary login
`IsPrimary` marks the login the user was created with. Sign-in with the primary login refreshes `DisplayName` and `AvatarUrl`; sign-in with any other login only updates that login's `ProviderName`, `Email` and `LastLoginAt`. Unlinking the primary moves `IsPrimary` to the remaining login with the oldest `CreatedAt`.

### Claims issued at sign-in
The ticket principal is rebuilt from the database user instead of the provider's claims: `NameIdentifier` = `buid` value, `Name` = `AppUser.DisplayName`, `buid`, `urn:chesslab:avatar` when an avatar exists, and one `urn:chesslab:login` claim per linked login with value `provider|ProviderName` (for example `twitch|starkmajkel`).
This keeps the hub's display name and the header consistent across providers, and `/account` renders entirely from claims.
Alternative: a `GET /Account/Logins` JSON endpoint called from the WebAssembly page. Rejected: the client has no `HttpClient` today and would need one, plus loading and error states, for data that only changes on link, unlink and sign-in, the three moments the cookie is reissued anyway.

### Linking flow
```
/account [Link]--> GET /Account/Link/twitch   (RequireAuthorization)
                     Challenge("twitch", props{ Items["link-user"] = buid,
                                                RedirectUri = "/account" })
twitch callback --> OnCreatingTicket
                     linkUser = props.Items["link-user"]
                     current  = cookie principal's buid (AuthenticateAsync(cookie))
                     linkUser present and == current ?
                        yes -> UserService.LinkAsync(current, login)
                                 Linked | AlreadyMine -> principal = claims of current
                                 OwnedByOther        -> principal = claims of current,
                                                        RedirectUri = /account?error=taken-twitch
                        no  -> normal sign-in path
```
The handler always ends by signing in a principal built for the current user, so a link can never switch identity. The properties travel inside the protected OAuth state, so `link-user` cannot be forged, and comparing it with the cookie at callback time stops a link started in one session from landing in another.
Alternative: a separate cookie scheme for the external login and a second endpoint that completes the link. Rejected: more moving parts, and the single handler already has both principals at hand.

### Unlinking
`POST /Account/Unlink/{provider}` (RequireAuthorization) calls `UserService.UnlinkAsync`, which refuses when the login is the user's last one. On success the cookie is reissued with fresh claims and the user is redirected to `/account`; a refusal redirects to `/account?error=last-login`. The page maps the `error` codes to the messages in the accounts spec.

### Chooser and challenge default
`GET /Account/Login` becomes a prerendered Razor page in the client assembly (anonymous) instead of a minimal API endpoint; signed-in visitors are redirected. `GET /Account/Login/{provider}` is the minimal API challenge. The cookie scheme's `LoginPath` stays `/Account/Login`, and `DefaultChallengeScheme` becomes the cookie scheme, so protected pages and the hub redirect to the chooser with `ReturnUrl`. The chooser reads `returnUrl` case-insensitively and passes it through `LocalUrlOrHome`.

### Test strategy
Real OAuth is not exercised. `UserService` gets direct tests on SQLite (sign-in creates, primary refresh, linked login does not refresh, link outcomes, unlink last login, primary handover). Host tests in `tests/ChessLab.Web.Tests` cover the endpoints: chooser content with and without Twitch, provider redirects (Lichess URL carries `code_challenge_method=S256` and no secret), 404 for unknown or disabled providers, anonymous `/Account/Link` and `/Account/Unlink` redirect to the chooser, unlink refusal and success after `/TestAuth/Login`. To make the whole sign-in and link path testable without a provider, `/TestAuth/Login?provider=&key=&name=` and `/TestAuth/Link?provider=&key=&name=` feed a synthetic external login into the same code the ticket handler calls (Development with `E2E_TEST_AUTH` only); `/TestAuth/Login?userId=&name=` keeps its current behavior for the existing tests.

## Risks / Trade-offs

- [Unlink without an antiforgery token, like logout today] -> The auth cookie keeps the default `SameSite=Lax`, so a cross-site POST arrives without the session and is rejected as anonymous. Worst case of a same-site forgery is an unlinked login the user can link again.
- [Claims go stale between sign-ins, e.g. a login linked in another tab] -> Accepted; the spec already says claims last until the next sign-in, link or unlink. Every operation that changes logins reissues the cookie in the tab that made it.
- [Sessions issued before the deploy carry no `urn:chesslab:login` claims, so `/account` cannot list their logins] -> When the session has no login claims, `/account` shows a `Sign in again` link to the chooser instead of the rows.
- [A user creates a second account by accident, plays, then cannot link it] -> Accepted for now (merge is out of scope). The refusal message says the login is used by another ChessLab account so the user knows why.
- [Lichess or Twitch changes their profile endpoints] -> The provider packages track this; a broken provider affects only its own button, Google keeps working.
- [Twitch scheme absent in some environments] -> Every place that lists providers reads the catalogue, so no button points at an unregistered scheme.
- [SQLite databases are created with EnsureCreated and never upgraded] -> Existing local SQLite files from before this change will not have `UserLogins`; delete them, as with any earlier model change.

## Migration Plan

1. One PostgreSQL migration: create `UserLogins` with both unique indexes and the cascade FK; insert one row per existing user (`google`, `GoogleSubjectId`, `DisplayName` as `ProviderName`, `Email`, `IsPrimary = true`, `CreatedAt`, `LastLoginAt` copied from the user); drop `AppUser.GoogleSubjectId`, its index, and `Email`. The insert is raw SQL inside the migration so it runs in the same transaction as the schema change.
2. Before deploying: add `https://chess.games.witko.net/signin-twitch` and `https://localhost:7158/signin-twitch` to the Twitch app's redirect URLs, and set `Authentication__Twitch__ClientId` and `Authentication__Twitch__ClientSecret` in the production environment. Deploying without them is safe: Twitch is just not offered.
3. Deploy as usual (startup applies the migration). Existing sessions keep working: their cookies carry `buid` and a name claim, and `urn:google:picture` simply stops being read, so the avatar disappears until the next sign-in.
4. Rollback: the migration's `Down` recreates the columns and fills them back from the primary Google login. Users created through Lichess or Twitch have no Google subject, so rolling back after any of them exist requires deleting those users first; the previous image cannot represent them.
