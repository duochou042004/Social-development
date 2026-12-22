# Project Review

> **Revalidated 2026-11-30**: the findings below still hold (no product code changed since
> `eb84105`), but several facts are outdated: .NET 8 is now out of support, NuGet now reports
> High advisories (section 7 "no known vulnerable packages" is no longer true), and npm reports
> 10 High / 10 Moderate. Current baseline, new findings and the modernization strategy are in
> [modernization/README.md](modernization/README.md).

> Review status: **Complete**
> Review date: **2026-08-15**
> Baseline: branch `develop`, commit `eb84105`
> Initial worktree: clean; the only changes made by this review are documentation organization and the planning documents under `docs/`.

## 1. Executive summary

Social Development is a feature-rich web messaging platform, not a starter chat demo. It implements passwordless email-OTP authentication, one-to-one and group conversations, broadcast channels, realtime delivery, media and document sharing, replies/forwarding/reactions, scheduled posts, offline retry, per-user conversation archiving, browser push notifications, and group administration.

The repository is a credible MVP with a strong security-hardening baseline. The API and SPA compile cleanly, the backend has 175 passing tests, CI covers both GitHub and GitLab, and the deployment configuration fails closed for many unsafe Production settings. The most important remaining work is correctness and operability rather than adding more headline features.

The main concerns found in the current code are:

1. Client-controlled message fields allow fake system messages and arbitrary-user mention notifications.
2. Read-receipt privacy and multi-recipient unread semantics are inconsistent in `ChatHub`/`MessageService`.
3. `ConnectionRegistry` is single-connection and process-local, so multiple tabs/devices and horizontal scale do not behave as claimed.
4. The offline send path can lose messages and has no server-side idempotency.
5. Authenticated user APIs expose email/phone information broadly.
6. Production proxy/cookie handling, database migrations, backups, observability, and deployment manifests are incomplete.
7. Hot query paths contain N+1 cross-store lookups and some unbounded result sizes.

The recommended immediate sequence is in [DEVELOPMENT_PLAN.md](DEVELOPMENT_PLAN.md). Detailed severity and evidence are in [RISK_AND_ISSUES.md](RISK_AND_ISSUES.md), and the current runtime/data flow is in [ARCHITECTURE.md](ARCHITECTURE.md).

## 2. Review scope and method

The review covered:

- every tracked path and top-level configuration file;
- Git history and current branch/remotes;
- backend composition, controllers, hub, services, models, data contexts, migrations, health checks, middleware, and configuration validation;
- frontend entry points, routes, contexts, hooks, services, stores, components, build configuration, and E2E suite;
- test projects, CI definitions, container definitions, environment templates, and operational guides;
- source-wide searches for TODOs, placeholders, broad catches, logging, validation, security headers, telemetry, cleanup jobs, and dependency risks.

Generated EF Core migration designer files and the very large historical chat transcripts under `docs/history/` were inspected structurally rather than line by line. They are generated/historical artifacts, not active runtime logic. Product-critical source paths, current guides, and current/historical roadmap summaries received priority.

## 3. What the project does

### User-facing capability

- Passwordless email OTP registration/login using Brevo.
- Short-lived JWT access tokens held in browser memory and rotated HttpOnly refresh cookies.
- One-to-one messaging over SignalR, with offline pending delivery.
- Groups with owner/admin/member roles, member approval, mute/ban, ownership transfer, invite links, pins, mentions, notification preferences, and read receipts.
- Public/private channels with discovery, subscriptions, one-way publishing, scheduled posts, reactions, forwarding, and view tracking.
- Images, videos, audio/voice, documents, stickers, and Giphy GIFs.
- Message search, edit, delete, reply, forward, reactions, typing, read state, and per-user conversation archiving.
- IndexedDB-backed outgoing queue and Web Push notifications.

### Operational capability

