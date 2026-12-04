# ADR-002 — .NET 10 application framework

Status: Accepted

Approval date: 3 December 2026

## Context

All six existing projects target .NET 10.

## Decision

Use .NET 10 for GeoPortal.

## Rationale

Keeping the existing framework avoids a framework migration during the database transition.

## Alternatives considered

Changing the target framework is an alternative with a wider compatibility impact. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Track security servicing and verify the SDK selection from the repository root.

## Implementation status

Projects already target net10.0. M0.1 adds the SDK policy.

## Related milestones

M0.1, M0.4. See the [milestone register](../milestones/README.md).
