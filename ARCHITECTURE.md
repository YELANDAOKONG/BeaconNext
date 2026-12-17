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

## Technology stack

| Capability | Technology |
| --- | --- |
| Runtime and web framework | .NET 11 and ASP.NET Core |
| Data access | Entity Framework Core 11 |
| Database | SQLite or PostgreSQL |
| Caching | FusionCache, with a Redis backplane to synchronize cache changes across cluster nodes |
| Message bus | MassTransit |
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

## User identity

- **GUID.** The globally unique, read-only identifier for a user within Beacon.
- **User ID.** The `example` part of `@example`. A user can change their user
  ID. It may contain only ASCII letters (`a-z`, `A-Z`), digits (`0-9`), and
  underscores (`_`), and must contain at least one letter or digit. Store the
  user ID with its original casing. Lookups and uniqueness checks are
  case-insensitive, so `@Example` and `@example` resolve to the same user GUID.
- **Display name.** A user can change their display name, such as
  `Example My User`.

In the domain, `AccountIdentifier` wraps a nonempty GUID. `UserIdentifier`
retains the original spelling and uses ordinal case-insensitive equality and
hashing.

See the [account rules](BUSINESS.md#accounts) for user ID changes, reserved
IDs, and reuse.

## Account lifecycle

`AccountLifecycle` owns the transitions between active, deletion cooling-off,
suspended, banned, memorialized, and deleted states. An active account enters
the cooling-off period with a deletion request that has its own ID and deadline.
Cancellation and completion match the pending request by ID. The deadline ends
the cooling-off period, and a sanction applied before that deadline clears the
request as part of the same transition.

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
encoding. Signing and key exchange both use P-384. All sizes below are bytes. Integers are unsigned, fixed-width
and big-endian. P-384 points use uncompressed SEC 1 encoding (97 bytes).
SHA-512 is used for configurable message hashes and HKDF. Standard internal
functions of ML-DSA, ML-KEM and both AEAD modes remain unchanged.

- `LayeredEncryption` takes 64 random or derived bytes. The first 32 key
  AES-256-GCM and the last 32 key Twofish-256-EAX. The outer plaintext is
  the random EAX nonce (16), EAX ciphertext and EAX tag (16). The wire
  format is the random GCM nonce (12), GCM ciphertext and GCM tag (16).
  Both layers authenticate the same caller-supplied associated data.
  Rotate keys well before 2^32 encryptions per key across all senders.
- Each `HybridSignature` instance generates an in-memory signing key set.
  The public key concatenates P-384, the RSA-3072 modulus (384, fixed
  exponent 65537) and the ML-DSA-65 public key (1952). All three signatures
  cover the same message and must verify. Order is deterministic ECDSA
  with SHA-512 (96, P1363), RSA-PSS with SHA-512, MGF1-SHA-512 and 64-byte
  salt (384), then HashML-DSA-65 with SHA-512 and empty context (3309).
  Authenticate the complete public key as a unit.
- A fresh `HybridExchange` recipient publishes P-384, RFC 7919
  ffdhe3072 (384) and ML-KEM-768 (1184) public keys in that order.
  Encapsulation returns the sender's fresh P-384 and ffdhe3072 public
  keys followed by the ML-KEM ciphertext (1088). The first correctly
  sized decapsulation attempt consumes the recipient, even on failure.
  HKDF-SHA-512 with absent salt takes the ECDH x coordinate (48), DH
  secret (384) and ML-KEM secret (32) concatenated in order. Its info
  concatenates ASCII `Beacon/P384/FFDHE3072/MLKEM768/SHA512`, the complete
  recipient public key and the complete encapsulation. Output is 64 bytes.
  Callers must authenticate the exchange transcript and peer identities,
  confirm key agreement before relying on it, and clear shared key buffers
  after use. Modified ML-KEM ciphertext can yield a different shared key
  without an exception. Discard the instance after use.
