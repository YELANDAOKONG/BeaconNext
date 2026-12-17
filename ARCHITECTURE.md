# Beacon Architecture

The `Beacon` ASP.NET Core host handles HTTP API requests. `Beacon.Console`
is the server administration CLI. `Beacon.Worker` is reserved for a future
background host.

`Beacon.Domain` owns business models and rules. `Beacon.Application` owns use
cases and their contracts. `Beacon.Persistence` owns EF Core contexts,
database entity models, mappings, migrations, and implementations of the
application's persistence contracts. `Beacon.Infrastructure` owns general-purpose
caching, message transport, and email.

The Web host, CLI, and Worker reference the application, persistence, and
infrastructure projects. Persistence and infrastructure each depend on
`Beacon.Application`, which depends on `Beacon.Domain`.

`Beacon.Persistence` declares the EF Core database providers and EF-backed
integrations for Identity, Data Protection, and MassTransit. The Web startup
project declares the EF Core design-time tools. `Beacon.Infrastructure`
declares the FusionCache and Redis backplane dependencies.

The CLI and Worker declare Generic Host and Serilog hosting dependencies.
All three hosts declare OpenTelemetry hosting and OTLP export dependencies.
The Web host owns ASP.NET Core HTTP integration, including OpenAPI and
ASP.NET Core instrumentation.

## Domain and persistence models

Domain models and database entities use distinct types. Domain models in
`Beacon.Domain` express business rules and have no dependency on EF Core or
database entity types. Database entities in `Beacon.Persistence` represent the
database schema. Persistence implementations map between the two at the storage
boundary. Application contracts use domain types or application-owned data
types.

## Domain outcomes and events

Domain dependencies are evaluated by the maintenance cost they remove and
the coupling they introduce. Small contract and value libraries are eligible
when they preserve immutable public data and keep infrastructure concerns
outside the domain. Package changes require explicit approval.

Use feature-specific enums for classifications. Represent expected business
rejections explicitly when an operation can fail. Invalid arguments and
invariant violations can throw. Application handlers interpret outcomes
before scheduling effects. Transport status codes and validation responses
belong outside the domain.

Domain events are immutable facts. They may implement notification contracts
directly. Application owns MediatR dispatch and handlers for in-process
requests and notifications. Do not register a second mediator.
Changes that must succeed together, including the audit record and required
session revocations, are part of the originating transaction.

Application selects which facts need separate integration messages.
Infrastructure uses MassTransit for asynchronous delivery. Persistence uses
the MassTransit EF Core transactional bus outbox to save outgoing messages
with the business changes. Consumers must tolerate redelivery. In-memory
transport cannot guarantee completion across a process restart after handoff.
Critical work must remain recoverable from durable state.

## Technology stack

| Capability | Technology |
| --- | --- |
| Runtime and web framework | .NET 11 and ASP.NET Core |
| Data access | Entity Framework Core 11 |
| Database | SQLite or PostgreSQL |
| Caching | FusionCache, with a Redis backplane to synchronize cache changes across cluster nodes |
| In-process requests and notifications | MediatR |
| Asynchronous messages | MassTransit with EF Core transactional outbox |
| Cryptography | BouncyCastle |
| Data protection | ASP.NET Core Data Protection |
| Logging | Serilog |
| Input validation | FluentValidation |
| Authentication tokens | JWT (access token and refresh token) |

## Deployment modes

| Capability | Single node | Cluster |
| --- | --- | --- |
| Caching | FusionCache in-memory cache | FusionCache with a Redis backplane |
| Message transport | MassTransit in-memory transport | MassTransit with RabbitMQ |
| Data Protection keys | Local files | Shared storage through EF Core or Redis |

SQLite and PostgreSQL are the supported database options. SQL Server support is deferred. MySQL support has been discontinued due in part to dependency issues.

Store the SQLite database file on a persistent volume or in a host directory. In a cluster, all instances use the same Data Protection key store and application name.

The repository contains the .NET 11 solution scaffold and package references. The stack and deployment modes describe the target architecture. Service registration and deployment configuration will follow this design.

