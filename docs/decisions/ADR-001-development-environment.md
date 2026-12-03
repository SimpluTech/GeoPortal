# ADR-001 — WSL2 Ubuntu development environment

Status: Accepted

Approval date: 3 December 2026

## Context

GeoPortal moved from Windows development to a native Linux checkout.

## Decision

Use WSL2 with Ubuntu 24.04 for development.

## Rationale

It gives developers a Linux runtime on Windows and aligns with the future Linux deployment target.

## Alternatives considered

Native Linux and a Windows-only workflow are possible alternatives. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Keep the checkout and generated data in the Linux filesystem and preserve the existing Windows copy.

## Implementation status

WSL2 Ubuntu 24.04.5 and the Linux checkout were verified.

## Related milestones

M0.0, M0.4. See the [milestone register](../milestones/README.md).
