# ADR-010 — Loopback-only development exposure

Status: Accepted

Approval date: 3 December 2026

## Context

The API currently lacks authentication and customer ownership checks.

## Decision

Restrict development exposure to loopback until appropriate authentication and authorisation exist.

## Rationale

This limits who can reach endpoints that read and mutate records.

## Alternatives considered

A shared network environment would first require appropriate access controls. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Check host publishing, launch profiles and forwarding. Exposure exceptions require approval.

## Implementation status

Existing API and Web profiles use localhost. Future database and revised profiles require verification.

## Related milestones

M0.2, M0.3, M0.4, v0.6. See the [milestone register](../milestones/README.md).