- SQL Server for users, relationships, membership, tokens, configuration-like state, and media ownership.
- MongoDB for message documents.
- Redis for distributed OTP storage and the SignalR backplane when configured.
- Filesystem storage in Development; S3-compatible storage is required in Production.
- ClamAV scanning and signature/container inspection for Production uploads.
- Health endpoints, structured console logging, Docker images, local infrastructure Compose, GitHub Actions, and GitLab CI.

## 4. Technology stack

| Area | Technology and evidence |
| --- | --- |
| API | ASP.NET Core 8 (`src/MessagingApp.Api/MessagingApp.Api.csproj`) |
| Language | C# with nullable reference types and implicit usings |
| Realtime | SignalR plus optional StackExchange.Redis backplane (`Program.cs`, `Hubs/ChatHub.cs`) |
| Relational persistence | EF Core 8 and SQL Server; 11 migrations |
| Message persistence | MongoDB Driver 3.10; message/index setup in `Data/MongoDbContext.cs` |
| Cache/backplane | Redis via `Microsoft.Extensions.Caching.StackExchangeRedis` and SignalR Redis |
| Auth | JWT bearer, email OTP, HttpOnly refresh cookie |
| Validation/errors | FluentValidation for auth only, DataAnnotations elsewhere, `ProblemDetails` safety net |
| Logging | Serilog console/request logging |
| Media | ImageSharp, S3 via AWS SDK, filesystem fallback, ClamAV, optional `ffprobe` |
| Notifications | VAPID Web Push and Brevo email fallback |
| SPA | React 19, TypeScript 5.9 strict mode, Vite 7, React Router 7 |
| Client state | React Context, TanStack Query for selected catalogs, Zustand for limited UI state |
| HTTP/realtime clients | Axios and `@microsoft/signalr` |
| Styling/UI | Tailwind CSS, Lucide icons, custom “brutal” component classes |
| Testing | xUnit/Moq/WebApplicationFactory, EF InMemory, Playwright Chromium |
| Delivery | Multi-stage API/web Dockerfiles, nginx SPA image, GitHub Actions, GitLab CI |

Notable version alignment issue: the API targets `net8.0`, while the test project targets `net10.0` and references ASP.NET Core testing 10.x. A full solution build therefore requires the .NET 10 SDK even though the root README says “.NET SDK 8 or newer.” There is no `global.json`, `.nvmrc`, or `engines` declaration to pin local toolchains.

## 5. Repository structure

| Path | Responsibility |
| --- | --- |
| `README.md` | Product overview, local setup, commands, API surface, troubleshooting |
| `MessagingApp.sln` | API and xUnit test solution |
| `src/MessagingApp.Api/Program.cs` | Process entry point, dependency injection, auth, CORS, rate limiting, health, migrations, hub/routes |
| `src/MessagingApp.Api/Controllers/` | HTTP endpoints for auth, users, conversations, messages, groups, channels, media, stickers, GIFs, invites, notifications |
| `src/MessagingApp.Api/Hubs/ChatHub.cs` | Realtime messaging, presence, delivery/read state, typing, forwarding, group/channel fan-out |
| `src/MessagingApp.Api/Services/` | Auth, OTP, email, JWT, message/group/channel logic, media, malware scan, storage, Web Push |
| `src/MessagingApp.Api/Data/` | SQL EF context and Mongo context/index creation |
| `src/MessagingApp.Api/Models/` | SQL entities and Mongo message document |
| `src/MessagingApp.Api/DTOs/` | HTTP/SignalR request and response contracts |
| `src/MessagingApp.Api/Configuration/` | Production configuration validation and typed storage/scanner/push settings |
| `src/MessagingApp.Api/HealthChecks/` | SQL, Mongo, Redis, storage, and malware-scanner readiness |
| `src/MessagingApp.Api/Migrations/` | EF Core schema history and sticker seed logic |
| `tests/MessagingApp.Tests/` | 175 backend unit/pipeline tests |
| `web/src/main.tsx` | Browser bootstrap and root error boundary |
| `web/src/App.tsx` | Query client, auth/chat providers, lazy routes, route protection |
| `web/src/pages/` | Route-level UI; `ChatPage.tsx` is the main feature coordinator |
| `web/src/components/` | Reusable messaging, media, navigation, modal, settings, and feedback UI |
| `web/src/contexts/` | Auth/session and core chat state |
| `web/src/hooks/` | Chat mutations, realtime event binding, offline synchronization |
| `web/src/services/` | REST client, SignalR, token memory, IndexedDB queue, browser notifications |
| `web/src/stores/` | Zustand UI and sticker selection state |
| `web/e2e/` | 20 Playwright tests plus auth/chat helpers |
| `docker-compose.yml` | Local SQL Server, MongoDB, Redis, MinIO, optional ClamAV |
| `scripts/mongo-init.js` | Initial Mongo collection/index setup |
| `.github/workflows/ci.yml` | GitHub backend/frontend/E2E gates |
| `.gitlab-ci.yml` | GitLab equivalent pipeline |
| `docs/guides/` | Deployment, Web Push, and Giphy operational guides |
| `docs/requirements/` | Vietnamese Phase 1–3 product requirements |
| `docs/history/` | Superseded assessments/status snapshots and development transcripts |

