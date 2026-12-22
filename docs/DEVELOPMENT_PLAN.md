# Development Plan

> **Sequencing update 2026-11-30**: [modernization/ROADMAP.md](modernization/ROADMAP.md) inserts
> two phases before the "Do first" list below: Phase 1 (dependency security patches, image
> decoder restriction, characterization tests, CI report gates) and Phase 2 (.NET 10 LTS
> migration, because .NET 8 left support on 2026-11-10). Items S1-S9 and M1-M10 remain the
> detailed specifications and are referenced from the roadmap.

> Planning baseline: `develop@eb84105`, reviewed 2026-08-15
> Goal: move from a strong MVP to a trustworthy, operable messaging product without a speculative rewrite

## Planning conventions

| Effort | Typical scope |
| --- | --- |
| S | Up to 2 focused developer-days |
| M | 3–7 developer-days |
| L | 1–3 developer-weeks or cross-cutting work |

Effort assumes one developer familiar with ASP.NET Core/React. Security and data-model changes require review even when the code change is small.

## Do first — strict order

1. Freeze feature work and add regression tests reproducing trusted-field/mention and read-receipt failures.
2. Remove client authority over system/group/message metadata and validate mention membership.
3. Repair read-receipt privacy and per-user group unread state.
4. Define a server acknowledgement/idempotency contract, then fix the offline queue around it.
5. Replace one-connection/process-local presence assumptions.
6. Minimize public user DTOs and harden distributed rate limits.
7. Fix forwarded HTTPS/cookie behavior and bind local infrastructure to loopback.
8. Patch audited npm dependencies and make dependency/format checks repeatable.
9. Only then start performance decomposition and staging deployment work.

Items 1–8 are the recommended release gate before exposing the application to untrusted users.

## Short term — next 1–2 weeks

### S1. Lock down the message command boundary

- **Priority:** P0
- **Effort:** M
- **Why:** A normal client can currently set system-message fields and mention arbitrary online users, causing impersonation, spam, and message-preview disclosure.
- **Evidence:** `DTOs/MessageDtos.cs`, `Services/MessageService.cs`, `Hubs/ChatHub.cs`.
- **Approach:**
  - Create a public send command containing only conversation ID, content/type, owned asset reference, reply ID, mentions, and client message ID.
  - Create a separate internal system-message command not reachable from model binding.
  - Derive sender/group/system/forwarded fields on the server.
  - Validate type/content combinations, asset ownership, reply membership, mention membership, count limits, and known enum values.
- **Acceptance criteria:**
  - Client-supplied `IsSystemMessage`, `SystemMessageType`, `GroupId`, sender/status, or forwarded flags cannot affect stored messages.
  - Non-members never receive mention events or previews.
  - Unknown message types and non-owned assets are rejected with consistent 4xx ProblemDetails.
  - Unit/integration tests cover each rejected field and valid group/channel/system flows.

### S2. Correct read receipts and unread state

- **Priority:** P0
- **Effort:** M
- **Why:** The privacy setting is bypassed by hub broadcasts, and a global message status does not represent independent group readers.
- **Evidence:** `MessageService.MarkMessageReadAsync`, `GetUnreadMessagesAsync`, `ChatHub.MarkConversationAsRead`, `ChatHub.MessageRead`.
- **Approach:**
  - Treat `ViewedBy` (or a dedicated receipt collection) as per-user truth for group/channel messages.
  - Resolve a message’s conversation server-side.
  - Return an explicit receipt result containing `changed`, `mayBroadcast`, and authoritative message/conversation IDs.
  - Keep one-to-one display status as a projection, not the group source of truth.
- **Acceptance criteria:**
  - A privacy-off user clears local unread counts without emitting viewer/read events.
  - Two group recipients can read independently in either order.
  - Mismatched message/conversation IDs cannot create events.
  - Tests cover one-to-one, group, channel, privacy on/off, repeated reads, and multiple devices.

### S3. Add durable send acknowledgements and idempotency

