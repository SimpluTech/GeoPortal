# ADR-015 — Future GDAL integration

Status: Accepted

Approval date: 3 December 2026

## Context

Future GIS workflows require reading, converting and transforming datasets across formats.

## Decision

Integrate GDAL in a later milestone.

## Rationale

This keeps native geospatial processing outside the foundation migration.

## Alternatives considered

The README previously proposed external GDAL processes. Native bindings remain an integration option. This section records comparison for context. Formal evaluation is unverified.

## Consequences

Choose invocation, packaging, resource limits and format support during the GDAL milestone.

## Implementation status

No GDAL processing is implemented.

## Related milestones

v0.7. See the [milestone register](../milestones/README.md).
