# Risk and Issues Register

> **Revalidated 2026-11-30** in [modernization/AUDIT_FINDINGS.md](modernization/AUDIT_FINDINGS.md):
> R-01 to R-22 were re-confirmed in code; R-16 is outdated (NuGet now has High advisories; npm
> has 10 High / 10 Moderate); R-09 is re-rated Medium; new findings F-01, F-02, F-05, F-13 to
> F-17, F-19 and others are added there with evidence. This register remains the detailed
> rationale for the R-items.

> Assessed: 2026-08-15 against `develop@eb84105`
> Scope: current source, configuration, tests, CI, dependencies, and deployment artifacts

## Severity model

| Severity | Meaning |
| --- | --- |
| Critical | Immediate compromise/data loss is likely or already demonstrated; release blocker |
| High | Plausible security/privacy loss, message loss/corruption, or production outage; fix before public Production |
| Medium | Material reliability, performance, maintainability, or defense-in-depth gap |
| Low | Hygiene/documentation inconsistency with limited immediate impact |

No confirmed Critical issue was found in the reviewed baseline. The High issues below are release blockers for a trustworthy public deployment.

## Ranked summary

| ID | Severity | Area | Issue |
| --- | --- | --- | --- |
| R-01 | High | Trust boundary | Clients can create fake system messages and arbitrary mention notifications |
| R-02 | High | Privacy/correctness | Read-receipt privacy is bypassed; group unread/read state is globally modeled (fixed: T3.4) |
| R-03 | High | Reliability | Offline/reconnect path can silently lose or duplicate messages (fixed: T3.5) |
| R-04 | High | Realtime/scale | Presence supports one connection per user and is process-local (fixed: T3.2, T3.2b) |
| R-05 | High | Privacy | User search/profile APIs disclose email and phone data broadly (fixed: T3.8) |
| R-06 | High | Abuse prevention | OTP/login rate limiting is spoofable and per-instance (fixed: T3.6) |
| R-07 | High | Session security | Refresh tokens are stored plaintext with no family/reuse handling or cleanup (fixed: T3.7) |
| R-08 | High | Deployment | Reverse-proxy HTTPS handling is absent; cookie behavior can fail behind TLS termination |
| R-09 | High | Local security | Development databases/object store are exposed on all host interfaces with known defaults |
| R-10 | High | Operations/data | Migrations/index creation run at app startup; no backup/restore/rollback runbook |
| R-11 | Medium | Media privacy | Durable attachment reads are anonymous capability URLs |
| R-12 | Medium | Data lifecycle | Orphaned media, deleted-message objects, legacy media, and stale rows lack cleanup policy |
| R-13 | Medium | Performance | Message/conversation mapping causes N+1 cross-store queries |
| R-14 | Medium | Resource abuse | Several lists and request collections are unbounded or weakly validated |
| R-15 | Medium | Consistency | SQL and Mongo writes have no outbox/reconciliation mechanism |
| R-16 | Medium | Dependency | npm reports five high advisories; dependency audits are not CI gates |
| R-17 | Medium | Testing | Risk-heavy message/group/hub paths and frontend logic lack direct tests |
| R-18 | Medium | Error/API design | Broad controller catches bypass consistent ProblemDetails behavior |
| R-19 | Medium | Observability | No distributed trace/correlation ID, metrics, alerting, or error monitoring |
| R-20 | Medium | Container/web hardening | Images run as default/root users; nginx lacks key security headers |
| R-21 | Medium | Maintainability | Large hub/services/page and stringly typed domain values raise change risk |
| R-22 | Low | DX/toolchain | Tool versions, formatting, and app-specific frontend docs are not governed |

## High severity

### R-01 — Client-controlled trusted message fields and arbitrary mentions

Evidence:

- `DTOs/MessageDtos.cs` exposes `GroupId`, `IsSystemMessage`, `SystemMessageType`, `Mentions`, arbitrary `Type`, and arbitrary media URLs in `SendMessageRequest`.
- `Services/MessageService.cs` copies those fields directly into the stored Mongo message.
- `Hubs/ChatHub.cs` loops through supplied mention IDs and sends `MentionReceived` without proving that each mentioned user belongs to the conversation.