- **Priority:** P0
- **Effort:** L
- **Why:** The current optimistic/offline path can lose messages when SignalR is disconnected and can duplicate accepted messages after acknowledgement loss.
- **Evidence:** `web/src/hooks/useChatActions.ts`, `web/src/services/offlineQueue.ts`, `web/src/services/signalr.ts`, `ChatHub.SendMessage`, `Message.TempId`.
- **Approach:**
  - Rename `TempId` to a stable client message ID and require it for client-originated sends.
  - Add a unique Mongo index on `(senderId, clientMessageId)` and return the existing record on retry.
  - Return a typed hub acknowledgement only after persistence; do not swallow command failures as successful invocations.
  - Queue on connection state/failure, not `navigator.onLine`.
  - Persist user ID with each IndexedDB item and keep terminal failures visible/retryable.
  - Use SignalR automatic reconnect with bounded exponential backoff and jitter.
- **Acceptance criteria:**
  - Fault-injection tests prove at-least-once transport produces exactly one stored message.
  - “Online browser, disconnected hub” messages enter the queue.
  - Queue entries are deleted only after matching server acknowledgement.
  - Messages reach a visible failed state after bounded retries and can be retried manually.

### S4. Make realtime routing multi-connection safe

- **Priority:** P0
- **Effort:** M
- **Why:** A second tab/device replaces the first, an old disconnect can unregister the new connection, and multiple API nodes disagree about presence.
- **Evidence:** `Services/ConnectionRegistry.cs` and all direct `Clients.Client(connectionId)` call sites.
- **Approach:**
  - Prefer `Clients.User(userId)` with an explicit `IUserIdProvider`.
  - If presence is needed, store a set of connection records with TTL/heartbeat in Redis.
  - Remove a connection only when its exact ID disconnects.
  - Separate “can route realtime” from “suppress push” policy.
- **Acceptance criteria:**
  - Two tabs and two devices both receive intended events.
  - Closing one connection leaves others online.
  - Two API replicas produce the same presence/push decision.
  - Automated tests cover connection ordering and stale TTL cleanup.

### S5. Minimize public user data

- **Priority:** P0
- **Effort:** S
- **Why:** Any authenticated account can currently receive other users’ email and phone values.
- **Evidence:** `Services/UserService.cs`, `ConversationService.cs`, `Controllers/UsersController.cs`.
- **Approach:**
  - Define `CurrentUserDto`, `PublicUserDto`, and search result contracts.
  - Return authentication identifiers only to the account owner or explicit administrative workflows.
  - Review UI usage before removing fields.
- **Acceptance criteria:**
  - Other-user, search, and conversation responses omit email/phone.
  - Self profile retains required account fields.
  - Contract tests prevent regression.

### S6. Harden OTP/rate limiting

- **Priority:** P0
- **Effort:** M
- **Why:** `X-Real-IP` can be untrusted, in-memory limits multiply across instances, and OTP mail can be abused per address.
- **Evidence:** `appsettings.json` and rate-limit registration in `Program.cs`.
- **Approach:**
  - Configure known proxy networks and ignore forwarded headers from other peers.
  - Use Redis-backed security counters.
  - Add normalized-email resend cooldown and validation-attempt limits with generic responses.
  - Remove the misleading standalone `verify-otp` endpoint (done in T3.6 part (d), D-40).
- **Acceptance criteria:**
  - Spoofed headers cannot bypass limits.
  - Limits hold across two instances.
  - OTP resend/attempt tests pass without account enumeration.
  - The endpoint contract is documented and internally consistent.

### S7. Protect refresh tokens at rest

- **Priority:** P0
- **Effort:** M
- **Why:** Raw database values are currently valid bearer credentials, and rotation has no reuse detection or cleanup.
- **Evidence:** `Models/RefreshToken.cs`, `Services/AuthService.cs`.
- **Approach:**
  - Store only a cryptographic digest (prefer HMAC with a separate server key).
  - Add token family/parent metadata and reuse detection.
  - Revoke a family on suspicious replay.
  - Add a bounded cleanup job and index active lookup columns.
- **Acceptance criteria:**
  - A database dump contains no replayable refresh token.
  - Rotated-token reuse revokes the full family.
  - Expired/revoked rows are pruned and tested.

### S8. Fix deployment edge security

