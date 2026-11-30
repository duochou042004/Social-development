# ADR-0001: Incremental modernization of the existing system; no rewrite

- Status: Accepted (2026-11-30, approved by the repository owner at Gate G0 in session 3)
- Deciders: repository owner

## Context

The application is a working messaging product with 11 controllers, a 14-method SignalR hub,
27 realtime events, 11 SQL migrations, a Mongo message store with persisted media URLs,
175 backend tests and 20 E2E tests. The 2026-08-15 review and the 2026-11-30 revalidation found
serious but local defects (trust boundary, receipts, routing, ack/idempotency, dependency
advisories, unsupported platform). `.github/copilot-instructions.md` prescribes Clean
Architecture + CQRS and a feature-based frontend, which the code does not follow.

## Decision

Modernize in place: (A) targeted security/correctness fixes and the .NET 10 upgrade first,
then (B) staged refactoring toward a modular monolith inside the existing project, each slice
behind tests. Do not perform a partial or full rewrite, and do not adopt a CQRS/mediator
framework as a goal in itself. The pragmatic Controller/Hub -> Service -> Data layering is
accepted as the current standard; module boundaries are introduced where defects cluster.

## Consequences

- Public contracts (REST, hub, Mongo document shape, media URLs, cookie) are preserved.
- `.github/copilot-instructions.md` architecture rules are aspirational for new modules only;
  agents follow `AGENTS.md` where the two conflict.
- Revisit if a measured limit (throughput, team size, deploy independence) cannot be met
  within the monolith.
