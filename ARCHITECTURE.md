# Beacon Architecture

Beacon is a single-project ASP.NET Core backend. The `Beacon` project contains business features and infrastructure code. Controllers handle HTTP API requests.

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

The repository contains the .NET 11 web host and package references. The stack and deployment modes describe the target architecture. Service registration and deployment configuration will follow this design.

## User identity

- **GUID.** The globally unique, read-only identifier for a user within Beacon.
- **User ID.** The `example` part of `@example`. A user can change their user
  ID. It may contain only ASCII letters (`a-z`, `A-Z`), digits (`0-9`), and
  underscores (`_`), and must contain at least one letter or digit. Store the
  user ID with its original casing. Lookups and uniqueness checks are
  case-insensitive, so `@Example` and `@example` resolve to the same user GUID.
- **Display name.** A user can change their display name, such as
  `Example My User`.

See the [account rules](BUSINESS.md#accounts) for user ID changes, reserved
IDs, and reuse.