- **Priority:** P0
- **Effort:** S
- **Why:** TLS-terminated deployments can issue wrong cookie attributes, and local services are exposed to the LAN with known defaults.
- **Evidence:** `AuthController.cs`, `Program.cs`, `docker-compose.yml`.
- **Approach:**
  - Configure `ForwardedHeaders` with explicit trusted proxies/networks before HTTPS/cookie middleware.
  - Test public HTTPS + cross-origin SPA cookie behavior.
  - Bind SQL/Mongo/Redis/MinIO Compose ports to `127.0.0.1`.
- **Acceptance criteria:**
  - Approved proxied HTTPS produces `Secure; HttpOnly; SameSite=None`.
  - Untrusted forwarded headers are ignored.
  - Default Compose ports are reachable only from localhost.

### S9. Patch and gate dependency/style hygiene

- **Priority:** P1
- **Effort:** S
- **Why:** npm reports five High advisories and formatting currently fails with 35 diagnostics.
- **Evidence:** `web/package-lock.json`, CI files, `dotnet format --verify-no-changes`.
- **Approach:**
  - Update React Router to a fixed version and safe transitive tooling versions.
  - Re-run production/full npm audits and the full test suite.
  - Apply formatter in a dedicated mechanical change.
  - Add non-mutating audit/format checks to CI with documented, expiring exceptions.
- **Acceptance criteria:**
  - `npm audit` has no unaccepted production advisory.
  - NuGet audit remains clean.
  - formatter verification, lint, type-check, build, backend tests, and E2E are green.

## Medium term — 1–2 months

### M1. Build provider-real integration coverage

- **Priority:** P1
- **Effort:** L
- **Why:** EF InMemory and fake storage cannot expose SQL constraints, migrations, Mongo query/index behavior, Redis races, or S3 semantics.
- **Approach:** Add Testcontainers (or CI service-backed fixtures) for SQL Server, MongoDB, Redis, MinIO, and optionally ClamAV. Apply migrations from zero and run focused auth/message/group/media consistency tests.
- **Acceptance criteria:**
  - CI validates a clean migration to the latest schema.
  - Tests cover unique/race constraints, Mongo indexes, Redis OTP/rate behavior, range reads, and multi-store failure cases.
  - Integration tests are isolated and deterministic.

### M2. Add frontend unit/component tests

- **Priority:** P1
- **Effort:** M
- **Why:** Auth refresh, optimistic state, offline retries, notification settings, and realtime reducers are complex but only browser-E2E tested.
- **Approach:** Add Vitest, React Testing Library, MSW, and fake IndexedDB; test hooks/services before extracting more state.
- **Acceptance criteria:**
  - Direct tests cover auth refresh coalescing, queue state machine, SignalR event reduction, read privacy rendering, and notification lifecycle.
  - Coverage is reported; an initial ratchet threshold prevents decline.

### M3. Batch and paginate hot read paths

- **Priority:** P1
- **Effort:** L
- **Why:** Message pages and conversation lists currently generate N+1 cross-store calls and unbounded lists.
- **Approach:**
  - Add cursor pagination for conversations/messages/search.
  - Batch sender/reaction/reply lookups by IDs.
  - Replace regex search with a measured text-search strategy.
  - Fix channel discovery so ranking/pagination is stable.
  - Instrument query count and p95 latency.
- **Acceptance criteria:**
  - Query count grows approximately O(1) per page rather than per item.
  - All limits are clamped and cursor contracts tested.
  - Load tests meet a documented p95 target for realistic conversation/message counts.

### M4. Decompose the core classes test-first

- **Priority:** P1
- **Effort:** L
- **Why:** `ChatHub`, `MessageService`, `GroupService`, `MediaService`, and `ChatPage` concentrate change risk.
- **Approach:**
  - Keep the current pragmatic architecture.
  - Extract message commands, receipt policy, notification fan-out, message query mapping, and group membership policy behind interfaces.
  - Extract ChatPage group/channel management into feature hooks/components.
  - Move read-heavy feature data to TanStack Query only in small E2E-protected slices.