The active review set is intentionally kept at the top of `docs/`; older status documents are historical and must not be treated as current ground truth.

## 6. Entry points and commands

### Backend

Entry point: `src/MessagingApp.Api/Program.cs`.

```bash
dotnet restore MessagingApp.sln
dotnet build MessagingApp.sln --configuration Release
dotnet test tests/MessagingApp.Tests/MessagingApp.Tests.csproj --configuration Release
dotnet run --project src/MessagingApp.Api/MessagingApp.Api.csproj --launch-profile http
```

The Development HTTP profile listens on `http://localhost:5071`. Startup creates Mongo indexes, applies EF migrations, and seeds default stickers outside the `Testing` environment.

Generate VAPID keys:

```bash
dotnet run --project src/MessagingApp.Api/MessagingApp.Api.csproj -- --generate-vapid-keys
```

### Frontend

Entry point: `web/src/main.tsx`; routes/providers are in `web/src/App.tsx`.

```bash
cd web
npm ci
npm run dev
npm run lint
npx tsc -b
npm run build
npm run preview
npm run test:e2e
```

The Vite dev server defaults to port 5173. `VITE_SERVER_URL` sets the API origin at build time; it defaults to `http://localhost:5071`.

### Infrastructure and images

```bash
docker compose up -d
docker compose --profile media-security up -d clamav
docker build -f src/MessagingApp.Api/Dockerfile -t messaging-api .
docker build -f web/Dockerfile --build-arg VITE_SERVER_URL=http://localhost:5071 -t messaging-web web
```

Compose supplies infrastructure only; it does not run the API or SPA.

### CI/deploy

- GitHub: pushes to `develop`, `feature/**`, and `fix/**`; pull requests to `develop` or `main`.
- GitLab: all branch and merge-request pipelines.
- Both define backend build/test, frontend lint/type-check/build, and full-stack Playwright jobs.
- No release/deployment job, environment manifest, registry publish, migration job, or rollback automation is present.

## 7. Verification performed on 2026-08-15

| Check | Result |
| --- | --- |
| `dotnet restore MessagingApp.sln` | Pass |
| `dotnet build ... --configuration Release --no-restore` | Pass, 0 warnings / 0 errors |
| xUnit suite | Pass, 175/175, 0 skipped |
| `npm ci` | Pass; 290 packages audited |
| `npm run lint` | Pass, no findings |
| `npx tsc -b` | Pass |
| `npm run build` | Pass; 1,890 modules, largest emitted chunk 270.64 kB before gzip |
| Playwright discovery | 20 tests found in 12 spec files |
| Full Playwright runtime | Not rerun: Docker is unavailable in this review environment |
| `dotnet format --verify-no-changes --no-restore` | Fail: 35 whitespace diagnostics |
| NuGet vulnerable-package audit | No known vulnerable packages |
| npm audit | 5 high advisories; 2 are in the production dependency tree through React Router |
| `git diff --check` | Pass |

