# Beacon Business Design

## Contents

- [Product](#product)
- [Accounts](#accounts)
  - [Roles and administration](#roles-and-administration)
  - [Account moderation](#account-moderation)
  - [Memorial accounts](#memorial-accounts)
  - [Account deletion](#account-deletion)
  - [Account data archives](#account-data-archives)
- [Registration and authentication](#registration-and-authentication)
  - [Registration and email](#registration-and-email)
  - [Authentication and security settings](#authentication-and-security-settings)
  - [Password reset and account recovery](#password-reset-and-account-recovery)
  - [Sessions and tokens](#sessions-and-tokens)
- [Instance operations](#instance-operations)
  - [System notifications and announcements](#system-notifications-and-announcements)
  - [Maintenance](#maintenance)
  - [Operation auditing](#operation-auditing)

## Product

Beacon is a non-commercial, open-source social community for transgender
people, licensed under [AGPL-3.0](LICENSE). Beacon is non-federated. Each
instance operates in isolation from other Beacon instances. Federation will
be considered only in the distant future.

Individual social features will be designed separately.

## Accounts

Beacon distinguishes the globally unique, read-only GUID, the editable user
ID, and the editable display name. The [identity model](ARCHITECTURE.md#user-identity)
defines user ID characters, stored casing, and case-insensitive lookup and
uniqueness.

A user ID contains at most 20 characters. Built-in reserved IDs, such as
`admin`, are unavailable, and administrators can add reserved IDs. Users can
keep changing their user ID over the life of the account, subject to a limit
of three changes per user in a rolling one-hour window.

When a user changes their ID, Beacon reserves the old ID for a configurable
period of seven days by default. During that period, the ID is unavailable to
every user and references to it can redirect to the same account. The old ID
becomes available for reuse once the reservation expires.

An email address can belong to only one account per instance. Beacon stores
email addresses with their original casing and compares them case-insensitively
for uniqueness. An existing account retains its email address and user ID during
account restrictions. The [deletion rules](#account-deletion) govern reuse after
deletion.

### Roles and administration

| Role | Account management scope |
| --- | --- |
| `Root` | Manages `Admin` and `User` accounts. An instance can have multiple `Root` accounts. |
| `Admin` | Manages `User` accounts. |
| `User` | Regular community account. |

`Root` is the highest administrative role in the application. `Root` and
`Admin` accounts cannot perform administrative actions on peers of the same role.

`Beacon.Console` runs on the instance server and has the highest administrative
privileges. It can manage the instance and accounts of any role. Granting or
revoking the `Root` role is performed through this CLI. A new instance starts
with no accounts. The server operator uses `Beacon.Console` to create the first
`Root` account.

Fine-grained administrative permissions are deferred. This includes assigning
individual administrators permission to send
[system notifications or publish system announcements](#system-notifications-and-announcements).

### Account moderation

| State | Effective restrictions | Duration |
| --- | --- | --- |
| `Banned` | Blocks sign-in, immediately revokes existing sessions and tokens, and hides the account's related content and profile details, including its avatar and display name. | Permanent by default. A ban can have an end time. |
| `Suspended` | Allows sign-in and keeps existing sessions. Community access becomes read-only as soon as the suspension takes effect. Account security operations remain available, and existing content and profile details remain visible. | Permanent or until a specified end time. |

An account can have only one of these states at a time. Banning a suspended
account ends the suspension and starts the ban. When the ban ends, the content
and profile details hidden by it become visible again. If Beacon adds private
messaging, previously sent messages remain visible to their original
participants during a ban.

An authorized administrator can ban or suspend an account during its
[deletion cooling-off period](#account-deletion).

Administrators who outrank the affected account can end a ban or suspension
early. Any `Admin` can lift a sanction on a `User`, and any `Root` can lift a
sanction on an `Admin`, regardless of which peer issued it.

### Memorial accounts

A user can designate multiple other accounts as trusted accounts. The user or
any of their designated trusted accounts can submit a memorialization request
for the user's account. For now, requests require administrator approval before
they take effect. An administrator can also set or revoke memorial status
directly.

The requester can choose whether other accounts can continue interacting with
the account during memorial status. The transition immediately revokes all
existing sessions and tokens. Sign-in is disabled for the memorialized account,
and all of its content is retained. An administrator must lift an active ban or
suspension before setting memorial status. Memorial status and the account
deletion cooling-off period are mutually exclusive.

### Account deletion

Users can request deletion of their own account. A request starts a configurable
cooling-off period of seven days by default. During this period, users can sign
in, read community content, perform account security operations, and cancel the
deletion request. Community write operations are blocked. Deletion by an
authorized administrator takes effect immediately and skips the cooling-off period.

A ban or suspension applied during the cooling-off period immediately cancels
the pending deletion request and ends its cooling-off period.

Once deletion takes effect, all existing sessions and tokens are immediately
revoked. The account's user ID is reserved permanently and its email address
becomes available for reuse. Account data enters a configurable waiting period
of 30 days by default and is deleted when that period ends. Authorized
administrators can process the retained data during this period. Account
restoration during the waiting period is currently unavailable.

### Account data archives

Users can request a one-time download of their own account data at any time
while they can sign in, including during a suspension or the deletion
cooling-off period. The archive includes [personal audit records](#operation-auditing)
and excludes authentication credentials, password hashes, and other
authentication secrets.

For now, the application's full-account archive download is available through
the account owner's self-service flow. Administrator permissions to process data
do not grant unrestricted downloads of user archives. This application download
restriction leaves `Beacon.Console` and its server-side privileges unaffected.
Account deletion has no separate archive-handling step. Archiving preserves
the original cleanup deadline for retained account data.

## Registration and authentication

### Registration and email

An instance can disable self-registration, require an invitation, or allow
public registration. Administrators can create accounts in any mode. Beacon
generates a random initial password for each administrator-created account. The
administrator arranges private delivery of that password outside Beacon. The
initial password has no expiration. The user must change it on first sign-in.

#### Invitations

The instance configures who can issue invitations and can set separate rules
for the kinds of invitations administrators and regular users can issue. The
permitted number of uses, expiration, revocation, and email binding can each
be configured independently. Submitting a registration application consumes
one use of the invitation.

#### Email verification and changes

If email delivery is enabled, users verify their email address before completing
self-registration. Users with an unverified address must verify it at their
next sign-in before accessing the community. This applies to administrator-created
accounts and accounts created before email delivery was enabled.

If email delivery is disabled, public and invitation registration remain
available according to the registration mode. A user's email address remains
unverified, and the user can use community features subject to their account
status.

Changing an email address requires verification of both the old and new
addresses when email delivery is enabled. When email delivery is disabled, the
user can change the address directly.

Email verification codes are used across flows, including registration,
email changes, and account recovery. Administrators can configure their
lifetime, resend interval, and attempt limit. The defaults are 10 minutes,
60 seconds, and five attempts, respectively. Resending a code invalidates the
previous code immediately.

#### Bot challenges

Administrators can configure a bot challenge, such as a Cloudflare challenge,
per flow. This includes public registration, invitation registration, sign-in,
and account recovery. If a configured challenge service is unavailable, the
affected flows stop until the challenge can be completed.

#### Registration review

After completing the required verification steps, including email verification
when email delivery is enabled, applicants answer a question if registration
questions are enabled. Every self-registration application then waits for manual
review. An administrator decides whether to approve the application.

Pending and rejected applications reserve their email address and user ID. An
administrator can close an application, correct its outcome, or release its
reserved email address and user ID. Rejected applicants cannot reapply for now.
If email delivery is enabled, Beacon sends the applicant the review outcome by
email. Applicants can also check the outcome by attempting to sign in. Beacon
reports pending review or rejection, and approved applicants proceed through
normal sign-in.

Administrators can enable or disable registration questions. They can configure
a single question or a pool of questions. Applicants receive either a fixed
question chosen by an administrator or one question selected at random from the
pool, depending on the instance configuration.

Automated answer checking and multiple-choice questions are deferred.

### Authentication and security settings

When sign-in requires an account identifier, it accepts `@example` or
`#GUID`. Email addresses are unavailable as sign-in identifiers.

Every account must have a password. A passkey is an independent passwordless
sign-in method. When ordinary two-factor authentication (2FA) is enabled,
password sign-in requires TOTP. Passkey sign-in can complete directly in that
mode.

Users can enable or disable ordinary 2FA. To enable advanced security
protection, the user must bind and verify TOTP and confirm that they have saved
their recovery codes. While advanced security protection is active, 2FA must
remain enabled and passkey sign-in also requires TOTP.

| Security action | Required verification |
| --- | --- |
| Disable ordinary 2FA | Password. Advanced security protection must be off. |
| Remove a passkey | Password or TOTP. |
| Generate a new set of recovery codes from account settings | Passkey, TOTP, or password. |
| Disable advanced security protection | Password and either TOTP or a passkey. If email delivery is enabled, also verify the current email address. Ordinary 2FA stays enabled after this action. |

### Password reset and account recovery

Password reset is a separate self-service email flow. Completing the reset
revokes existing sessions and their tokens. The account's TOTP, passkeys, and
advanced security protection remain in effect. Users who need administrator
assistance arrange it privately outside Beacon.

Recovery codes are used exclusively in the dedicated account recovery flow.
Each code consists of exactly 64 uppercase ASCII letters or digits (`A-Z`,
`0-9`). An instance issues 10 codes per set by default. Administrators can
configure the number of codes and the recovery session lifetime, which
defaults to 30 minutes from session creation.

When email delivery is enabled, account recovery requires both email
verification and a valid recovery code. When email delivery is disabled,
validating a recovery code is sufficient. The code is single-use and is
consumed as soon as verification succeeds and Beacon establishes the recovery
session.

The dedicated recovery session allows the user to reset their password and
rebind TOTP. Completing recovery revokes all existing sessions and their tokens,
invalidates the remaining recovery codes, and issues a new set. Existing
passkeys remain bound to the account, and the user can remove them through
account settings.

### Sessions and tokens

| Setting | Default |
| --- | --- |
| Access Token lifetime | 15 minutes |
| Refresh Token lifetime | 30 days |

Both token lifetimes are configurable. Beacon rotates the Refresh Token on each
successful refresh, extending the session with a new Refresh Token lifetime.
The previous Refresh Token becomes invalid immediately. Completing account
recovery or signing out of all devices immediately revokes all existing sessions
and invalidates their Access and Refresh Tokens.

## Instance operations

### System notifications and announcements

Each account has its own inbox for in-app system notifications. All administrators
can send system notifications and publish system announcements.

System announcements appear in a shared inbox available to all accounts. The
inbox retains previous announcements alongside new ones.

### Maintenance

While maintenance mode is active, regular community pages show a public
maintenance page accessible without signing in. It displays the instance's
single maintenance announcement. Regular-user API requests return a
maintenance-mode response. The maintenance announcement appears only while
maintenance mode is active.

Regular-user sign-in and token refresh are paused during maintenance. Existing
[sessions](#sessions-and-tokens) expire on their normal
schedule. When maintenance ends, users with valid sessions can resume using
the community. Users whose sessions have expired must sign in again.

Administrators can sign in through the dedicated administration entry during
maintenance. They can toggle maintenance mode through the administration API or
interface and edit the announcement through the administration interface.
Normal authentication and audit rules apply to administrative operations.

Background tasks continue to run, including account data cleanup, sanction
expiry, and notification delivery.

### Operation auditing

Every operation generates an audit record, including operations performed by
administrators. Beacon keeps personal and administrative audit records separate.

- **Personal audit.** Only the account owner can view records of their own
  operations, including account security actions. Personal audit records are
  deleted with the rest of the account data at the end of the
  [cleanup waiting period](#account-deletion).
- **Administrative audit.** Any administrator can view and search the account
  and system management actions performed by other administrators. Actions
  performed through `Beacon.Console` are marked as `Console` in this audit log.

Administrative audit records associated with a deleted account have a separate
retention period of 30 days by default after account deletion. This period can
be configured independently of the account data retention period.

Only `Beacon.Console` can manually clear audit logs. This restriction applies
to every administrator role in the application, including `Root`.