Impact:

- A normal member can create UI-trusted “system” messages.
- A user can send message previews, sender identity, and conversation identifiers to unrelated online users, enabling cross-conversation information disclosure and notification spam.
- Arbitrary remote media URLs can be embedded in messages, bypassing the upload ownership/security pipeline.

Action:

- Split client and internal message commands.
- Derive `GroupId`, sender, system status, forwarded status, and trusted metadata server-side.
- Allow only known message types and require media asset IDs owned by the sender.
- Intersect mentions with active conversation members and cap their count.
- Add negative REST/SignalR tests for every trusted field.

Acceptance:

- Supplying trusted fields from a client has no effect or returns validation failure.
- Non-members never receive mention events or message previews.
- System messages can only originate from internal group/channel operations.

### R-02 — Read-receipt privacy and multi-recipient semantics are incorrect

Evidence:

- `MessageService.MarkMessageReadAsync` checks `User.ShowReadReceipts`.
- `ChatHub.MarkConversationAsRead` always broadcasts `MessageViewersUpdated` and `ConversationMarkedAsRead` after calling it.
- `ChatHub.MessageRead` ignores the method’s return value and always broadcasts read/view events; its separate client-provided `conversationId` is not tied to the message’s actual conversation.
- `MessageService.GetUnreadMessagesAsync` filters on one global `Status != "read"` rather than `ViewedBy` for the current user.

Impact:

- Users who disable receipts still reveal that they viewed messages.
- The first reader in a group can set the global status to read, causing other members’ unread processing to miss that message.
- A caller with access to two conversations can request read events for a message ID in one conversation while broadcasting the status into another.

Action:

- Make per-user `ViewedBy`/receipt state authoritative for groups.
- Return a structured result that says whether public receipt fan-out is allowed.
- Resolve the conversation ID from the stored message, never from a parallel client argument.
- Gate all viewer/status events on authorization and privacy.

Acceptance:

- Privacy-off users reset their own unread state without emitting viewer/read events.
- Each group member’s unread state is independent.
- Cross-conversation message/conversation ID combinations are rejected.

### R-03 — Message loss and duplication around disconnects

> Status 2026-12-22: fixed by T3.5 (send acknowledgement, idempotent retry, client send queue,
> unique Mongo index created at startup); see F-07 in
> `docs/modernization/AUDIT_FINDINGS.md`. The evidence below describes the code before the fix.

Evidence:

- `useChatActions.ts` queues only when `navigator.onLine` is false. If the network is “online” but SignalR is disconnected, it logs that the message will auto-send but does not enqueue it.
- `ChatHub.SendMessage` catches failures and sends a `MessageError` event, then returns normally; `connection.invoke` can therefore resolve despite failed persistence.
- `offlineQueue.ts` deletes a queued item as soon as `invoke` resolves.
- `Message.TempId` is not unique and `CreateMessageAsync` does not deduplicate.
- Manual reconnect logic in `signalr.ts` does not use `withAutomaticReconnect`; the retry counter is not a reliable bound.

Impact:

- Optimistic messages can remain visible locally but never be stored or delivered.
- An accepted message with a lost acknowledgement can be inserted again on retry.
- reconnect attempts may be unbounded or stop without flushing queued work.

Action:

- Introduce a stable client message ID scoped by sender with a unique Mongo index.
- Return an explicit persisted acknowledgement from the hub or use a REST command/outbox pattern.
- Queue on transport state/failure, not `navigator.onLine`.
- Remove a queued item only after a matching server acknowledgement.
- Use tested automatic reconnect with bounded jitter/backoff and a visible terminal failure state.

Acceptance:

- Fault-injection tests cover disconnect before send, during persistence, after persistence/before ack, and reconnect.
- Each client ID produces at most one stored message.
- The UI distinguishes pending, retrying, failed, and confirmed messages.

### R-04 — Connection registry breaks multi-tab/device and horizontal scale

> Status 2026-12-22: fixed by T3.2 (set of connections per user, `Clients.User` routing) and T3.2b
> (presence shared through Redis). The evidence below describes the code before those tasks.

Evidence:

