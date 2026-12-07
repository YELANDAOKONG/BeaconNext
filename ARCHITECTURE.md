# Beacon Architecture

Beacon is an ASP.NET Core backend organized into domain, application, and
infrastructure projects. The `Beacon` Web host handles HTTP API requests and
composes the application and infrastructure. `Beacon.Console` is the server
administration CLI. `Beacon.Worker` is reserved for a future background host.

`Beacon.Domain` owns business rules. `Beacon.Application` owns use cases and
their contracts. `Beacon.Infrastructure` implements persistence and integrations
such as caching, messaging, and email.

The Web host, CLI, and Worker project reference the application and
infrastructure projects. They share the EF Core providers, Data Protection,
and Newtonsoft.Json dependencies declared in `Beacon.Infrastructure`.

The CLI and Worker declare Generic Host and Serilog hosting dependencies.
All three hosts declare OpenTelemetry hosting and OTLP export dependencies.
The Web host owns ASP.NET Core HTTP integration, including OpenAPI and
ASP.NET Core instrumentation.

## Domain and persistence models

Domain models and database entity models must always remain independent, with
distinct types for each.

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

See the [account rules](BUSINESS.md#accounts) for user ID changes, reserved
IDs, and reuse.