The historical `docs/history/PROJECT_STATUS.md` records 20/20 Playwright passing in the repository’s full-stack CI environment. That is useful evidence, but it is not substituted for a fresh runtime result here.

## 8. Tests, CI, linting, and type checking

### Strengths

- The backend suite has meaningful auth, media, storage, malware scan, Web Push, configuration, and pipeline coverage.
- `WebApplicationFactory` exercises the real ASP.NET middleware/controller surface.
- Playwright covers auth/session, realtime messaging, group roles, scheduled post visibility, durable media, archive restoration, notification deep links, and sticker catalog lifecycle.
- Both CI systems run the same three broad gates.
- TypeScript strictness includes unused identifiers, switch fallthrough, and unchecked side-effect imports.

### Gaps

- There are no frontend unit/component tests (no Vitest/RTL).
- There is no coverage collection or threshold.
- Backend “integration” tests replace SQL with EF InMemory and storage with fakes; they do not validate SQL Server behavior, Mongo queries/indexes, Redis, migrations, or cross-store consistency.
- `MessageService`, `GroupService`, `ChannelService`, and `ChatHub` have little or no direct behavior coverage despite containing the riskiest authorization/realtime logic.
- E2E coverage is mostly happy-path; bans/mutes, invite expiry/max-use races, negative authorization, multi-device behavior, reconnect/ack loss, and read-receipt privacy are absent.
- CI does not run `dotnet format --verify-no-changes`, dependency audit gates, code coverage, secret scanning, SAST, container scanning, or SBOM generation.
- GitHub uses Node 20 while GitLab uses Node 24; local unpinned toolchains can diverge further.

## 9. Architecture and code quality observations

### Positive patterns

- Controllers generally delegate to services instead of embedding data access.
- Authorization checks exist inside message/group/channel services, not only at controller attributes.
- Production startup validation is unusually thorough and runs before migrations/external connections.
- JWT access tokens are memory-only in the SPA; refresh tokens use an HttpOnly cookie.
- Uploads have size/extension/signature inspection, malware scanning, storage abstraction, stable IDs, ownership-aware deletion, and range support.
- Mongo has indexes for main message access patterns.
- SQL group creation uses execution strategies and transactions.
- Client routes are lazy-loaded; large third-party bundles are manually split.
- Historical hardening work is well documented and test-backed.

### High-impact problems

- `SendMessageRequest` exposes trusted server fields (`IsSystemMessage`, `SystemMessageType`, `GroupId`) and arbitrary `Mentions`/media URLs. `MessageService` persists them directly, and `ChatHub` sends mention previews to every supplied user ID without confirming membership.
- `MessageService.MarkMessageReadAsync` honors `ShowReadReceipts`, but `ChatHub.MarkConversationAsRead` and `ChatHub.MessageRead` broadcast read/view events regardless. Group unread selection also uses a single global `Status` instead of per-user `ViewedBy`.
- `ConnectionRegistry` maps one user to one connection, removes by user rather than matching connection ID, and is not distributed. Closing one tab can unregister a newer tab; remote-node presence is invisible.
- Sending through SignalR has no durable acknowledgement contract. Hub methods catch errors and return normally, so the client can treat failure as success. When `navigator.onLine` is true but SignalR is disconnected, `useChatActions` neither queues nor retries the message despite its log message.
- There is no idempotency/unique constraint on `TempId`; an accepted message followed by a lost acknowledgement can be duplicated on retry.
- User lookup/search responses include email and phone fields for any authenticated caller.

### Maintainability and consistency

