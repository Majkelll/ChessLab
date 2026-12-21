# Tasks

## 1. Data model and user service

- [x] 1.1 Add `UserLogin` (Provider max 16, ProviderKey, ProviderName, Email nullable, IsPrimary, CreatedAt, LastLoginAt, cascade FK to `AppUser`) with unique indexes on (Provider, ProviderKey) and (UserId, Provider); remove `GoogleSubjectId` and `Email` from `AppUser`; verify `dotnet build ChessLab.slnx -c Release` succeeds
- [x] 1.2 Generate the PostgreSQL migration and add raw SQL that copies every existing user's Google subject, email and display name into `UserLogins` as the primary login before the columns are dropped, with a `Down` that fills them back from the primary Google login; verify by applying it to a local PostgreSQL holding a pre-change user and checking the user keeps id, name and history and gains one primary `google` login
- [x] 1.3 Replace `UpsertFromGoogleLoginAsync` with `SignInAsync(ExternalLogin)` in `UserService`: find by (provider, key), create user plus primary login when absent, refresh name and avatar only for the primary login, never match by email; verify with new tests in `tests/ChessLab.Web.Tests` on SQLite (first sign-in, returning primary, returning linked login leaves name, same email on another provider creates a second user, Google without name or email)
- [x] 1.4 Add `LinkAsync(userId, ExternalLogin)` returning Linked, AlreadyMine or OwnedByOther, and `UnlinkAsync(userId, provider)` returning Unlinked, NotLinked or LastLogin with primary handover to the oldest remaining login; verify with tests covering every outcome and that a refused link changes neither user

## 2. Providers and sign-in endpoints

- [x] 2.1 Add `AspNet.Security.OAuth.Lichess` and `AspNet.Security.OAuth.Twitch` (10.x) to `src/ChessLab.Web`; verify restore and build succeed
- [x] 2.2 Add a provider catalogue (google, lichess, twitch; display name; enabled flag with Twitch enabled only when both Twitch keys are non-blank) and register `AddLichess` (PKCE, client id from `Authentication:Lichess:ClientId` default `chess.games.witko.net`, ChessLab `User-Agent`, `/signin-lichess`) and `AddTwitch` (`/signin-twitch`) only when enabled; verify host tests that the host starts with Twitch keys missing or half set
- [x] 2.3 Move ticket handling for all three schemes into one handler that maps provider claims to an external login, calls `UserService.SignInAsync` and rebuilds the principal from the stored user (`NameIdentifier`, `Name` = display name, `buid`, `urn:chesslab:avatar`, one `urn:chesslab:login` claim per login); verify through the `/TestAuth/Login?provider=` path in task 2.5
- [x] 2.4 Map `GET /Account/Login/{provider}` (404 for unknown or disabled providers, `returnUrl` through `LocalUrlOrHome`), set `DefaultChallengeScheme` to the cookie scheme with `LoginPath` `/Account/Login`; verify host tests: Lichess redirect goes to `https://lichess.org/oauth` with `code_challenge_method=S256` and no `client_secret`, Google redirect still goes to Google, `twitch` and `github` give 404 when not configured, anonymous `/hubs/game` and protected pages redirect to `/Account/Login`
- [x] 2.5 Extend `/TestAuth/Login` with `provider`, `key`, `name` that run the real sign-in path, keeping `userId`/`name` behavior; verify host tests that two calls with the same login give one user and the same `buid`, and that the existing `userId` tests still pass
- [x] 2.6 Update `tests/ChessLab.Web.Tests/HubApp.cs` and `tests/ChessLab.E2E.Tests/Infrastructure/WebAppFixture.cs` configuration to include Twitch test credentials where a test needs Twitch enabled; verify `dotnet test tests/ChessLab.Web.Tests` passes

## 3. Linking and unlinking