- **Acceptance criteria:**
  - No replacement “god service” is created.
  - Extracted units have direct tests and no behavior change.
  - Core file sizes and coupling decrease; build/lint/E2E stay green at every slice.

### M5. Introduce an outbox and reconciliation

- **Priority:** P1
- **Effort:** L
- **Why:** SQL membership/counters, Mongo messages, and notification delivery can drift after partial failure.
- **Approach:**
  - Define authoritative state for message persistence, unread projection, channel counters, and notifications.
  - Add an idempotent outbox/event processor for post-persistence side effects.
  - Add reconciliation for denormalized counts and stuck jobs.
- **Acceptance criteria:**
  - Injected SQL/Mongo/push failures recover without lost events or double counts.
  - Outbox age/failure metrics exist.
  - Reconciliation is safe to rerun.

### M6. Establish a staging deployment and migration pipeline

- **Priority:** P1
- **Effort:** L
- **Why:** Images exist, but there is no deploy, migration, rollback, or environment definition.
- **Approach:**
  - Choose one target platform.
  - Build/pin/scan/sign API and web images.
  - Run migrations in a single controlled release job using expand/contract changes.
  - Deploy with readiness/startup/liveness probes, resource limits, non-root users, read-only filesystem where possible, and controlled secret injection.
- **Acceptance criteria:**
  - A commit can be promoted to staging reproducibly.
  - Failed readiness halts rollout; rollback is documented and tested.
  - App containers never mutate schema at startup.

### M7. Add observability and SLOs

- **Priority:** P1
- **Effort:** M
- **Why:** Health and console logs cannot explain intermittent delivery, cross-store drift, scheduler delay, or client reconnect failure.
- **Approach:** Add OpenTelemetry traces/metrics, correlation across HTTP/SignalR/background jobs, centralized logs/errors, dashboards, and alert thresholds.
- **Acceptance criteria:**
  - Operators can trace a client message ID from request/ack through persistence and fan-out.
  - Dashboards cover send failures/latency, queue age, active connections, scheduler lag, DB latency, push outcomes, and cleanup backlog.
  - Initial SLOs and alert ownership are documented.

### M8. Define data lifecycle and recovery

- **Priority:** P1
- **Effort:** M
- **Why:** Legacy and orphan media, tokens, invites, soft-deleted assets, and backups lack an end-to-end policy.
- **Approach:**
  - Decide retention for messages/media/tokens/invites/logs.
  - Add safe sweepers with dry-run metrics and idempotent retries.
  - Rescan, migrate, quarantine, or expire legacy media.
  - Back up SQL, Mongo, and object storage; perform a restore drill.
- **Acceptance criteria:**
  - Retention tables identify owner, retention, deletion trigger, and recovery behavior.
  - Cleanup jobs are monitored and tested.
  - Restore meets documented RPO/RTO in staging.

### M9. Standardize API errors and contracts

- **Priority:** P2
- **Effort:** M
- **Why:** Broad controller catches and mixed `{message}`/`{error}` bodies complicate clients and hide hub failures.
- **Approach:** Use typed results/exceptions, central RFC 7807 mapping, stable error codes, OpenAPI response definitions, and explicit hub acknowledgement types.
- **Acceptance criteria:**
  - All HTTP errors follow one documented schema with trace ID and stable code.
  - Hub commands return typed success/failure acknowledgements.
  - Contract tests cover representative validation, authorization, conflict, dependency, and unexpected errors.

### M10. Harden containers and browser delivery

- **Priority:** P2
- **Effort:** M
- **Why:** Runtime containers use default users and the web response lacks key browser security policies.
- **Approach:** Run non-root, pin base images/digests, add health checks/resource constraints, configure CSP/HSTS/frame/referrer/permissions headers, and validate allowed Giphy/media/push origins.
- **Acceptance criteria:**
  - Containers pass a documented baseline scan.
  - The API filesystem is read-only in S3 mode.
  - Security headers are present and do not break application/E2E flows.

## Longer term / expansion ideas

### L1. One-to-one audio/video calls

