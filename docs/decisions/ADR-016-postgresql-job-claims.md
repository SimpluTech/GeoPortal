# ADR-016 — PostgreSQL job claims, leases and recovery

Status: Accepted

Approval date: 5 December 2026

## Context

The API registers Pending jobs. Concurrent Workers need to acquire ownership without holding database transactions during file processing. A stopped or disconnected Worker can leave an incomplete attempt.

## Decision

Claim one due Pending job in a short PostgreSQL Read Committed transaction using a row lock with `FOR UPDATE SKIP LOCKED`. Record a unique claim token, an attempt count and a lease deadline from database time. Require committed and live ownership before work begins. Fence renewal, retry, completion and failure with the current token and live lease. Recover expired claims with bounded retries and classify permanent failures separately. Keep enum values 1–4. Use an additive migration and audit the backlog before activation.

## Rationale

PostgreSQL already owns the queue state. Short locks let multiple Workers claim different rows without introducing a broker.

## Consequences

Queue ordering is approximate under contention. Processing attempts can overlap after lease expiry, so the claim token must fence durable effects. Database leases allow at-least-once attempts and do not prevent duplicate registrations. Recovery must preserve terminal results. PostgreSQL-specific queries and migration behaviour need real database coverage.

## Implementation status

M2.2 implements the schema and claim adapter. M2.3 implements the guarded lifecycle and tests scoped orchestration with a synthetic processor in isolation. M2.4 adds an explicitly enabled synthetic manifest Worker with fenced pointer publication. The default Worker remains heartbeat-only. Actual GIS conversion remains future work.

[M2.1 architecture](../milestones/M2.1-background-processing-architecture.md) · [M2.2 implementation](../milestones/M2.2-queue-schema-and-atomic-claims.md)