- [x] 3.1 Map `GET /Account/Link/{provider}` (requires auth; challenge with `link-user` = current `buid` in the protected properties, return to `/account`) and handle link callbacks in the shared handler: only when `link-user` equals the cookie user's `buid`, call `LinkAsync` and always sign in the current user, redirecting to `/account?error=taken-{provider}` on OwnedByOther; verify host tests that anonymous `/Account/Link/twitch` redirects to the chooser and unknown providers give 404
- [x] 3.2 Add `/TestAuth/Link?provider=&key=&name=` that runs the same link path for the signed-in user; verify host tests: link of a free login adds it and keeps `buid` and name, linking own login is a no-op, linking another user's login leaves both users unchanged and redirects with `error=taken-lichess`, and later `/TestAuth/Login` with either login gives the same `buid`
- [x] 3.3 Map `POST /Account/Unlink/{provider}` (requires auth) that calls `UnlinkAsync`, reissues the cookie with fresh claims on success and redirects to `/account` or `/account?error=last-login`; verify host tests for unlinking one of two logins (a later sign-in with it creates a new user), refusing the last login, a not-linked provider, and primary handover

## 4. Browser client

- [x] 4.1 Add the chooser page at `/Account/Login` (anonymous; `Sign in with Google`, `Sign in with Lichess`, `Sign in with Twitch` in that order, Twitch only when enabled, each passing `returnUrl`; signed-in visitors redirected to the local return URL or `/`), with `data-testid` on each button; verify E2E test that the chooser lists the providers and links carry `returnUrl`
- [x] 4.2 Add `/account` (authorized): display name, avatar, one row per enabled provider from `urn:chesslab:login` claims with `Unlink` (hidden for the only login) or `Link`, messages for `error=taken-{provider}` and `error=last-login`, and a `Sign in again` link when the session has no login claims; verify E2E tests: a user signed in via `/TestAuth/Login?provider=google` sees Google linked, links Lichess through `/TestAuth/Link`, sees both rows, unlinks Lichess, and sees no `Unlink` on the last row
- [x] 4.3 Update `LoginDisplay.razor` (name links to `/account`, avatar from `urn:chesslab:avatar`, anonymous `Sign in` link to `/Account/Login`) and the not-authorized block in `Routes.razor`; verify E2E tests that the header links to `/account` and an anonymous visit to `/room/AAAAAA` and `/game/AAAAAA` lands on the chooser
- [x] 4.4 Rewrite the Google-only wording in `Home.razor`, `Privacy.razor` (what Lichess and Twitch share, where to revoke access) and `Terms.razor`; verify by reading the pages in the running app and that no page text says the account is a Google account
- [x] 4.5 Update `tests/ChessLab.E2E.Tests/Tests/AuthenticationTests.cs` for the chooser (landing shows `Sign in`, protected pages go to `/Account/Login` instead of `accounts.google.com`); verify `dotnet test tests/ChessLab.E2E.Tests --filter "Category!=LongGame"` passes

## 5. Configuration and documentation

- [x] 5.1 Add `Authentication:Lichess:ClientId` and empty `Authentication:Twitch` keys to `appsettings.json` and pass `TWITCH_CLIENT_ID` and `TWITCH_CLIENT_SECRET` through `docker-compose.yml` as optional variables; verify `docker compose config` succeeds with and without them set
- [x] 5.2 Update the Required configuration, Known gaps (real Lichess and Twitch round trips, the data-copy migration) and Tech stack lines in `openspec/config.yaml` and note the production URL `https://chess.games.witko.net/` there, describing the web deployment only generically (no hosting provider named); verify `openspec validate --all --strict --no-interactive` passes

## 6. Integration checks

- [x] 6.1 Run `dotnet test tests/ChessLab.Core.Tests`, `dotnet test tests/ChessLab.Web.Tests` and the E2E suite without long games; verify all pass
- [ ] 6.2 Sign in by hand on `https://localhost:7158` with Google, Lichess and Twitch, link and unlink each, and check `/account`, the header name and avatar; record the result in the PR description

## Workflow follow-up

- Before deploying: add `https://chess.games.witko.net/signin-twitch` and `https://localhost:7158/signin-twitch` to the Twitch app redirect URLs and set `Authentication__Twitch__ClientId` and `Authentication__Twitch__ClientSecret` in the production environment.
- After deploying: sign in on production with each provider once.
- Archive the change after review.
