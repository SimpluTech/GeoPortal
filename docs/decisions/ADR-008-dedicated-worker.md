# ADR-008 — Dedicated background Worker

Status: Accepted

Approval date: 3 December 2026

## Context

Geospatial operations can outlast an HTTP request and consume significant CPU or memory.

## Decision

Keep a dedicated Worker. Implement actual job processing in v0.4.

## Rationale

This separates request handling from execution and lets the hosts run independently.

## Alternatives considered

Running conversion inside API requests or adding an external job platform would change operational boundaries. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Define job claims, retries, recovery and idempotency before enabling processing.

## Implementation status

The hosted Worker emits a heartbeat. It does not process jobs.

## Related milestones

M0.3, v0.4. See the [milestone register](../milestones/README.md).