## Configuration

Email delivery enablement belongs to infrastructure. ASP.NET deployment
configuration (`config.json`) is its sole source for single-node and cluster
deployments. Operators must apply the same setting across the cluster.
Neither the database nor a management command can override it. A transport
failure does not change the configured setting.

The same deployment configuration holds mail transport settings, including the SMTP host, port, authentication credentials,
TLS mode (implicit TLS or STARTTLS), and other connection options. Deployment
secrets must stay out of source control, logs, diagnostics, and API responses.

The database stores dynamic instance settings, including email templates,
email domain rules, and verification code policies. Changing a dynamic
setting does not rewrite deployment configuration.

Server operators also own database, cache, broker, storage, cryptographic
key storage, network, trusted proxy, logging, telemetry, and bot challenge
provider configuration. Deployment settings supply service connections and
credentials. The database owns dynamic policies such as per-flow bot challenges.
Changes to dynamic settings must propagate across cluster nodes at runtime.
See [instance administration](BUSINESS.md#instance-administration) for
permissions and service outage behavior.

## Administrative access

Community and administrative sessions share account identity but have
separate authorization and expiry. Administrative operations must check the
current role and [account state](BUSINESS.md#account-state-permissions).
Profile badges grant no authority. Role changes revoke both session types.

Application use cases enforce the last active Root rule across all entry
points, including the CLI. Persistence must prevent concurrent changes to
different accounts from jointly removing the last eligible Root. The CLI can
recover that Root's credentials under the mandatory TOTP enrollment rule.
Role retention during cooling-off or memorialization grants no access.

## User identity

- **GUID.** The globally unique, read-only identifier for a user within Beacon.
- **User ID.** The `example` part of `@example`. A user can change their user
  ID. It contains 3 to 20 characters drawn from ASCII letters (`a-z`, `A-Z`), digits (`0-9`), and
  underscores (`_`), and must contain at least one letter or digit. Store the
  user ID with its original casing. Lookups and uniqueness checks are
  case-insensitive, so `@Example` and `@example` resolve to the same user GUID.
- **Display name.** A user can change their display name, such as
  `Example My User`.

In the domain, `AccountIdentifier` wraps a nonempty GUID. `UserIdentifier`
retains the original spelling and uses ordinal case-insensitive equality and
hashing.

`Accounts/Identity/UserIdentifierPolicy` evaluates spelling changes and
the rolling quota. Application supplies only the owner's self-service change
times and selects the administrative path after authorization. An identical
spelling is a no-op. The window excludes changes exactly one hour old.
Only a change to a distinct ID needs an availability check and a hold on
the previous ID. Persistence must enforce uniqueness at commit.

See the [account rules](BUSINESS.md#accounts) for user ID changes, reserved
IDs, and reuse.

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

## Cryptography

`Beacon.Cryptography` owns the following Beacon-specific compositions over
BouncyCastle. The `Algorithms` namespace owns composition and framing.
The `Keys` namespace owns P-256, P-384 and P-521 key generation and point
encoding. `Keys.Signatures` owns the hybrid signature key generator and key
parameters. `Keys.Exchanges` owns the exchange key generator and key
parameters. Signing and key exchange both use P-384 with independent keys.
Algorithm instances are stateful and must not be shared concurrently.

All sizes below are bytes. Integers are unsigned, fixed-width
and big-endian. P-384 points use uncompressed SEC 1 encoding (97 bytes).
SHA-512 is used for configurable message hashes and HKDF. Standard internal
functions of ML-DSA, ML-KEM and both AEAD modes remain unchanged.

- `LayeredEncryption` takes 64 random or derived bytes. The first 32 key
  AES-256-GCM and the last 32 key Twofish-256-EAX. The outer plaintext is
  the random EAX nonce (16), EAX ciphertext and EAX tag (16). The wire
  format is the random GCM nonce (12), GCM ciphertext and GCM tag (16).
  Both layers authenticate the same caller-supplied associated data.
  The static one-shot methods and the `IAeadCipher` interface share the
  same format. Initialize with a 64-byte `KeyParameter`. Encryption
  generates both nonces internally. Supply AAD separately for each
  message. Updates buffer the whole message and return zero. Bound message
  sizes before buffering. Only `DoFinal` releases output and it clears
  buffered input and AAD after processing. `GetMac` returns the outer tag.
  Dispose the cipher to clear its key copy.
  Rotate keys well before 2^32 encryptions per key across all senders.
- `HybridSignatureKeyGenerator` implements BouncyCastle's
  `IAsymmetricCipherKeyPairGenerator`. Call `GenerateKeyPair()` explicitly.
  The generator defaults to a secure random source. Optional `Init` takes
  a random source and a fixed RSA strength of 3072 bits.
  `HybridSignature` implements `ISigner` and takes an optional application
  domain at construction. Call `Init(true, pair.Private)` to sign or
  `Init(false, pair.Public)` to verify. Use `Update` or `BlockUpdate` to
  stream the message. Finalization and reset restore the domain framing.
  Use `HybridSignatureKeyParameters.ExportPublicKey()` and `FromPublicKey`
  for public key transport. Private keys remain in memory.
  The public key concatenates P-384, the RSA-3072 modulus (384, fixed
  exponent 65537) and the ML-DSA-65 public key (1952). All three signatures
  cover the same message and must verify. Order is deterministic ECDSA
  with SHA-512 (96, P1363), RSA-PSS with SHA-512, MGF1-SHA-512 and 64-byte
  salt (384), then HashML-DSA-65 with SHA-512 and empty context (3309).
  Authenticate the complete public key as a unit.
- `HybridExchangeKeyGenerator` implements `IAsymmetricCipherKeyPairGenerator`.
  Generate a fresh recipient pair explicitly with `GenerateKeyPair()`.
  Use `HybridExchangeKeyParameters.ExportPublicKey()` and `FromPublicKey`
  for transport. Construct `HybridExchange` with the optional domain.
  Initialize through `IKemEncapsulator.Init(pair.Public)` on the sender
  and `IKemDecapsulator.Init(pair.Private)` on the recipient. Supply
  buffers of exactly `EncapsulationLength` and `SecretLength` bytes.
  The recipient publishes P-384, RFC 7919
  ffdhe3072 (384) and ML-KEM-768 (1184) public keys in that order.
  Encapsulation returns the sender's fresh P-384 and ffdhe3072 public
  keys followed by the ML-KEM ciphertext (1088). Decapsulation consumes
  the private key across all instances and domains once both lengths pass validation,
  even if subsequent cryptographic processing fails.
  HKDF-SHA-512 with absent salt takes the ECDH x coordinate (48), DH
  secret (384) and ML-KEM secret (32) concatenated in order. Its info
  concatenates the exchange prefix below, the complete encapsulation and
  either ASCII `AES-256-GCM` or `Twofish-256-EAX`. Derive 32 bytes per
  label and concatenate the two outputs in that order.
  Callers must authenticate the exchange transcript and peer identities,
  confirm key agreement before relying on it, and clear shared key buffers
  after use. Modified ML-KEM ciphertext can yield a different shared key
  without an exception. Discard the instance after use.

### Domain separation

Both operations prefix their inputs with the ASCII suite label, one zero
byte, a four-byte big-endian domain length, the exact application domain
bytes and the complete fixed-width public key (recipient for exchange).
The default domain is empty. Applications sharing keys across purposes
must select distinct, locally agreed domains for each purpose and role.
Never accept the expected domain solely from the peer.

- Signing uses `Beacon/Signature/ECDSA-P384/RSA-PSS-3072/HashML-DSA-65/SHA512`.
  Each component signs the prefix, its ASCII label (`ECDSA`, `RSA-PSS`
  or `HashML-DSA`), one zero byte and the message.
- Exchange uses `Beacon/Exchange/ECDHE-P384/FFDHE3072/ML-KEM-768/HKDF-SHA512`.
  Different domains yield different keys. Confirm the key before use.

Earlier unframed signatures must be reissued. Upgrade exchange peers
together and establish fresh keys. There is no legacy fallback.