- `Services/ConnectionRegistry.cs` stores `ConcurrentDictionary<Guid, string>`: one connection ID per user.
- `TryRemove` deletes by user without checking that the disconnecting connection matches the registered one.
- The registry is an in-process singleton; Redis is configured only as the SignalR backplane.
- Direct delivery, typing, presence suppression, controller notifications, and Web Push online suppression consult this registry.

Impact:

- A second tab/device replaces the first; closing the old connection can remove the new one.
- Only one device receives direct events.
- Different API instances disagree on whether a user is online, leading to missed realtime events or duplicate push/email.

Action:

- Model `user -> set(connectionId)` and remove only the current connection.
- Prefer SignalR user targeting (`Clients.User`) with a stable `IUserIdProvider`.
- If presence is required, store expiring per-connection presence in Redis or a dedicated presence service.
- Add two-tab, two-device, and two-node tests.

Acceptance:

- All active connections receive appropriate events.
- Closing one connection does not unregister another.
- Online/push suppression behaves consistently across instances.

### R-05 — Authenticated PII is overexposed

> Status 2026-12-23: fixed in T3.8 (`docs/modernization/AUDIT_FINDINGS.md` F-09); the public fields are listed in
> `docs/modernization/FEATURE_MAP_AND_CONTRACTS.md` section 2.

Evidence:

- `UserService.GetUserByIdAsync` and `SearchUsersAsync` populate `Email` and `PhoneNumber`.
- `GET /api/users/{id}` and `GET /api/users/search` require authentication but no relationship or field-level privacy.
- Conversation DTOs also include phone number for participants.

Impact:

- Any account can enumerate personal authentication identifiers and legacy phone data.
- Exposure increases phishing, spam, and account-targeting risk and may create privacy/compliance obligations.

Action:

- Create separate self/private/public user DTOs.
- Return only ID, display name, avatar, and explicitly public presence fields to other users.
- Search by normalized identifier server-side without returning it unless product policy requires it.
- Add privacy-contract tests.

Acceptance:

- Non-self responses omit email/phone by default.
- Product documentation states which profile fields are public and why.

### R-06 — Rate-limit trust and distribution gaps

> Status 2026-12-23: fixed in T3.6 (`docs/modernization/AUDIT_FINDINGS.md` F-03): OTP attempt budget,
> resend cooldown and trusted proxies in part (a), IP limits shared through Redis in part (c).
> The evidence below describes the earlier state.

Evidence:

- `appsettings.json` configures `RealIpHeader: X-Real-IP`.
- No trusted proxy/forwarded-header setup exists in `Program.cs`.
- `Program.cs` uses `AddInMemoryRateLimiting`.
- OTP generation has no per-email cooldown/attempt budget beyond IP rules.

Impact:

- Direct clients may spoof the real-IP header unless an upstream proxy always strips it.
- Limits reset per instance and can be multiplied by horizontal scaling.
- Email OTP endpoints can be abused for mailbox spam and cost consumption.

Action:

- Define trusted proxy networks and normalize client IP once.
- Ignore forwarded IP headers from untrusted peers.
- Move security-sensitive counters to Redis and add per-identifier cooldowns/attempt limits without enabling account enumeration.

Acceptance:

- Spoofed headers do not change the effective client identity.
- Limits hold across multiple instances.
- OTP abuse tests cover IP, normalized email, resend cooldown, and validation attempts.

### R-07 — Refresh tokens are recoverable from a database breach

Evidence:

- `AuthService` stores and queries the raw refresh token in `RefreshTokens.Token`.
- Rotation revokes one token but has no token family, reuse detection, or descendant revocation.
- No purge job removes expired/revoked rows.

Impact:

- A read-only SQL breach yields usable session credentials.
- Replay of an older stolen token is not distinguished from normal invalid use.
- The table grows indefinitely.

Action:

- Store a keyed hash/token digest, compare digests, and reveal the raw token only once.
- Add token family/parent identifiers and revoke the family on reuse.
- Schedule bounded cleanup and expose session revocation controls if needed.

Acceptance:

- Database values cannot be replayed as cookies.
- Reuse of a rotated token revokes its family and is auditable.
- Expired/revoked records are pruned by policy.

### R-08 — Reverse-proxy and refresh-cookie deployment risk