- Largest active files: `web/src/pages/ChatPage.tsx` (1,303 lines), `MessageService.cs` (945), `ChatHub.cs` (891), `GroupService.cs` (879), and `MediaService.cs` (790).
- `ChatPage` still coordinates many group/channel actions and makes numerous direct API calls.
- Message mapping performs per-message SQL sender/reaction lookups and a Mongo reply lookup, producing N+1 cross-store queries. Conversation lists also fetch last-message/group information per row.
- Controllers frequently catch `Exception` and return ad-hoc `{ message }`/`{ error }` payloads, bypassing the otherwise-good global ProblemDetails handler.
- Domain values such as roles, conversation types, message types, statuses, and notification levels are repeated as strings.
- Message, channel-post, forward, member, mention, and pagination validation is incomplete; `GetMessages` does not clamp `skip`/`limit`.
- `web/src/hooks/useSignalRChatEvents.ts`, `offlineQueue.ts`, `signalr.ts`, and media components contain extensive production console logging.
- The frontend remains organized mostly by technical file type (`components`, `services`, `types`) rather than feature; this differs from the repository’s own stated standard.
- No active-code TODO/FIXME markers were found. The gaps are design/behavior issues, not explicit TODOs.

### Potential dead or stale elements

- `POST /api/auth/verify-otp` consumes the OTP but does not establish a verified session; a subsequent register/login with that OTP fails. The current UI bypasses this endpoint, making it effectively misleading/dead. Removed on 2026-12-22 (D-40).
- `RefreshTokenRequest` remains in `AuthDtos.cs`, although refresh now reads only the cookie. Removed on 2026-12-22.
- `web/README.md` is still the generic Vite template and does not document this application.
- `scripts/mongo-init.js` creates only an older subset of indexes while runtime code creates a newer, different set.
- Historical status sections contain superseded “pending” plans and environment-specific notes; they are retained under `docs/history/`, not considered current.

## 10. Performance and scalability

- Redis enables SignalR group fan-out and shared OTP storage, but presence/direct routing still relies on the local `ConnectionRegistry`.
- `GetUserConversationsAsync` has no pagination and performs per-conversation SQL/Mongo work.
- `MapToMessageDtoAsync` performs multiple dependent data-store calls for each message; a 50-message page can generate over 100 extra queries.
- `GetUnreadMessagesAsync` is unbounded.
- Regex message search is a safe-regex implementation but cannot use the Mongo text index and will scan as history grows.
- Channel discovery over-fetches and re-ranks in memory; deep `skip` pages are not stable or complete because the database query is capped before the in-memory skip.
- Unread counts, subscriber counts, post counts, SQL memberships, and Mongo messages span separate writes without an outbox/reconciliation process.
- Automatic migrations and index creation at every application startup complicate safe multi-instance rollouts.
- No load tests, SLOs, latency budgets, or capacity limits are documented.

## 11. Configuration, environments, and secrets

Primary configuration sources:

- `src/MessagingApp.Api/appsettings.json`: local Development defaults.
- `src/MessagingApp.Api/appsettings.Production.json`: clears unsafe inherited values.
- `src/MessagingApp.Api/appsettings.Example.json`: JSON template.
- `.env.example`: environment-variable checklist and Compose credentials.
- `web/.env.example`: `VITE_SERVER_URL`.

ASP.NET environment variables use `__`, for example:

- `ConnectionStrings__SqlServerConnection`
- `ConnectionStrings__MongoDbConnection`
- `ConnectionStrings__RedisConnection`
- `JwtSettings__Secret`
- `BrevoSettings__ApiKey`
- `Deployment__PublicBaseUrl`
- `Deployment__CorsAllowedOrigins`
- `MediaStorage__*`
- `MalwareScanning__*`
- `WebPush__*`
- `GiphySettings__ApiKey`

Current strengths:

- Production rejects wildcard hosts, insecure/loopback origins, default JWTs/database credentials, incomplete S3/scanner/Brevo/Web Push settings, and invalid VAPID material.
- Real local overrides and `.env` files are ignored.
- Existing guides clearly state that secrets belong in environment/secret stores.

