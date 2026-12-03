# ADR-007 — Shared configurable local file storage

Status: Accepted

Approval date: 3 December 2026

## Context

API writes to a relative local root and Worker has no storage registration.

## Decision

Use configurable local storage shared by API and Worker.

## Rationale

Both hosts need access to the same bytes during development.

## Alternatives considered

Separate roots require transfer or replication. Object storage is a future option. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Define the root, permissions, storage key format and failure recovery in M0.3.

## Implementation status

API local storage exists. Shared storage wiring is pending.

## Related milestones

M0.3. See the [milestone register](../milestones/README.md).
