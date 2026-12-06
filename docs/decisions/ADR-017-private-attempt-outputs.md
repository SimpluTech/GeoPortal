# ADR-017 — Private attempt outputs and fenced publication

Status: Accepted

Approval date: 5 December 2026

## Context

PostgreSQL and local storage commit independently. A crash or stale Worker can leave bytes after ownership changes, and a lost commit acknowledgement can obscure whether the database refers to those bytes.

## Decision

Create private, exclusive staging and output paths scoped to the job ID and claim token. Promote on the same filesystem without overwrite, then publish a single relative result pointer through a guarded database transition. Reconcile ambiguous commit outcomes before cleanup. Revalidate input at the managed file-open boundary. Classify missing, inaccessible and indeterminate input using only available evidence. Keep physical paths and raw errors out of API responses.

## Rationale

A stale attempt cannot overwrite another attempt's bytes. A database reader sees a result only through the committed pointer.

## Consequences

Crashes can leave orphan bytes. Keep ambiguous output until reconciliation establishes ownership and references. Local filesystem trust and durability assumptions must be documented and tested. Start with operator-supervised reconciliation and add automatic cleanup only after a separate safety review.

## Implementation status

M2.4 implements opened-input validation, development manifest placement, fenced pointer publication and conservative attempt-local cleanup. Orphan reconciliation is manual. Production conversion and public downloads remain future work.

[M2.1 architecture](../milestones/M2.1-background-processing-architecture.md) · [M2.2 implementation](../milestones/M2.2-queue-schema-and-atomic-claims.md)

M2.5 verifies Linux regular-file input, PostgreSQL-side lease evaluation and attempt-owned completion. The API continues to redact output pointers and failure details.
