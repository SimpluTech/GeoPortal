# ADR-009 — Docker Compose for the development database

Status: Accepted

Approval date: 3 December 2026

## Context

The development database needs repeatable provisioning alongside other local projects.

## Decision

Use Docker Compose for the GeoPortal development database.

## Rationale

Project-scoped resources simplify isolation and setup.

## Alternatives considered

A host-installed or remote database would require separate provisioning and isolation. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Use GeoPortal-owned resources and verify the image digest, volume path and port binding. Service definition is pending.

## Implementation status

Template variables exist. Compose services are pending.

## Related milestones

M0.2. See the [milestone register](../milestones/README.md).
