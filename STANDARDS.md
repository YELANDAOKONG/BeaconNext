# Beacon Engineering Standards

## General rules

- Clean Architecture must serve maintainability. Avoid adding layers, wrappers,
  or custom implementations solely to preserve architectural purity. Weigh
  each abstraction's benefits against the effort to understand, test, and
  change the code.
- Prefer a small explicit surface over convenience APIs with hidden behavior.
- When a requirement, the user's intent, or the expected behavior is unclear,
  ask the user for clarification before proceeding on that point.
- Keep the business documentation, `ARCHITECTURE.md`, and this file
  synchronized with material behavior changes.
- Write project documentation in English.
- Runtime and exception text is plain English and contains no emoji.
- Comments explain constraints and intent.
- Do not leave commented-out production code.
- Do not modify dependencies without explicit user authorization.

## Breaking changes

- Prefer direct breaking changes when a feature changes existing behavior.
  Keep a single supported implementation to limit maintenance cost.
  Notify affected users of what changed, who is affected, and any upgrade
  steps. Notification is sufficient for the compatibility decision.
- Keep Beacon database filenames and schema identifiers, including table
  and column names, free of version markers such as `_v1` or `_v2`. Keep
  Beacon HTTP routes, protocol headers, and fields free of API version
  markers such as `/v1` or `/v2`.

## Source organization

- File-scoped namespaces.
- Exactly one top-level type per file. File name equals type name.
- Folder path under the project root equals the namespace after the project
  name.
- Put top-level interfaces in an `Interfaces` folder within the feature
  that owns the contract.
- Group using directives in this order: System, third-party, Beacon.
  Separate the groups that are present with a blank line.
- No top-level statements.
- Keep `Beacon.sln` at the repository root and project folders beside it.
  Place tests in sibling projects named `{Project}.Tests`. Keep the
  solution layout flat, without repository-level `src/` or `tests/` folders.

## C# conventions

- PascalCase for types and public members, camelCase for locals and
  parameters, `_camelCase` for private fields.
- Prefix interfaces with `I`.
- Use C# keywords such as `string` and `int` for built-in types.
- Braces on every control-flow block.
- Every `switch` has an explicit fallback.
- Immutable records for value data. Classes for stateful behavior.
- Collection expressions when they improve clarity.
- `nameof` for parameter and code-element references.
- Avoid magic numbers, double negatives, nested loops, and clever compression.
- Nullable reference types stay enabled.
- Declare variables near first use, one variable per declaration.
- Group long constructor parameter lists by responsibility. Use named arguments
  in mapping code, especially for adjacent values of the same type.

## Async

- External or I/O operations are asynchronous.
- Async methods end in `Async`.
- `CancellationToken` is the last parameter and is propagated.
- Streams return `IAsyncEnumerable<T>`.
- Never call `Result`, `Wait`, or `GetAwaiter().GetResult()`.
- Await asynchronous calls directly in application code. In library code,
  use `ConfigureAwait(false)` when the continuation can run without a
  captured context.
- Do not create unobserved background work.

## Safety

- Keep credentials, raw API keys, and secret file contents out of logs,
  diagnostics, and exception messages.
- Do not put secrets on the command line.
- Credential files are written with owner-only access where the OS allows it.
- Do not log request bodies that may contain secrets.

## Verification

Build Beacon with the .NET 11 SDK. The project targets `net11.0`.

```bash
dotnet build Beacon.sln
```

Run `dotnet test Beacon.sln` when the solution contains test projects.

- Derive filesystem test paths from `Path.GetTempPath()`, `Path.Combine`, or
  an existing temporary-directory helper to keep tests portable across
  Windows, macOS, and Linux.
- Do not claim coverage a test project does not actually exercise.
