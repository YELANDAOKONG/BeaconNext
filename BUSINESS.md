# Beacon Business Design

## Contents

- [Product](#product)
- [Accounts](#accounts)
  - [Roles and administration](#roles-and-administration)
  - [Instance administration](#instance-administration)
  - [Account state permissions](#account-state-permissions)
  - [Account moderation](#account-moderation)
  - [Memorial accounts](#memorial-accounts)
  - [Account deletion](#account-deletion)
  - [Account data archives](#account-data-archives)
- [Registration and authentication](#registration-and-authentication)
  - [Registration and email](#registration-and-email)
  - [Authentication and security settings](#authentication-and-security-settings)
  - [Password policy and management](#password-policy-and-management)
  - [Password reset and account recovery](#password-reset-and-account-recovery)
  - [Sign-in protection](#sign-in-protection)
  - [Sessions and tokens](#sessions-and-tokens)
  - [Devices and login history](#devices-and-login-history)
  - [Email preferences](#email-preferences)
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

A user ID contains 3 to 20 characters, excluding the leading @. Numeric IDs
and leading, trailing, or consecutive underscores are allowed. An ID cannot
consist entirely of underscores. Built-in reserved IDs such as `admin` are
unavailable. Administrators can reserve additional IDs. Existing holders may
keep a newly reserved ID but cannot reclaim it after giving it up.

Users can change their ID three times in a rolling one-hour window by default.
The instance can configure this limit. A change in casing alone counts
toward the limit without reserving the old spelling.
To change their own ID, users confirm only their current password, even with
advanced security protection enabled. No TOTP or email code is required.
Beacon sends a system notification after a successful change.

After any other ID change, Beacon holds the old ID for a configurable period
of seven days by default. Only the previous holder may reclaim it during that
period. Reclaiming counts as a change. After the hold expires, anyone can
claim the ID subject to the usual reservation rules. During the hold, the
user can opt into redirecting public lookups of the old ID to their account.
By default, these lookups return the same result as an unknown ID.

Administrators can change a subordinate account's ID under the
[role hierarchy](#roles-and-administration). They must provide a reason and
choose a valid, available ID. Beacon records the action and reason in the
administrative audit, notifies the user, and leaves redirection off by default.
The change does not count toward the user's limit. Users can view their own
ID history. Authorized administrators can review ID history under the role hierarchy.
ID history is never public.

Every account requires an email address, even when email delivery is disabled.
Each address can belong to only one account per instance. Beacon trims leading
and trailing whitespace, preserves casing, and compares addresses without
regard to case. It applies no provider-specific rules for dots or plus tags.
An existing account retains its email address and user ID during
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

Account profiles display a distinct badge for `Root` and `Admin` by default.
The profile API provides a role indicator so clients can render the appropriate
badge. The indicator is for display only. Authorization uses the account's
current permissions.

`Beacon.Console` runs on the instance server and has the highest administrative
privileges. It can manage the instance and accounts of any role. Granting or
revoking the `Root` role is performed through this CLI. A new instance starts
with no accounts. The server operator uses `Beacon.Console` to create the first
`Root` account.

Fine-grained administrative permissions are deferred. This includes assigning
individual administrators permission to send
[system notifications or publish system announcements](#system-notifications-and-announcements).

#### Role changes and access

Only `Root` and `Beacon.Console` can grant or revoke `Admin`. They must
supply a reason. An `Admin` can also resign to become a `User` after
reauthentication. A `Root` must use the CLI to resign. All role changes take
effect immediately, revoke all sessions and tokens of the affected account,
notify the owner, and enter the administrative audit.

After initialization, every operation, including CLI actions, must preserve
at least one active `Root` able to administer the instance. This includes
demotion, deletion requests, immediate deletion, suspension, bans, and
memorialization.

Subject to that safeguard, an administrator may request deletion or enter
memorial status without resigning. Neither transition removes the role.
A memorial profile can retain the role badge to recognize past service.
The account state blocks administrative actions even when the role remains.

Both administrator roles require ordinary 2FA throughout their tenure.
Advanced security protection is optional. Users must enable 2FA before
promotion. Administrators created through the CLI must enroll TOTP at first
sign-in before gaining access. After all TOTP credentials
are cleared, an administrator may only authenticate and recover credentials
until a new TOTP credential is verified. The CLI can perform emergency
recovery for the last Root without removing that role.

Administrators use normal self-service for their own accounts. Except for
resignation, they cannot administer themselves. The application offers no
impersonation. Public notices of administrative actions identify the system
or team. The audit identifies the actual actor.

#### Account information and interventions

Within the role hierarchy administrators can inspect the GUID, email address
and verification status, registration time and application, invitation source,
last sign-in time and IP, 2FA and advanced protection status, credential counts
for passkeys and TOTP, and user ID history. Access to sensitive information
enters the administrative audit. This access excludes personal audit records,
passwords and hashes, TOTP secrets, recovery codes, and token values.

Administrators can revoke specific or all sessions of subordinate accounts.
They must give a reason and notify the owner. Only `Root` and the CLI can
replace a subordinate account's email address. This requires administrator
reauthentication, a reason, and verification of the new address when email
delivery is enabled. The old address need not be verified. On completion,
revoke all target sessions and tokens, notify the account and the previous
address, and record the change in the administrative audit.

### Instance administration

Server operators manage [deployment configuration](ARCHITECTURE.md#configuration).
The administration interface exposes service status only. Neither application
role can read, download, or edit deployment files or credentials through it.

Dynamic settings live in the database. Changes take effect at runtime across
the instance, including all cluster nodes. The following permissions govern
references to configurable settings throughout this document. The CLI can
also perform every listed operation.

| Scope | Admin and Root | Root only among application roles |
| --- | --- | --- |
| Registration | Review applications, manage questions and invitations | Registration mode and invitation issuance policy |
| Identity | Reserved IDs and email domain lists | ID change limits, old ID holds and administrator badge visibility |
| Email | View and preview templates | Edit or restore templates, send test emails, set verification code policy |
| Security | No policy changes | Passwords, credential limits, recovery, reminder intervals, bot challenges per flow and sign-in protection |
| Sessions and data | No policy changes | Token and session policies including administration, deletion cooling-off and data retention |
| Operations | Send notifications, publish announcements, toggle maintenance, edit its announcement and search administrative audits | No additional operations |

Only the CLI may clear audit logs manually. Editing templates or email
policy never grants access to SMTP credentials. Only server operators can
enable or disable email delivery by changing ASP.NET `config.json` for the
single node or across the cluster. Neither Root nor the CLI has a runtime
switch. Disabling delivery changes email-dependent verification requirements
but leaves advanced security protection enabled. Enabling a bot challenge
requires the corresponding deployment settings. An outage
does not disable the feature or relax verification requirements. Report the
failure and pause affected flows until the required step can succeed.

#### Administrative sessions

The administration entry uses the same account identity with separate
authentication for administration. A community session cannot authorize
administrative API calls. An administrative session expires after 30 minutes
idle or 12 hours total by default. Expiry leaves the community session intact.

Role changes, forced identity changes, assisted recovery, bans, suspensions,
account deletion, security configuration and retention changes require a
password or passkey together with TOTP. Reauthentication covers consecutive
sensitive actions for five minutes by default within the same administrative
session. `Root` can configure all three intervals.

### Account state permissions

These rules govern account owners, including those with administrative roles.
Check account state first, then maintenance restrictions, role permissions,
authentication and protection requirements, and finally operation-specific
rules. Any denial blocks the operation. Repeat the checks at commit, including
for password resets and recovery. Deleted accounts have no access.

| Operation | Active | Suspended | Banned | Deletion cooling-off | Memorialized |
| --- | --- | --- | --- | --- | --- |
| Sign in and read community content | Yes | Yes | No | Yes | No |
| Change user ID or write community content | Yes | No | No | No | No |
| Change email, password or security credentials | Yes | Yes | No | Yes | No |
| Reset password or recover account | Yes | Yes | No | Yes | No |
| Manage sessions or view personal audit | Yes | Yes | No | Yes | No |
| Request or download an archive | Yes | Yes | No | Yes | No |
| Request deletion | Yes | No | No | No | No |
| Cancel pending deletion | No | No | No | Yes | No |
| Exercise administrative authority | By role | No | No | No | No |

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

A user can designate up to five trusted accounts by default. The instance
can configure this limit. Each designation requires acceptance. Either party
can end the relationship. Suspension of a trusted account pauses its authority.
A ban, deletion, or memorialization of that account ends the relationship.
Ending the relationship, loss of eligibility, or suspension automatically
withdraws any pending request submitted under that relationship.

The owner or an accepted trusted account with current authority can request
memorialization. Only one request per target can be pending. The requester
can withdraw it before approval. Requests require administrative approval.
An authorized administrator can also set or revoke memorial status directly.
Only an active account can enter memorial status. Revocation returns it to
active status and clears its interaction setting.

The requester can choose whether other accounts can continue interacting with
the account during memorial status. The transition immediately revokes all
existing sessions and tokens. Sign-in is disabled for the memorialized account,
and all of its content is retained. An administrator must lift an active ban or
suspension before setting memorial status. Memorial status and the account
deletion cooling-off period are mutually exclusive.

### Account deletion

Users can request deletion of their own account. Under advanced security
protection, they must verify their password and TOTP. A request starts a configurable
cooling-off period of seven days by default. During this period, users can sign
in, read community content, perform account security operations, and cancel the
deletion request. Community write operations are blocked. Deletion by an
authorized administrator takes effect immediately and skips the cooling-off period.

A ban or suspension applied during the cooling-off period immediately cancels
the pending deletion request and ends its cooling-off period.

Beacon sends a single reminder 24 hours before scheduled deletion by default.
The instance can configure the lead time. Cancellation ends the reminder
schedule. Immediate administrative deletion skips the reminder.

Once deletion takes effect, all existing sessions and tokens are immediately
revoked. The account's user ID is reserved permanently and its email address
becomes available for reuse. Account data enters a configurable waiting period
of 30 days by default and is deleted when that period ends. Authorized
administrators can process the retained data during this period. Account
restoration during the waiting period is currently unavailable.

### Account data archives

Owners can request archives while active, suspended, or in deletion
cooling-off. The default request interval is seven days. Beacon generates a
ZIP archive asynchronously with structured data in JSON and notifies the
owner when ready. By default it allows one download within 48 hours of
completion. The instance can configure the interval, lifetime, and download
count. Both request and download require reauthentication, with additional
TOTP under advanced security protection.

A ban, effective deletion, or memorialization immediately invalidates
outstanding archives and prevents delivery of pending exports.
The archive includes [personal audit records](#operation-auditing)
and excludes authentication credentials, password hashes, and other
authentication secrets.

For now, the application's full-account archive download is available through
the account owner's self-service flow. Administrator permissions to process data
do not grant unrestricted downloads of user archives. This application download
restriction leaves `Beacon.Console` and its server-side privileges unaffected.
Archiving preserves the original cleanup deadline for retained account data.

## Registration and authentication

### Registration and email

An instance can disable self-registration, require an invitation, or allow
public registration. Administrators can create accounts in any mode. Beacon
generates a random initial password for each administrator-created account. The
administrator arranges private delivery of that password outside Beacon. The
initial password has no expiration. The user must change it on first sign-in.

#### Self-registration

1. Beacon checks the registration mode and validates the invitation if required.
2. The applicant supplies a user ID, email address, and password. Profile
   setup is separate and takes place after registration.
3. Beacon checks format, uniqueness, and email domain restrictions.
4. The applicant completes the bot challenge if configured.
5. The applicant verifies the email address if email delivery is enabled.
6. The applicant answers the registration question if enabled.
7. On submission, Beacon rechecks uniqueness, reserves the user ID and email
   address, consumes one use of any invitation used, and assigns the application
   its own GUID. Every submitted application requires manual review.

An unfinished registration reserves neither identifier and consumes no
invitation uses. It expires after 30 minutes by default. The instance can
configure this limit. Applicants must restart after expiry.

#### Invitations

Beacon generates random codes of 20 uppercase ASCII letters or digits,
displayed in five groups of four, such as `7K9M-P4WX-8Q2R-6NTB-3H5C`.
Input ignores case and separator hyphens. Beacon also accepts invitation links.

Root administrators can configure each setting independently for each
issuer group. The defaults are:

| Setting | Administrators | Regular users |
| --- | --- | --- |
| May issue invitations | Yes | No |
| Default uses | 1 | 1 |
| Default lifetime | 7 days | 7 days |
| May issue invitations without expiry | Yes | No |
| May allow unlimited uses | Yes | No |
| May bind an invitation to an email address | Yes | Yes |
| May revoke their own invitations | Yes | Yes |

Suspension and deletion cooling-off pause the issuer's outstanding invitations.
A ban, deletion, or memorialization permanently revokes them. These changes
do not affect submitted applications. Rejection, withdrawal, closure, and
expiry never restore a consumed use.

Issuers can see uses consumed, uses remaining, expiration, and the user IDs
of successful registrations. This view excludes applicant email addresses,
answers, rejection reasons, and other review details.

#### Email domain restrictions

Both `Root` and `Admin` can independently enable or disable the email domain
allowlist and blocklist. Both lists are disabled by default. Administrators
can add, edit, and remove entries and attach optional notes. Beacon records
all list edits and setting changes in the administrative audit.

Entries match the domain after the @ sign, ignoring case. Each entry supports
one of three match types: exact domain, wildcard, or regular expression.
An exact entry such as `example.com` matches only that domain.
The wildcard `*.example.com` matches all its subdomains but excludes
`example.com` itself.

An enabled allowlist requires at least one matching entry. Administrators
may enable an empty allowlist or remove its last entry while it is enabled.
An enabled empty allowlist rejects all new email addresses. A match on an
enabled blocklist always rejects the domain, even if the allowlist matches.
Disabled lists have no effect.

These rules apply to public and invitation registration, administrator-created
accounts, and new addresses submitted for email changes, even when email
delivery is disabled. Registration applications retain the decision made at
submission throughout review. Later list changes do not restrict existing
addresses, sign-in, verification, password reset, or account recovery.

#### Email verification and changes

If email delivery is enabled, users verify their email address before completing
self-registration. Users with an unverified address must verify it at their
next sign-in before accessing the community. This applies to administrator-created
accounts and accounts created before email delivery was enabled.

If email delivery is disabled, public and invitation registration remain
available according to the registration mode. A user's email address remains
unverified, and the user can use community features subject to their account
status.

A self-service email change requires verification of both the old and new
addresses when email delivery is enabled. When email delivery is disabled, the
user can change the address without email verification. Advanced security
protection additionally requires the current password and TOTP in either case.

Email verification codes are used across flows, including registration,
email changes, and account recovery. Root administrators can configure their
lifetime, resend interval, and attempt limit. The defaults are 10 minutes,
60 seconds, and five attempts, respectively. Resending a code invalidates the
previous code immediately.

#### Bot challenges

Root administrators can configure a bot challenge, such as a Cloudflare challenge,
per flow. This includes public registration, invitation registration, sign-in,
and account recovery. If a configured challenge service is unavailable, the
affected flows stop until the challenge can be completed.

#### Registration review

Only approval creates an account and assigns a new user GUID distinct from
the application GUID. Pending and rejected applications reserve both the email
address and user ID. A rejected applicant cannot reapply while the rejection
stands. Closing, withdrawing, or expiring an application releases both
identifiers immediately and permits reapplication regardless of record retention.

Applicants cannot edit a pending application. They can withdraw it by
confirming the user ID and password supplied during registration, then submit
a new application if needed.

| Status | Available actions | Default record retention |
| --- | --- | --- |
| Pending | Administrators can approve, reject, or close. Applicants can withdraw. | While pending |
| Rejected | Administrators can approve, return to pending review, or close. | While rejected |
| Approved | Manage the resulting account through account administration. Approval cannot be reversed. | 90 days |
| Withdrawn | Final | 30 days |
| Closed | Final | 30 days |
| Expired | Final | 30 days |

Pending applications never expire by default. Administrators can configure
a review deadline after which Beacon automatically closes a pending application
with status `Expired`. The instance can configure retention periods for final
records. Cleaning up application records leaves administrative audit records
on their separate retention schedule.

Administrators may provide an applicant-visible rejection reason and a
separate optional note visible only to administrators. If email delivery is
enabled, Beacon emails the review outcome. Applicants can also check the
outcome by attempting to sign in. Beacon reports pending review or rejection,
and approved applicants proceed through normal sign-in.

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

#### Advanced security protection

To enable advanced security protection, users must have a password, at least
one bound TOTP credential, ordinary 2FA enabled, and a set of recovery codes
they have confirmed saving. Email delivery, when enabled, also requires a
verified email address. A passkey is optional.

Enabling or disabling protection from account settings immediately revokes
all other sessions and replaces the current session's tokens. While protected,
ordinary 2FA must remain enabled and passkey sign-in also requires TOTP.

| Security action | Required verification |
| --- | --- |
| Enable advanced security protection | Current password and TOTP. |
| Disable advanced security protection | Password and either TOTP or a passkey. If email delivery is enabled, also verify the current email address. Ordinary 2FA stays enabled after this action. |
| Disable ordinary 2FA | Password. Only users without an administrative role or advanced security protection can disable 2FA. |
| Add or remove a passkey under advanced protection | Current password and TOTP. |
| Remove a passkey without advanced protection | Password or TOTP. |
| Generate recovery codes in settings under advanced protection | Current password and TOTP. |
| Generate recovery codes in settings without advanced protection | Passkey, TOTP, or password. |

#### Passkeys

An account can register up to 10 passkeys by default. Root administrators
can change the limit. Beacon supports device-bound and synced passkeys and
hardware security keys. Users can select an account on their device without
entering an identifier. The usual advanced security requirements still apply.

Adding a passkey requires the current password and, when 2FA is enabled,
TOTP. Passkeys do not expire automatically. Users can remove their last
passkey under the same verification rule as any other passkey.

#### TOTP credentials

Each account can bind up to five independent TOTP secrets by default.
Root administrators can change the limit. Each credential uses SHA-1,
six digits, and a 30-second time step. Beacon accepts the current step and
one step on either side. Once a code succeeds, the same credential and time
step cannot be used again. These parameters are fixed. Users can enter a
code from any eligible credential without selecting it first.

Binding the first credential requires the current password. Adding another
requires both the current password and a code from an existing credential.
During enrollment, Beacon displays a QR code and a manual setup key. A code
from the new credential must succeed before binding. Beacon never displays
the secret again after binding. Binding the first credential enables ordinary
2FA and generates and displays recovery codes if the account has none.

Disabling ordinary 2FA stops the TOTP prompt at sign-in and preserves all
bound credentials and recovery codes. Users can re-enable 2FA without
enrolling again. Bound credentials remain available for security actions
that accept or require TOTP.

Removing a credential while others remain requires the current password
and a code from a different bound credential. Removing the last credential
requires the current password and turns off ordinary 2FA if enabled.
Administrators and users with advanced protection cannot remove their last
credential through self-service.
Users replace credentials by adding and removing them. At the limit, they
must remove one before adding another. Users who lose access to all their
TOTP credentials can use account recovery.

#### Credential management and sessions

Users can view each passkey or TOTP credential's custom name, creation time,
and last use. For passkeys, Beacon also shows backup eligibility and backup
status when reported by the authenticator. Renaming either type requires
no reauthentication and leaves sessions unchanged.

Removing a passkey, adding or removing a TOTP credential, or enabling or
disabling ordinary 2FA immediately revokes all other sessions and their tokens.
Beacon keeps the current session and replaces its tokens. Adding a passkey
leaves other sessions active.

Except for renames, Beacon records these credential and 2FA changes in the
personal audit and sends a system notification and, when email delivery is
enabled, an email.

### Password policy and management

The same password policy applies to every role and authentication mode.
Root administrators can configure the following settings.

| Setting | Default | Allowed values |
| --- | --- | --- |
| Minimum password length | 8 | 8 to 64 |
| Maximum password length | 128 | Fixed |
| Weak password checks | Enabled | Enabled or disabled |
| Custom blocked passwords | Empty | Editable list |
| Generated password length | 24 | 24 to 64, at least the configured minimum |

Beacon normalizes passwords to Unicode NFC and counts Unicode code points.
Passwords are case-sensitive and preserve leading and trailing spaces.
Unicode characters are allowed except control characters and line breaks.

When weak password checks are enabled, Beacon rejects common passwords on
its built-in list, entries on the instance list, and passwords equal to the
user ID or email address. These checks require no external service by default.
A new password must always differ from the current password. Beacon keeps
no password history for comparison. Policy changes apply the next time a
password is set or changed.

Passwords do not expire. Mandatory character combinations and periodic
forced password changes are deferred. While advanced security protection
is active, Beacon reminds users to change their password every 30 days by
default. Root administrators can change the reminder interval.
Ignoring a reminder never restricts access or triggers a mandatory change.

#### Changing a password

Users changing their password in settings must confirm their current
password. Both ordinary 2FA and advanced security protection also require
TOTP. Users who forgot their password can use
[password reset or account recovery](#password-reset-and-account-recovery).

After a change in settings, Beacon replaces the current session's tokens
and immediately revokes all other sessions and their tokens. Passkeys, TOTP,
recovery codes, and advanced security protection remain unchanged. Beacon
sends a system notification and, when email delivery is enabled, an email.
Both include the time and device information and omit all password values.

#### Administrative password management

Under the [role hierarchy](#roles-and-administration), administrators can
require a password change while leaving the current password valid or reset
it to a temporary password. Both actions immediately revoke all sessions
and tokens and preserve the account's other credentials and security settings.
An administrative reset requires a reason and an administrative audit record.

Beacon generates initial and temporary passwords randomly from uppercase
and lowercase ASCII letters and digits, excluding ambiguous characters
such as `0`, `O`, `1`, `l`, and `I`. Administrators cannot choose the
replacement password. Beacon displays the temporary password only once to
the administrator, who arranges private delivery outside Beacon.

Initial passwords, administrative resets, and explicit change requirements
all require a password change after authentication and before further access.
Signing in with a passkey does not bypass this step.

### Password reset and account recovery

Self-service email password reset remains available under advanced security
protection. Completing a reset revokes all sessions and tokens. TOTP, passkeys,
and advanced security protection remain in effect. A protected account still
requires TOTP at the next sign-in.

#### Recovery codes

Users can generate recovery codes even with 2FA off. Each code contains
64 uppercase ASCII letters or digits, displayed in eight groups of eight
separated by hyphens. Input ignores case, spaces, and hyphens. The instance
can configure the number of codes per set, which defaults to 10.

Beacon shows codes only at generation and supports copying and plain-text
download. Users confirm saving them by checking a box and confirming, without
having to download or re-enter a code. Afterwards, settings show only the
generation time, remaining count, and most recent use time.

Successfully generating a replacement set in settings immediately invalidates
all previous codes and cancels pending recovery sessions. Regular sign-in
sessions remain active. Beacon records the action in the personal audit and
sends a system notification and, when email delivery is enabled, an email.

Exhausting the codes leaves all protections in place. Users who can sign in
can generate a new set. Those unable to sign in or recover access must
contact an administrator.

#### Recovery sessions

Only the dedicated recovery flow accepts recovery codes. Users can identify
their account by `@userID`, `#GUID`, or email address. Email remains unavailable
as a normal sign-in identifier. Recovery requires a valid code and, when
email delivery is enabled, email verification.

Establishing a recovery session consumes the verified code and immediately
revokes any previous recovery session for that account. The instance can
configure the session lifetime, which defaults to 30 minutes from creation.
If recovery expires or is abandoned, the code stays consumed. Pending changes
are discarded and existing credentials and normal sessions remain valid.

Recovery permits setting a new password and replacing all old TOTP credentials
with newly enrolled ones. It cannot change the email address, user ID, or
other account details. Advanced security protection stays enabled on protected
accounts, which must verify at least one new TOTP credential before completion.

Completing recovery applies the pending changes, revokes all sessions and
tokens, invalidates remaining recovery codes, and issues a new set. Existing
passkeys remain bound and can be removed later through account settings.

#### Administrator-assisted recovery

Administrators verify the user's identity outside Beacon, reauthenticate
themselves, and provide a reason for each intervention. The following table
lists the roles of accounts each administrator can assist.

| Action | Admin | Root | Beacon.Console |
| --- | --- | --- | --- |
| Reset password | User | User, Admin | All roles |
| Clear TOTP credentials | User | User, Admin | All roles |
| Clear passkeys | User | User, Admin | All roles |
| Disable advanced security protection | None | User, Admin | All roles |

Clearing TOTP requires advanced security protection to be off. Only an
authorized administrator can disable protection first. Each intervention
immediately revokes all sessions and tokens of the affected account, notifies
the user, and creates an administrative audit record. Administrators cannot
view existing passwords, TOTP secrets, or recovery codes.

### Sign-in protection

A sign-in attempt must complete all required steps within five minutes by
default. The instance can configure this deadline. Expiry requires a fresh
attempt.

Failed attempts must never lock an entire account, revoke active sessions,
or prevent the owner from authenticating from another source. Beacon tracks
failures per account across sources to detect distributed attempts and
applies separate IP request limits across accounts. The instance can configure
IP limits. Server operators configure trusted reverse proxies.

| Method | Default failure threshold | Default response |
| --- | --- | --- |
| Password | 10 in 15 minutes | 15-minute cooldown |
| TOTP | 5 in 5 minutes | 5-minute cooldown |
| Recovery code | 5 in 30 minutes | 30-minute cooldown |
| Email verification code | 5 per issued code | Invalidate that code |

Root administrators can configure thresholds, windows, and cooldowns. Counters
are independent by method. A cooldown applies only to the affected account,
source, and method. Rejected retries cannot extend it. Successful verification
clears the corresponding failure count. Account-wide thresholds trigger
additional checks or bounded delays that later failures cannot restart. An IP
limit must accommodate users on shared networks. No protection bypasses
required factors, including TOTP for protected accounts.

Unknown accounts and wrong passwords receive the same message, "Invalid
username or password." Invalid TOTP entries receive "Invalid verification
code." Throttled attempts receive "Too many attempts. Please try again
later." Beacon discloses a ban or application status only after verifying
the claimant's identity.

A successful sign-in on a new device or reaching the password, TOTP, or
recovery code failure threshold triggers an in-app alert and an email
subject to [email preferences](#email-preferences). By default Beacon sends
at most one alert per account and event type in 30 minutes. This limit
does not suppress audit records.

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

Confirmed reuse of a rotated Refresh Token immediately revokes the affected
session and all its tokens. Beacon alerts the owner and records the event in
the personal audit. Other sessions remain active.

#### Session limits and lifetime

An account can have 20 active sessions by default. The instance can change
or remove the limit. When a new sign-in would exceed the limit, Beacon
revokes the least recently active session. Root administrators can also set an
absolute session lifetime measured from sign-in. It is disabled by default.
Refreshing cannot extend an absolute deadline.

With "Remember me" selected, browsers use the normal rolling lifetime.
Native clients use it by default. Otherwise browsers use a session cookie
and the server enforces a 24-hour maximum by default, even if the browser
restores the cookie. The earliest applicable expiry takes precedence.

#### Signing out

Users can sign out of the current session without reauthentication.
Revoking a specific other session, all other sessions, or every session
requires a password or passkey plus TOTP if advanced security protection
is enabled. All affected sessions and their tokens are revoked immediately.

### Devices and login history

Beacon recognizes a device using a random identifier in a separate persistent
browser cookie or secure local storage on native clients. Clearing cookies
or reinstalling a client makes it a new device. Beacon does not fingerprint
browsers. Device recognition serves only identification and notification.
It never authenticates a user. Skipping 2FA on trusted devices is deferred.

Users can see each session's device name, operating system and version,
browser or client and version, most recent IP address, initial sign-in time,
last activity, and sign-in method (password or passkey). Beacon marks the
current session. Users can rename devices privately without reauthentication.
Third-party IP geolocation is deferred.

Personal audit history includes successful and failed sign-ins associated
with the account, sign-outs, and session revocations. Owners can review
past sign-ins after sessions expire. The instance can configure retention,
which defaults to 90 days. Account cleanup removes any remaining history.

### Email preferences

Users can independently enable or disable notification emails by event type,
including new device sign-ins, each failure threshold, password changes,
credential changes, and recovery code regeneration. Existing notification
emails default to enabled. All notification email rules in this document
respect these preferences and require instance email delivery to be enabled.
In-app notifications and audit records are independent of email preferences.

User-requested verification codes, password resets, and recovery emails remain
available when notification emails are off. Registration review emails follow
the registration rules before account preferences exist.

## Instance operations

### System notifications and announcements

Beacon always sends in-app security notifications for identity, password
and credential changes, unusual sign-ins, recovery, administrative
interventions, role and account status changes, deletion requests,
cancellations and reminders, and archive readiness. Email copies follow
[email preferences](#email-preferences). The sign-in alert rate limit applies.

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

Maintenance pauses the remaining deletion cooling-off time. Resume it when
maintenance ends and adjust the deletion reminder to the revised deadline.
Cleanup deadlines for accounts already deleted do not move.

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

Retention is configurable by category. A more specific category takes
precedence over a general one.

| Record | Default retention |
| --- | --- |
| Personal sign-in and session events | 90 days |
| Other personal account security events | 365 days |
| Personal user ID and email change history | Account lifetime |
| Administrative actions | Indefinite |
| Administrative records linked to a deleted account | 30 days from deletion |

Account cleanup removes all remaining personal records, including identity
history. Administrative records follow their separate post-deletion deadline
regardless of the account data cleanup date.

Only `Beacon.Console` can manually clear audit logs. This restriction applies
to every administrator role in the application, including `Root`.