- **Effort:** L
- **Why:** Natural product expansion after messaging reliability is proven.
- **Approach:** SignalR for signaling only, WebRTC for media, TURN from day one, explicit call-state model, device/permission UX, timeouts/reconnect, missed-call notifications.
- **Acceptance criteria:** Calls work across restrictive NAT through TURN, handle decline/timeout/reconnect, and expose operational quality metrics.

### L2. Group calling through an SFU

- **Effort:** L
- **Why:** Peer-to-peer mesh does not scale for groups.
- **Approach:** Evaluate managed/self-hosted LiveKit, Jitsi, or mediasoup; prototype cost, moderation, recording/privacy, regional latency, and failure handling.
- **Acceptance criteria:** A decision record compares build/buy options and a tested pilot meets participant/quality/cost targets.

### L3. Native mobile clients and APNs/FCM

- **Effort:** L
- **Why:** Current Web Push serves browsers only.
- **Approach:** Define a versioned API/notification device contract, native token lifecycle, deep links, background delivery, and per-device session management.
- **Acceptance criteria:** Device registration/revocation and push delivery are isolated per account/device and covered by provider sandbox tests.

### L4. End-to-end encryption discovery

- **Effort:** L
- **Why:** Private messaging may eventually require stronger confidentiality, but it changes search, moderation, notifications, multi-device sync, backup, and server features.
- **Approach:** Write a threat model and protocol decision record; do not invent cryptography. Evaluate established protocols/libraries and product tradeoffs.
- **Acceptance criteria:** Security review approves the threat model/protocol and clearly states feature limitations before implementation.

### L5. Search and media platform evolution

- **Effort:** L
- **Why:** Mongo regex search and API-proxied media will eventually limit scale.
- **Approach:** Evaluate Mongo Atlas Search/OpenSearch and signed CDN delivery only after measured thresholds are exceeded.
- **Acceptance criteria:** Benchmarks and cost models justify migration; authorization/deletion/privacy remain enforceable.

## Developer-experience improvements

| Item | Effort | Suggested implementation | Acceptance |
| --- | --- | --- | --- |
| Pin toolchains | S | Add `global.json`, `.nvmrc`, Node `engines`; align GitHub/GitLab Node versions | Clean clone uses documented versions and builds both projects |
| Root verification command | S | Add a safe script/Make target for restore, build, test, lint, type-check, build, format-check, and test discovery | One command reproduces CI gates |
| Local full-stack E2E command | M | Script Compose startup, readiness, E2E, logs, and cleanup | Fresh machine can run 20 E2E tests deterministically |
| Frontend README | S | Replace Vite boilerplate with app architecture, env, commands, test and troubleshooting notes | `web/README.md` is project-specific |
| API contract generation | M | Export OpenAPI in CI and optionally generate/check TypeScript contracts | Backend/frontend contract drift fails CI |
| Formatting/editor settings | S | Add `.editorconfig`, deterministic C# formatting, Prettier or agreed TS formatting | `dotnet format --verify-no-changes` and frontend formatting pass |
| Coverage reporting | M | Coverlet for .NET; Vitest coverage for web; publish CI artifacts | Baseline is visible and ratcheted |
| Dependency automation | S | Dependabot/Renovate for NuGet/npm/actions/images with grouped safe updates | Update PRs run all gates; exceptions expire |
| Dev secrets | S | Document `dotnet user-secrets` and local `.env` flow; add secret scanning | No real credentials in tracked/current history |
| Architecture decisions | S | Add short ADRs for message ack/idempotency, presence, media privacy, and deployment target | High-impact decisions are reviewable and durable |

## Suggested milestone gates

### Gate A — Security/correctness candidate

- S1–S8 complete.
- New negative tests green.
- No known unaccepted production dependency advisory.

### Gate B — Staging candidate

- M1–M3, M6, M7, and M9 complete.
- Full xUnit/frontend/E2E/provider-real suites green.
- Staging deploy, rollback, and recovery drill completed.

### Gate C — Production candidate

- M5, M8, and M10 complete.
- Load tests meet SLOs.
- Threat model, privacy policy, retention, incident response, and on-call ownership approved.

### Gate D — Expansion

- Production SLOs remain healthy for an agreed period.
- Only then schedule calls, native apps, E2EE, or search/CDN re-architecture.
