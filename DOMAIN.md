# Beacon Domain Implementation

This guide describes how to use the models and policies in `Beacon.Domain`.
See [Business design](BUSINESS.md) for product rules and
[Architecture](ARCHITECTURE.md#domain-and-persistence-models) for assembly
responsibilities.

## Administrative access

`Accounts/Administration/AccountAuthority` evaluates the acting account's
current role, ordinary 2FA status and lifecycle at the supplied instant.
Account interventions require a lower target role. Email replacement and
disabling advanced protection require Root. Role changes use separate
checks for Root managing Admin membership, Admin self-resignation to User,
and Console changing an existing account's role. Console is a trusted entry
point, never an account role. Promotions require ordinary 2FA.
`AllowsInstanceOperation` checks the [instance permissions](BUSINESS.md#instance-administration)
for application roles. Both roles are denied manual audit clearing.

Application reloads these facts at commit and separately checks the session,
reauthentication, required reasons and operation-specific conditions such
as disabling advanced protection before clearing TOTP.

## User identity

In the domain, `AccountIdentifier` wraps a nonempty GUID. `UserIdentifier`
retains the original spelling and uses ordinal case-insensitive equality and
hashing.

`Accounts/Identity/UserIdentifierPolicy` evaluates spelling changes and
the rolling quota. Application supplies only the owner's self-service change
times and selects the administrative path after authorization. An identical
spelling is a no-op. The window excludes changes exactly one hour old.
Only a change to a distinct ID needs an availability check and a hold on
the previous ID. Persistence must enforce uniqueness at commit.

For registration and distinct replacements, Application calls `CanClaim`
with the target account (null for registration), occupancy by accounts or
registration applications, instance and permanent reservations, and the
matching hold if present. The policy also reserves `admin`. Reservations
override reclaim rights. At commit, consume the requested ID's hold and
create the previous ID's hold with `CreateHold` in the same transaction.
A zero duration disables new holds. Each hold keeps its original expiry.

Only the previous holder may opt into redirection. Application authorizes
that preference and uses `ResolveRedirect` for public lookups, applying
normal profile visibility checks. At expiry, both redirection and exclusive
reclaim rights end, even if the hold has not yet been cleaned up.

See the [account rules](BUSINESS.md#accounts) for user ID changes, reserved
IDs, and reuse.

## Email and registration review

`EmailAddress` trims the input and requires a single bare address parsed by
.NET MailAddress. It preserves spelling and compares the entire address
using ordinal case-insensitive equality. Persistence must enforce the same
uniqueness semantics across accounts and reserved applications.

`Registration/EmailDomainPolicy` takes a snapshot of each enabled list.
A null list is disabled. An empty enabled allowlist denies all addresses.
Regular expressions search the domain using invariant case-insensitive
matching. A match timeout denies the address. Application evaluates the
policy for new addresses, including email changes, and does not recheck
submitted applications during review.

`RegistrationApplication` starts at submission. Application coordinates
invitation consumption and identifier reservation in the submission
transaction. Approval transfers both identifiers to the new account in
one transaction. Rejection retains both reservations. Returning to review
starts a new pending period with a caller-supplied optional deadline and
clears the previous rejection details. Application records the decision
in the administrative audit and excludes internal notes from applicant views.

A pending deadline ends both reservations immediately. Call `Expire` to
persist the transition, using the deadline as the effective finalization
time even when processing runs late. Record retention runs from finalization
and does not extend reservations. Persistence must serialize competing
review decisions and claims on the same identifiers.

## Account lifecycle

`AccountLifecycle` owns the transitions between active, deletion cooling-off,
suspended, banned, memorialized, and deleted states. An active account enters
the cooling-off period with a deletion request that has its own ID and deadline.
Cancellation and completion match the pending request by ID. Maintenance
pauses the remaining time on pending requests.
Completion and reminder checks use the adjusted deadline after resumption.
A sanction before expiry clears the request in the same transition.

The domain groups identity values in `Accounts/Identifiers` and lifecycle
rules in `Accounts/Lifecycle`. The caller supplies the time of evaluation.
`State` represents the last applied transition. `Allows` checks only lifecycle
eligibility, accounting for elapsed sanctions and denying access at the
deletion deadline even before cleanup runs. Before applying a command, the
application processes any due sanction expiry with `ExpireSanction` using the
same instant. It completes due deletions against their original request IDs.
The application checks maintenance, roles, authentication and operation
rules separately. Role changes are independent of lifecycle transitions.

An active account can enter [memorial status](BUSINESS.md#memorial-accounts).
The lifecycle stores the interaction setting and blocks sign-in. Revoking
memorial status returns the account to active and clears the setting.

An approved memorialization request and an authorized direct administrative
action use the same lifecycle transition. The application checks whether a
request came from the account owner or a designated trusted account, requires
administrative approval for requests, and revokes existing sessions and tokens
when memorial status begins. Account content is retained.

Application use cases authorize account operations and coordinate effects such
as session revocation, identifier reservations, and auditing. Persistence must
reject concurrent updates based on a stale lifecycle state.

## Restoring persisted state

Persistence maps stored fields to domain values and calls the model's
`Restore` method. Restoration validates the field combination without
running commands, advancing deadlines or emitting effects. Reject invalid
snapshots at the storage boundary. Process due transitions separately.

- For `RegistrationApplication.Restore`, persist the original submission
  time and `StatusSince`, the instant the current status began. Initially
  both equal the submission time. Review commands cannot precede the
  current status. For final statuses, `StatusSince` is also `FinalizedAt`.
  For expiry, store the effective review deadline. Only pending applications
  can carry a deadline and only approved applications carry an account ID.
  Approval or closure after rejection can retain the rejection details.
- For `AccountLifecycle.Restore`, supply a `DeletionRequest` only during
  cooling-off. Store its ID, original `CreatedAt`, adjusted `Deadline`,
  optional `LastResumedAt` and optional `PausedAt`. A pause or cancellation
  requires a running interval starting at creation or the latest resumption
  and ending just before the deadline. Only sanctions can carry an end
  time. Only memorialized accounts carry a required interaction preference.
