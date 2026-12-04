# ADR-006 — Fresh database and synthetic development data

Status: Accepted

Approval date: 3 December 2026

## Context

The previous database and uploaded files have separate Windows backups.

## Decision

Create a fresh PostgreSQL database with synthetic development data. Preserve the Windows database and backups.

## Rationale

A clean start avoids coupling Linux development to old paths and incomplete file metadata.

## Alternatives considered

Importing legacy rows and files would require mapping and reconciliation. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Create repeatable synthetic fixtures and restrict resets to the GeoPortal development database. Fixture contents and seed mechanics are pending.

## Implementation status

Backup verification was supplied and accepted with the baseline. PostgreSQL provisioning is pending.

## Related milestones

M0.2, M0.4. See the [milestone register](../milestones/README.md).
