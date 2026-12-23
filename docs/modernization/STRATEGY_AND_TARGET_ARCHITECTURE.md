# Modernization Strategy and Target Architecture

> Status: **Proposed, awaiting review** (2026-11-30). Nothing here is approved for
> implementation until the owner signs off; see [ROADMAP.md](ROADMAP.md) gates.

## 1. Options considered

| | (A) Targeted fixes | (B) Staged refactor into a modular monolith | (C) Partial or full rewrite |
| --- | --- | --- | --- |
| What | Patch dependencies, fix confirmed bugs in place, move to .NET 10 | A, plus reorganize the API into feature modules, thin hub/controllers, explicit commands, outbox; split `ChatPage` into feature folders | New backend (for example Clean Architecture + CQRS) and/or new frontend, migrate data |
| Benefit | Fastest risk reduction; closes F-01..F-11 | Durable maintainability; makes delivery/ack/presence fixes structural; enables tests at the right seams | Clean slate matching `.github/copilot-instructions.md` |
| Cost (one developer) | 2-4 weeks | A + 6-10 weeks, interleaved | 4-8 months to parity (11 controllers, 14 hub methods, 27 events, 11 migrations, 20 E2E flows) |
| Regression risk | Low per change, test-guarded | Medium, controlled by slicing behind tests | High: parity gaps across a large feature surface |
| API/data compatibility | Preserved | Preserved (contracts in FEATURE_MAP are the guardrail; additive changes only) | At risk: message URLs, Mongo document shape, cookie/session, SignalR event names |
| Rollback | Per-PR revert | Per-slice revert; no big-bang | Parallel run or cutover; expensive |
| Evidence for | 175 passing tests, broad working features, strong config validation | Large files (`ChatPage.tsx` 1,303 lines, `MessageService.cs` 945, `ChatHub.cs` 891, `GroupService.cs` 879); bugs cluster at hub/service seams | None found that the stores, framework or language block the product |

**Decision proposed: A now, then B in slices. Reject C.** No evidence shows the architecture
itself prevents correctness; the defects are local (trust boundary, receipts, routing, ack).
A rewrite would discard working, tested behavior and put stored data contracts at risk.
Recorded in [ADR-0001](../adr/0001-incremental-modernization-not-rewrite.md).

## 2. Retain / refactor / replace per area

| Area | Decision | Rationale and evidence | Findings addressed |
| --- | --- | --- | --- |
| Platform (.NET) | **Upgrade** to .NET 10 LTS | .NET 8 out of support; tests already on .NET 10 | F-02 |
| Data stores (SQL Server + MongoDB + Redis + S3) | **Retain** | Ownership split is coherent; no store-level limitation found. Add outbox and reconciliation rather than consolidating | F-23 (R-15) |
| Auth: OTP, JWT, refresh cookie | **Retain + targeted fixes** | Design is sound (memory token, HttpOnly cookie, CSPRNG OTP); gaps are attempt budget, hashing, rotation race, proxy handling | F-03, F-10, F-11 |
| Rate limiting | **Replace** AspNetCoreRateLimit with a small middleware on Redis counters (D-42; first proposed: built-in `Microsoft.AspNetCore.RateLimiting`), and a hub filter | Unmaintained package; per-instance; hubs uncovered | F-03, F-13, F-19 |
| Validation | **Refactor**: keep FluentValidation core, drop deprecated auto-validation, validate hub commands explicitly | Deprecated package; hub bypass | F-13, F-19 |
| `ChatHub` | **Refactor** into a thin adapter returning typed acknowledgements; routing via `Clients.User`/groups | Holds business logic, swallows errors, duplicates fan-out | F-04..F-08, F-14 |
| `ConnectionRegistry` | **Replace** (small component) with `IUserIdProvider` + `Clients.User`; optional Redis presence | Single connection, process-local | F-08, F-05 |
| `MessageService` | **Refactor** into send command, receipt policy, query/mapping (batched), reactions (atomic) | 945 lines, N+1, trust boundary, lost updates | F-04, F-06, F-15, F-23 |
| Forwarding | **Consolidate** into one service command | Three divergent paths | F-14 |
| Groups/Channels services | **Retain + refactor** membership change side effects (SignalR group sync) and channel fan-out | Correct permissions model; side effects missing | F-05, F-16, F-17 |
| Media pipeline | **Retain + targeted fix** | Good layering (inspect, scan, store, own); decoder restriction missing | F-01 |
| Notifications | **Retain + fix** recipient selection | Aggregation and Web Push are well built | F-17 |
| Frontend shell, routing, auth context | **Retain** | Works; lazy routes; memory token | |
| `ChatPage`, chat context/hooks | **Refactor** into feature folders (`features/chat`, `features/groups`, `features/channels`, ...) in E2E-protected slices; server state to TanStack Query gradually | 1,303-line page with direct API calls | F-21 (R-21) |
| Offline queue + SignalR client wrapper | **Rewrite** (small, bounded module) around the ack contract with `withAutomaticReconnect` | Current logic cannot be fixed without the new contract | F-07 |
| CI | **Refactor**: add format, audit, secret scan, coverage, container scan gates; pin toolchains | Missing gates, Node 20 | F-12, F-18, F-25 |
| Containers/deploy | **Refactor** images (non-root, supported bases); **add** migration job and staging deploy later | No deploy path | F-20, F-23 (R-20) |