Current concerns:

- `appsettings.json` and Compose include known Development credentials. That is acceptable only on isolated local machines, yet SQL/Mongo/Redis/MinIO ports bind to all interfaces rather than loopback (fixed 2026-12-02 in T1.5, F-22: loopback only).
- `RealIpHeader` trusts `X-Real-IP` without a configured trusted-forwarder middleware, and rate-limit counters are in memory per instance.
- Refresh tokens are stored plaintext in SQL and expired/revoked rows are never purged.
- The historical status records that a Brevo key was once committed and must be rotated; there is no evidence in this clone that rotation was completed.
- No `UseForwardedHeaders` exists. Cookie security uses `Request.IsHttps`, which can break cross-site refresh cookies or HTTPS redirection behind TLS termination.
- Docker images run as root/default users and the web nginx config lacks CSP, HSTS, frame, referrer, and permissions headers.

## 12. Documentation and roadmap found in the repository

Documentation has been organized as:

- active review/planning: `docs/PROJECT_REVIEW.md`, `docs/DEVELOPMENT_PLAN.md`, `docs/RISK_AND_ISSUES.md`, `docs/ARCHITECTURE.md`;
- operations: `docs/guides/`;
- product requirements: `docs/requirements/`;
- historical assessments/transcripts: `docs/history/`.

Existing product requirements cover three phases:

- Phase 1: authentication, one-to-one realtime messaging, conversation management, foundational infrastructure/UI.
- Phase 2: media/voice, message interactions, stickers/GIFs, offline queue, search, notifications, files, UX.
- Phase 3: groups, roles/moderation, channels, group-scale pagination and notifications.

The latest historical roadmap (`docs/history/PROJECT_SURVEY.md` and `PROJECT_STATUS.md`) prioritizes legacy-media policy, deeper regression coverage, incremental decomposition, staging/operations, observability, and only later video calling. Those priorities remain directionally sound, but the present review adds higher-priority correctness/security work around trusted message fields, read receipts, connection routing, and delivery idempotency.

No issue tracker export or open GitHub issue list is stored locally. No active source TODOs were found. There are no tags/releases in this clone; `main` and `develop` exist, and `origin` points to GitHub.

## 13. Strengths and weaknesses

### Strengths

- Broad, coherent feature surface across API, realtime, persistence, and browser UI.
- Strong recent security improvements in authentication, upload handling, configuration validation, and Web Push.
- Clean compiler/linter/type-check results.
- Substantial backend and full-stack automated testing.
- Good local infrastructure and clear Production configuration templates.
- Pragmatic layered architecture that is understandable without a framework-heavy rewrite.
- Careful backward compatibility for legacy media and migration of existing sticker/device data.

### Weaknesses

- Several correctness/privacy boundaries are implemented in one layer but bypassed in another.
- Realtime delivery/presence architecture does not meet multi-tab, multi-device, or multi-node claims.
- Message delivery lacks durable acknowledgements and idempotency.
- Cross-store query and consistency patterns will become expensive at scale.
- Core classes and the primary page remain too large for safe rapid change.
- Frontend unit testing, database-realistic integration testing, coverage metrics, and load testing are missing.
- Production operations are not complete: no deployment manifests, migration job, backups/restore drill, alerting/tracing, or rollback procedure.
- Dependency and formatting checks are not CI gates.
- User/privacy data contracts are broader than necessary.

## 14. Overall assessment

This repository is a strong development-stage messaging MVP and a good base for continued work. It should not yet be described as horizontally scalable or production-ready. A focused one-to-two-week hardening sprint can close the most serious trust, read-state, and delivery gaps. The following one-to-two months should establish multi-device correctness, real datastore integration coverage, bounded/efficient queries, and a repeatable staging deployment with observability and recovery.

Feature expansion such as calls, native clients, or end-to-end encryption should wait until those foundations are measured and reliable.
