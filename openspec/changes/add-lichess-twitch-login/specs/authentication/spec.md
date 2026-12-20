# Spec Delta

## RENAMED Requirements

- FROM: `### Requirement: Google sign-in`
- TO: `### Requirement: External sign-in`

- FROM: `### Requirement: User record upsert on sign-in`
- TO: `### Requirement: User record on sign-in`

## MODIFIED Requirements

### Requirement: External sign-in
The system SHALL authenticate users through Google, Lichess or Twitch OAuth (apart from the test-only sign-in below) and SHALL keep the session in an authentication cookie. `GET /Account/Login/{provider}` with provider `google`, `lichess` or `twitch` SHALL issue that provider's challenge, returning to `returnUrl` when it is a local path and to `/` otherwise. Callback paths SHALL be `/signin-google`, `/signin-lichess` and `/signin-twitch`. All session claims SHALL be made available to the browser client.

#### Scenario: Login without a return URL
- **WHEN** a visitor requests `GET /Account/Login/google`
- **THEN** the visitor is redirected to Google sign-in
- **AND** a successful sign-in returns the visitor to `/`

#### Scenario: Lichess login
- **WHEN** a visitor requests `GET /Account/Login/lichess`
- **THEN** the visitor is redirected to `https://lichess.org/oauth` with an S256 code challenge and no client secret

#### Scenario: Twitch login
- **WHEN** Twitch credentials are configured and a visitor requests `GET /Account/Login/twitch`
- **THEN** the visitor is redirected to `https://id.twitch.tv/oauth2/authorize`

#### Scenario: Twitch not configured
- **WHEN** Twitch credentials are not configured and a visitor requests `GET /Account/Login/twitch`
- **THEN** the response is 404

#### Scenario: Unknown provider
- **WHEN** a visitor requests `GET /Account/Login/github`
- **THEN** the response is 404

#### Scenario: User record changes during a session
- **WHEN** a signed-in user's record changes
- **THEN** the session keeps the claims it was issued with until the user signs in again, links a login or unlinks a login

#### Scenario: Login with an external return URL
- **WHEN** a visitor requests `GET /Account/Login/google?returnUrl=https://example.com` or `returnUrl=//example.com`
- **THEN** a successful sign-in returns the visitor to `/`

#### Scenario: Anonymous visitor opens a protected page
- **WHEN** an anonymous visitor opens `/room/AAAAAA` or `/game/AAAAAA`
- **THEN** the visitor is sent to the provider chooser at `/Account/Login` with the page as the return URL

### Requirement: User record on sign-in
The system SHALL find the user owning the external login (provider and provider account identifier) on every sign-in, creating a new user with that login as its primary login when nobody owns it. It SHALL never match users by email. The session SHALL carry a `buid` claim with the user's identifier, a name claim with the stored display name and, when the user has an avatar, claim `urn:chesslab:avatar`.

#### Scenario: First sign-in
- **WHEN** an external login that no user owns signs in
- **THEN** a user is stored with a new identifier, the provider's display name and avatar URL, and the login as its primary login
- **AND** creation time and last login time are both set to the current time

#### Scenario: Returning sign-in
- **WHEN** a user signs in with their primary login
- **THEN** display name and avatar URL are overwritten with the values from the provider
- **AND** last login time is updated
- **AND** the user identifier and creation time are unchanged

#### Scenario: Returning sign-in with a linked login
- **WHEN** a user signs in with a login that is not their primary login
- **THEN** display name and avatar URL are left unchanged
- **AND** the session name claim is the stored display name, not the name from that provider

#### Scenario: Same email on two providers
- **WHEN** a Twitch login reports the same email as an existing user's Google login and no user owns the Twitch login
- **THEN** a new, separate user is created

#### Scenario: Google supplies no name
- **WHEN** the Google profile has no name claim
- **THEN** the email is stored as the user's display name

#### Scenario: Google supplies no email
- **WHEN** the Google profile has no email claim
- **THEN** the Google login is stored without an email

#### Scenario: Lichess profile
- **WHEN** a Lichess account signs in for the first time
- **THEN** the Lichess username is stored as the display name and the user has no avatar

#### Scenario: Twitch profile
- **WHEN** a Twitch account signs in for the first time
- **THEN** the Twitch display name is stored as the display name and the Twitch profile image URL as the avatar

### Requirement: Protected surfaces
The system SHALL require an authenticated user for the game hub at `/hubs/game` and for every page except the landing page, the provider chooser, the not-found page, the error page, the privacy page and the terms page. `GET /hc` is public. Protection is declared per page; there is no fallback policy.

#### Scenario: Anonymous landing page
- **WHEN** an anonymous visitor opens `/`
- **THEN** the landing pitch and a `Sign in` link to `/Account/Login` are shown

#### Scenario: Signed-in header
- **WHEN** a signed-in user views any page
- **THEN** the user's display name, their avatar when the session carries one, and a `Log out` button are shown

#### Scenario: In-app navigation without a session
- **WHEN** the browser client routes to a protected page without an authenticated user
- **THEN** the page shows `You need to sign in to view this page.` and a `Sign in` link to `/Account/Login`

### Requirement: Test-only sign-in
The system SHALL expose `GET /TestAuth/Login?userId=&name=` only in the Development environment and only when configuration value `E2E_TEST_AUTH` is true. The endpoint SHALL sign in a user whose `buid` claim equals `userId` and whose name equals `name`, then redirect to `/`. It SHALL NOT create a user record and SHALL NOT validate `userId`. Given `provider`, `key` and `name` instead of `userId`, it SHALL sign in exactly as a real sign-in with that external login would, and `GET /TestAuth/Link?provider=&key=&name=` SHALL link exactly as a real link would.

#### Scenario: Flag disabled
- **WHEN** `E2E_TEST_AUTH` is absent or false
- **THEN** `/TestAuth/Login` and `/TestAuth/Link` are not mapped

#### Scenario: Flag set outside Development
- **WHEN** `E2E_TEST_AUTH` is true and the environment is not Development
- **THEN** `/TestAuth/Login` and `/TestAuth/Link` are not mapped

#### Scenario: Test sign-in with an external login
- **WHEN** `/TestAuth/Login?provider=twitch&key=123&name=Ada` is requested twice
- **THEN** one user record with a Twitch login `123` exists and both sessions carry its `buid`

#### Scenario: Test link
- **WHEN** a user signed in through `/TestAuth/Login?provider=google&key=g1&name=Ada` requests `/TestAuth/Link?provider=lichess&key=ada&name=ada`
- **THEN** the user has both logins and lands on `/account`

## ADDED Requirements

### Requirement: Provider chooser
The system SHALL serve `GET /Account/Login` to anonymous visitors as a page with one sign-in button per offered provider, in the order Google, Lichess, Twitch, each leading to `/Account/Login/{provider}` with the same `returnUrl`. Twitch SHALL be offered only when its credentials are configured. A signed-in visitor SHALL be redirected to `returnUrl` when it is a local path and to `/` otherwise.

#### Scenario: All providers configured
- **WHEN** an anonymous visitor opens `/Account/Login?returnUrl=/lobby`
- **THEN** buttons `Sign in with Google`, `Sign in with Lichess` and `Sign in with Twitch` are shown
- **AND** each links to its provider path with `returnUrl=/lobby`

#### Scenario: Twitch not configured
- **WHEN** Twitch credentials are not configured and an anonymous visitor opens `/Account/Login`
- **THEN** only the Google and Lichess buttons are shown

#### Scenario: Already signed in
- **WHEN** a signed-in user opens `/Account/Login?returnUrl=/lobby`
- **THEN** the user is redirected to `/lobby`