## 3. Target architecture (end of Phase 3 in the roadmap)

```mermaid
flowchart LR
    SPA["React SPA<br/>feature folders<br/>TanStack Query + ack-based send queue"] -->|"REST (ProblemDetails)"| API
    SPA <-->|"SignalR JSON<br/>typed acks, auto-reconnect"| Hub
    subgraph API["ASP.NET Core 10 modular monolith (one deployable)"]
        Hub["ChatHub adapter<br/>+ HubFilter (auth, rate limit, validation)"]
        Ctl["Controllers (thin)"]
        subgraph Modules
            Identity["Identity<br/>OTP, tokens, users"]
            Messaging["Messaging<br/>send/receipt/reaction commands, queries"]
            Groups["Groups & Channels<br/>membership + realtime group sync"]
            Media["Media<br/>inspect, scan, store"]
            Notify["Notifications<br/>push/email"]
        end
        Outbox["Outbox dispatcher<br/>(hosted service)"]
    end
    Hub --> Messaging
    Ctl --> Identity & Messaging & Groups & Media & Notify
    Messaging --> Mongo[("MongoDB 8<br/>messages + outbox")]
    Identity & Groups & Media --> SQL[("SQL Server 2022")]
    Outbox --> Notify
    Outbox --> SQLProj["SQL projections<br/>(unread, counters)"]
    API --> Redis[("Redis<br/>backplane, presence, rate limits, OTP")]
    Media --> S3[("S3")]
    Migr["Migration job<br/>(release step)"] --> SQL
    Migr --> Mongo
```

Principles:

1. One deployable; modules are folders/namespaces with explicit interfaces inside
   `MessagingApp.Api` first. Split into projects only if build or ownership needs it.
2. Commands are validated server-side; trusted fields are never bound from clients.
3. Every client-originated mutation carries a client ID; the server acknowledges after
   persistence; retries are idempotent ([ADR-0003](../adr/0003-message-send-acknowledgement-and-idempotency.md)).
4. Realtime routing by user and group, not by a single stored connection
   ([ADR-0004](../adr/0004-realtime-connection-routing-and-presence.md)).
5. Post-persistence side effects (unread counters, push, channel counters) go through an
   outbox written with the message (Mongo) and processed idempotently.
6. Schema/index changes run in a release job, not at app startup; changes follow
   expand/contract so the previous version can still run during rollback.
7. Public contracts (REST routes, hub methods/events, message document fields, media URLs)
   change only additively, with deprecation before removal.

## 4. What is explicitly out of scope

Calls, native clients, end-to-end encryption, search-engine migration, database consolidation,
microservices, and a Clean Architecture/CQRS framework migration. These remain in
`docs/DEVELOPMENT_PLAN.md` "Longer term" and need their own decision records.
