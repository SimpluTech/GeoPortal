# ADR-013 — Environment variables and local secrets

Status: Accepted

Approval date: 3 December 2026

## Context

Future database settings introduce credentials and host-specific configuration.

## Decision

Use environment variables and local secrets. Keep credentials out of Git.

## Rationale

Each developer can supply private values without changing shared configuration.

## Alternatives considered

Tracked secret values or a managed development secrets service have different exposure and operational costs. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Publish placeholder templates and ignore local secret files. Runtime bindings and secret delivery details are pending.

## Implementation status

M0.1 adds the template and ignores. Runtime wiring is pending.

## Related milestones

M0.1, M0.2, M0.3. See the [milestone register](../milestones/README.md).
