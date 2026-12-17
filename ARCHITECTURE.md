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

Application rechecks authorization at commit. The CLI is a separate trusted
entry point. It cannot be selected through an account role.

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

Persistence enforces case-insensitive uniqueness of user IDs and email
addresses across accounts and registration applications. Application
coordinates reservation, transfer and release in the same transaction
as the corresponding registration or account change.

## Account lifecycle

Domain evaluates state transitions at a caller-supplied instant. Application
uses the same instant for authorization and due transitions, and coordinates
session revocation, identifier reservations and auditing. Persistence must
reject stale lifecycle updates and serialize competing registration decisions.

See the [Domain implementation guide](DOMAIN.md) for account permissions,
identity policies, registration review and lifecycle transitions.

## Cryptography

`Beacon.Cryptography` owns Beacon's encryption, signature and key exchange
implementations over BouncyCastle. Signing and key exchange use independent
keys. Algorithm instances are stateful and must not be shared concurrently.

See the [Cryptography implementation guide](CRYPTOGRAPHY.md) for key formats,
algorithm parameters, framing and domain separation.