Status: fixed in T3.6 (trusted proxies, client address) and T3.9 (scheme, HSTS); the evidence below is the state before.

Evidence:

- `AuthController` chooses `Secure`/`SameSite` based on `Request.IsHttps`.
- `Program.cs` has `UseHttpsRedirection` but no `UseForwardedHeaders`.
- The deployment guide asks operators to preserve the original scheme but provides no enforced proxy trust configuration.

Impact:

- Behind TLS termination, the API may see HTTP, issue `SameSite=Lax` non-secure cookies, reject cross-site session restoration, or redirect incorrectly.
- Trusting all forwarded headers would be unsafe; trusting none is nonfunctional.

Action:

- Configure known proxies/networks and run forwarded-header middleware before HTTPS/cookie decisions.
- Add a Production integration test that simulates the approved proxy chain.
- Document same-origin vs cross-origin deployment patterns.

Acceptance:

- Production responses always issue `Secure; HttpOnly; SameSite=None` when the public request is HTTPS.
- Untrusted forwarded headers cannot spoof scheme or client IP.

### R-09 — Local services are network-exposed with public defaults

Evidence:

- `docker-compose.yml` publishes SQL `1433`, Mongo `27017`, Redis `6379`, and MinIO `9000/9001` without a `127.0.0.1` bind.
- Default passwords are committed for local convenience; Redis has no password.
- Only ClamAV is explicitly loopback-bound.

Impact:

- On a laptop or shared host with permissive firewall rules, known credentials/services can be reached from the LAN.

Action:

- Bind all development ports to `127.0.0.1`.
- Require explicit opt-in for remote access and document firewall/TLS/auth requirements.

Acceptance:

- Default Compose listeners are loopback-only.
- A remote-host port scan cannot reach the services.

Status (2026-12-02): Compose listeners bound to `127.0.0.1` in T1.5 (F-22); see
`docs/modernization/AUDIT_FINDINGS.md`. A remote port scan was not run.

### R-10 — Unsafe production data-change/recovery posture

Evidence:

- `Program.cs` runs Mongo index creation, EF `MigrateAsync`, and seeding on every non-Testing startup.
- No separate migration job, deploy manifest, rollback procedure, backup schedule, restore drill, or point-in-time recovery targets are present.

Impact:

- Concurrent replicas can race on startup migrations.
- A long/failed migration blocks readiness and complicates rollback.
- SQL/Mongo/object storage can become inconsistent after partial failure, with no documented recovery path.

Action:

- Move schema changes to a single controlled release job.
- Classify migrations as backward-compatible/expand-contract.
- Define backups and test restoration for SQL, Mongo, and S3 as one recovery unit.

Acceptance:

- Application instances start without schema mutation.
- A staging deploy and rollback are repeatable.
- A documented restore drill meets stated RPO/RTO.

## Medium severity

### R-11 — Anonymous media capability URLs

`MediaController.GetAsset/GetThumbnail` use `[AllowAnonymous]`; authorization is possession of a random UUID. This is documented, but chat attachments are normally private content. URLs can leak through logs, referrers, browser history, or forwarded messages. Decide explicitly between public capability URLs and conversation-scoped access. If privacy is required, use authorized delivery or short-lived signed URLs and a dedicated media origin.

### R-12 — Incomplete media/data retention

Uploads can be abandoned before being attached to a message. Deleting a message clears the URL but does not delete its durable asset. An owner can delete an asset still referenced by a message. Legacy `/media/...` files were not rescanned. Soft-deleted assets awaiting failed cleanup, expired invite links, and refresh tokens have no sweeper. Add reference tracking, retention windows, retryable cleanup jobs, and an auditable legacy-media migration/rescan/expiry policy.

### R-13 — N+1 cross-store query cost

`MessageService.MapToMessageDtoAsync` performs SQL sender and reaction-user queries plus a Mongo reply query per message. `ConversationService.GetUserConversationsAsync` loads all conversations, then fetches last message and group information per row. Batch by IDs, prefetch related users/replies, paginate conversations, and measure query count/latency before and after.

### R-14 — Unbounded/weakly validated requests

