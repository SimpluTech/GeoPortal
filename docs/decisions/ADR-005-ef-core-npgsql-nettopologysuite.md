# ADR-005 — EF Core 10, Npgsql and NetTopologySuite

Status: Accepted

Approval date: 3 December 2026

## Context

Persistence is implemented in EF Core and the target database needs spatial type mapping.

## Decision

Use EF Core 10 with Npgsql and NetTopologySuite for PostgreSQL spatial mapping.

## Rationale

This preserves the ORM and enables a tested spatial type mapping.

## Alternatives considered

Direct SQL and postponing geometry mapping are possible alternatives. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Verify version compatibility, timestamp semantics, spatial type round-trips and the transitive dependency graph. Exact package versions and spatial schema are pending.

## Implementation status

EF Core exists with the SQL Server provider. Npgsql and NetTopologySuite are pending.

## Related milestones

M0.2, v0.8. See the [milestone register](../milestones/README.md).
