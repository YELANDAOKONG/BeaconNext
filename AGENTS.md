# Agent Instructions

These instructions apply to the entire repository.

## Required reading

Read these documents before changing production code:

1. [BUSINESS.md](BUSINESS.md) defines the product boundary and business rules.
2. ARCHITECTURE.md defines component ownership and runtime semantics.
3. STANDARDS.md defines coding, dependency, and verification rules.

When a design decision changes, update the relevant document in the same
change. Implementation must never become the only source of truth.

## Skills

Before starting work, check the available skills. If a skill matches the task,
load it and follow it instead of working from memory.

## Non-negotiable invariants

- Do not add, remove, or update NuGet packages without explicit user approval.
- Runtime text is plain English. No emoji in exceptions, logs, or UI chrome.
- Secrets never appear in source, logs, diagnostics, or commit contents.
- Public data values are immutable. One type per file. File-scoped namespaces.
- No top-level statements. Explicit `Program.Main`.

## Change rules

- Ask before adding a project or a public architectural boundary.
- Keep assembly ownership consistent with ARCHITECTURE.md.
- Do not perform repository history operations unless explicitly requested.

## Verification

While developing, run the narrowest relevant build. Follow the verification
rules in STANDARDS.md before handoff.
