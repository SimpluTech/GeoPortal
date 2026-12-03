# ADR-004 — PostgreSQL 18 and PostGIS 3.7

Status: Accepted

Approval date: 3 December 2026

## Context

LocalDB is the current provider and the platform will eventually need spatial querying.

## Decision

Use PostgreSQL 18 with PostGIS 3.7.

## Rationale

The approved versions provide relational storage and a spatial extension in the same database.

## Alternatives considered

PostgreSQL without PostGIS would defer spatial database capability. SQL Server is the existing baseline. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Introduce a PostgreSQL schema and verify extension provisioning. The image digest is pending M0.2.

## Implementation status

Approved target. SQL Server remains active.

## Related milestones

M0.2, v0.8. See the [milestone register](../milestones/README.md).
