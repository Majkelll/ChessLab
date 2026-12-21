# Proposal

## Why

ChessLab players are chess and streaming people, and many of them have a Lichess or Twitch account but would rather not sign in with Google. Today Google is the only way in, and the user record, the session claims and the UI all assume it.

## What Changes

- Add Lichess sign-in (OAuth 2 authorization code with PKCE, public client, no secret) and Twitch sign-in (OAuth 2 with a client secret) next to Google.
- `GET /Account/Login` stops challenging Google directly and shows a provider chooser with three buttons. `GET /Account/Login/{provider}` issues the challenge. Anonymous visitors opening a protected page land on the chooser.
- Every external login (provider, provider key) belongs to exactly one user. A first sign-in with a login nobody owns creates a new, separate user. No accounts are ever joined by email.
- New `/account` page for signed-in users: shows the user's linked logins, lets them link another provider and unlink a provider while at least one other login remains.
- Linking a login that already belongs to a different user is refused with a message. Merging two existing users is out of scope for now.
- The user's display name and avatar come from the login the user was created with (the primary login) and are refreshed only when signing in with it. The session name claim carries the stored display name, and a provider-neutral avatar claim `urn:chesslab:avatar` replaces `urn:google:picture`.
- **BREAKING** (data): `AppUser.GoogleSubjectId` and `AppUser.Email` move to a new `UserLogins` table. A migration copies every existing user's Google login there as the primary login, so existing users keep their identity and history.
- Twitch credentials (`Authentication:Twitch:ClientId`, `Authentication:Twitch:ClientSecret`) are optional: without them the Twitch button is not offered. Lichess needs only a client id, defaulting to the production host name.
- Landing page, not-authorized message, Privacy and Terms texts stop saying the account is a Google account.

## Capabilities

### New Capabilities
- `accounts`: the `/account` page, linked logins, linking another provider, unlinking, and refusing a login owned by another user.

### Modified Capabilities
- `authentication`: sign-in through Google, Lichess or Twitch via a provider chooser, user lookup by external login instead of Google subject, primary-login rules for display name and avatar, provider-neutral claims, `/account` added to protected pages.
- `hosting-and-persistence`: optional Twitch and Lichess configuration, and the persisted data model gains user logins unique per provider and provider key.

### Out of scope
- Merging two existing users and their game history.
- Joining accounts automatically by email.
- Choosing a display name or avatar on `/account`.
- Using Lichess or Twitch APIs beyond reading the signed-in profile (no games import, no stream status).

## Impact

- `src/ChessLab.Data`: new `UserLogin` entity, `AppUser` loses `GoogleSubjectId` and `Email`, `UserService` gains sign-in, link and unlink operations, new PostgreSQL migration with data copy.
- `src/ChessLab.Web/Program.cs`: `AddLichess` and `AddTwitch` schemes, shared ticket handling for all three providers, new endpoints `/Account/Login/{provider}`, `/Account/Link/{provider}`, `POST /Account/Unlink/{provider}`, default challenge goes to the chooser.
- `src/ChessLab.Web.Client`: chooser page, `/account` page, `LoginDisplay`, `Routes.razor`, `Home`, `Privacy`, `Terms`.
- New NuGet packages `AspNet.Security.OAuth.Lichess` and `AspNet.Security.OAuth.Twitch` (10.x line, matching .NET 10).
- Configuration: production needs `Authentication__Twitch__ClientId` and `Authentication__Twitch__ClientSecret`; `docker-compose.yml` passes them through when set. Twitch app redirect URLs: `https://chess.games.witko.net/signin-twitch` and `https://localhost:7158/signin-twitch`.
- Tests: `tests/ChessLab.Web.Tests` (endpoints, user service), `tests/ChessLab.E2E.Tests/Tests/AuthenticationTests.cs` (chooser instead of a direct Google redirect).
- Real provider round trips stay a known gap with no automated check, as Google is today.
