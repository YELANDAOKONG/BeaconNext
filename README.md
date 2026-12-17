# Beacon

Beacon is a non-commercial, open-source social community for transgender
people. Each Beacon instance operates independently as part of a non-federated
system.

Beacon is in early development. This repository contains the .NET backend
scaffold and the current product and architecture designs.

## Local development

Install a .NET 11 SDK compatible with [global.json](global.json). From the
repository root, build the solution and start the Web host.

```sh
dotnet build Beacon.sln
dotnet run --project Beacon/Beacon.csproj --launch-profile http
```

The development host serves the [OpenAPI document](http://localhost:5215/openapi/default.json).

## Documentation

- [Business design](BUSINESS.md) covers the product, accounts, authentication,
  and instance operations.
- [Architecture](ARCHITECTURE.md) describes the solution, technology stack,
  and deployment modes.
- [Domain implementation](DOMAIN.md) covers account and registration models,
  policy evaluation and transitions.
- [Cryptography implementation](CRYPTOGRAPHY.md) covers algorithm parameters,
  key formats and framing.
- [Engineering standards](STANDARDS.md) defines the project's coding and
  verification rules.

## License

Beacon is licensed under the [GNU Affero General Public License v3.0](LICENSE).