`GetMessages` passes client `skip` and `limit` directly to Mongo. Unread retrieval is unbounded. Forward destinations, group member IDs, mentions, metadata/waveform arrays, and comments are not consistently capped. `CreateConversationRequest` does not reject empty/self/nonexistent participants. Add central validators, safe limits, cursor pagination, and request-body limits.

### R-15 — Cross-store consistency

Messages live in Mongo while membership/unread/counters/media ownership live in SQL. Message insertion, unread increments, push dispatch, scheduled-post counter updates, and media references are separate operations. Failures can create drift. Define authoritative data per invariant, use an outbox/idempotent consumers where needed, and add reconciliation jobs/metrics.

### R-16 — Dependency advisories and update process

On 2026-08-15, NuGet reported no known vulnerabilities. npm reported five High advisories: React Router in the production tree and `brace-expansion`, `js-yaml`, and `nanoid` in tooling. The React Router advisory targets RSC mode, which this Vite SPA does not use, reducing immediate exploitability; the dependency should still be patched to a fixed version. Add automated update PRs and audit gates with documented exceptions and expiry dates.

### R-17 — Missing tests at the highest-risk boundaries

The repository has 175 backend and 20 E2E tests, but no frontend unit/component suite and no coverage metric. Direct coverage is weak for `MessageService`, `GroupService`, `ChannelService`, and `ChatHub`. WebApplicationFactory uses EF InMemory, not real SQL/Mongo/Redis. Add test-first coverage for R-01 through R-04, then provider-real integration tests and frontend failure/reconnect tests.

### R-18 — Inconsistent errors and swallowed failures

Many controllers/hub methods catch broad `Exception`, log, and return ad-hoc bodies or SignalR error events. This duplicates the global handler and makes client behavior inconsistent; some hub calls look successful to `invoke`. Introduce typed application exceptions/results, central HTTP mapping, and explicit hub acknowledgements. Do not expose internal errors in Production.

### R-19 — Insufficient observability

Serilog request logging and health checks are good beginnings. There are no distributed correlation IDs across HTTP/hub/background jobs, OpenTelemetry traces, business metrics, central error service, dashboards, alerts, or SLOs. At minimum instrument send latency/failure, queue age, reconnects, push results, scheduler lag, database latency, cleanup backlog, and readiness failures.

### R-20 — Container and HTTP hardening

The API and web Dockerfiles do not set a non-root `USER`, health checks, read-only filesystem expectations, or image digest policy. nginx sets caching only; it lacks CSP, HSTS, `X-Frame-Options`/`frame-ancestors`, `Referrer-Policy`, and `Permissions-Policy`. Add runtime hardening and scan/sign images in CI. CSP needs testing because the app loads Giphy and media origins.

### R-21 — Concentrated complexity

`ChatPage.tsx`, `MessageService.cs`, `ChatHub.cs`, `GroupService.cs`, and `MediaService.cs` are large. Repeated string values encode states/roles/types, increasing invalid-state risk. Decompose behind tests into commands/policies/query mappers, use typed constants/enums at boundaries, and avoid a wholesale Clean Architecture rewrite.

## Low severity

### R-22 — Developer-experience drift

- Full solution build actually needs .NET 10, but README requirements imply .NET 8 is sufficient.
- No `global.json`, `.nvmrc`, Node `engines`, or common root task runner exists.
- GitHub CI uses Node 20; GitLab uses Node 24.
- `dotnet format --verify-no-changes` reports 35 whitespace diagnostics and is not gated.
- `web/README.md` is the Vite template.
- `scripts/mongo-init.js` and runtime Mongo index definitions differ.

Pin supported toolchains, add a single verification command, make formatting deterministic, and replace the frontend template README with application-specific guidance.

## Risk treatment order

1. R-01 and R-02: close privacy/trust-boundary bugs.
2. R-03 and R-04: establish correct delivery, idempotency, and multi-connection behavior.
3. R-05 through R-09: protect identity/session/deployment boundaries.
4. R-10, R-15, and R-19: make Production changes and failures recoverable/observable.
5. R-11 through R-14 and R-17: lock down data lifecycle, bounds, performance, and regression coverage.
6. R-16, R-18, R-20 through R-22: institutionalize maintenance and DX gates.
