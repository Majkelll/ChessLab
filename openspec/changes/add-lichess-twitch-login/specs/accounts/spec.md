# Spec Delta

## Purpose

Let a signed-in user see which external logins (Google, Lichess, Twitch) open their account, link another provider to it, and unlink one they no longer want.

## ADDED Requirements

### Requirement: Account page
The system SHALL serve `/account` to signed-in users only. It SHALL show the user's display name, their avatar when they have one, and one row per offered provider: the linked login's provider name and account name with an `Unlink` button, or a `Link` button when that provider is not linked.

#### Scenario: User with one Google login
- **WHEN** a user whose only login is Google opens `/account`
- **THEN** the Google row shows the Google account name
- **AND** the Lichess and Twitch rows show a `Link` button

#### Scenario: Twitch not configured
- **WHEN** Twitch credentials are not configured and a user opens `/account`
- **THEN** no Twitch row is shown

#### Scenario: Anonymous visitor
- **WHEN** an anonymous visitor opens `/account`
- **THEN** the visitor is sent to the provider chooser at `/Account/Login`

#### Scenario: Header link
- **WHEN** a signed-in user views any page
- **THEN** the header shows their display name as a link to `/account`

### Requirement: Linking a login
The system SHALL link a provider through `GET /Account/Link/{provider}`, which requires a signed-in user and issues that provider's challenge. On return, a login nobody owns SHALL be added to the signed-in user and the user SHALL land on `/account` still signed in as the same user.

#### Scenario: Linking Twitch to a Google user
- **WHEN** a user signed in through Google links a Twitch login that no user owns
- **THEN** the Twitch login is added to that user
- **AND** the user lands on `/account` with the same user identifier, display name and game history
- **AND** later sign-ins with either login open the same user

#### Scenario: Linking a login the user already has
- **WHEN** a user links a login that already belongs to them
- **THEN** nothing changes and the user lands on `/account`

#### Scenario: Unknown provider
- **WHEN** a signed-in user requests `GET /Account/Link/github`
- **THEN** the response is 404

#### Scenario: Anonymous caller
- **WHEN** an anonymous visitor requests `GET /Account/Link/twitch`
- **THEN** no provider challenge is issued and the visitor is sent to the provider chooser

### Requirement: Login owned by another user
The system SHALL refuse to link a login that already belongs to a different user. Neither user SHALL change, the signed-in user SHALL stay signed in as themselves, and `/account` SHALL show `This Twitch account is already used by another ChessLab account.` with the provider's name in place of Twitch.

#### Scenario: Linking someone else's Lichess login
- **WHEN** user A links a Lichess login that belongs to user B
- **THEN** the Lichess login stays with user B
- **AND** user A lands on `/account` signed in as user A
- **AND** the page shows `This Lichess account is already used by another ChessLab account.`

### Requirement: Unlinking a login
The system SHALL unlink a provider on `POST /Account/Unlink/{provider}` for a signed-in user who has at least one other login, then redirect to `/account`. It SHALL refuse to unlink the user's last login.

#### Scenario: Unlinking one of two logins
- **WHEN** a user with Google and Twitch logins unlinks Twitch
- **THEN** the Twitch login is removed from the user
- **AND** a later Twitch sign-in with that account creates a new, separate user

#### Scenario: Unlinking the last login
- **WHEN** a user whose only login is Google posts to `/Account/Unlink/google`
- **THEN** the login is kept
- **AND** `/account` shows `You cannot unlink your only sign-in method.`
- **AND** the page shows no `Unlink` button for that row

#### Scenario: Unlinking a provider that is not linked
- **WHEN** a user without a Lichess login posts to `/Account/Unlink/lichess`
- **THEN** nothing changes and the user lands on `/account`

#### Scenario: Unlinking the primary login
- **WHEN** a user unlinks the login they were created with
- **THEN** their oldest remaining login becomes the primary login
- **AND** their display name and avatar stay as they were until they next sign in with the new primary login
