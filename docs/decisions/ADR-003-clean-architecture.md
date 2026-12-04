# ADR-003 — Clean Architecture and six projects

Status: Accepted

Approval date: 3 December 2026

## Context

The current solution separates Domain, Application, Infrastructure, API, Web and Worker.

## Decision

Retain Clean Architecture and the existing six application projects.

## Rationale

Keep the domain independent of persistence, hosting and geospatial engines.

## Alternatives considered

Consolidating projects or splitting into additional services would change boundaries during migration. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Keep provider and storage adapters in Infrastructure and runtime wiring in the hosts.

## Implementation status

Project structure exists. Customers and jobs bypass service boundaries in places.

## Related milestones

M0.1, v0.3.2. See the [milestone register](../milestones/README.md).
