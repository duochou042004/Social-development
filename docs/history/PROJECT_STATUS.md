# Project Status — Historical Snapshot

- Repositories: GitHub and GitLab `duochou042004/Social-development`
- Primary integration branch: `develop` (all work merges here; `main` is release-only, currently behind)
- Last updated: 2026-07-28
- Purpose: This document is the authoritative handoff for future Claude sessions. A new session should be able to continue development using only this file plus the repository. Keep it updated as work lands.

> If anything in this document conflicts with the code, the code wins — but then fix this document in the same PR.

---

## 0. TL;DR for a new session

- Real-time messaging platform: **ASP.NET Core 8 API + SignalR** backend, **React 19 + TypeScript + Vite** frontend, **SQL Server + MongoDB + Redis**.
- Authentication is **email OTP delivered via Brevo** (NOT SMS) with **JWT access token + HttpOnly refresh-token cookie**.
- The security roadmap (P0/P1/P2 from `PROJECT_ASSESSMENT.md`) is essentially complete; the current focus is **incremental frontend/backend decomposition** and **TanStack Query + Zustand adoption**.
- The current stacked review branch is green locally: **0-warning Release build,
  175/175 backend tests, clean eslint + tsc, Vite build passes, and 20/20
  Playwright E2E.**
- **Commits on this repo must use the owner's identity and carry NO Claude attribution** (see §16).
- The **E2E roadmap (PRs #1–#7) is complete** (§13/§14): a full-stack CI job ("E2E (Playwright)") covers authentication, realtime messaging, and group management, and is ready to be a required branch-protection check. It already caught and drove the fix of a real auth bug (§3.5). Next phase: the higher-risk frontend work (ChatPage management extraction, realtime TanStack Query migration) behind this net.

---

## 1. Current Project Architecture

### 1.1 High-level

```
Social-development
├── src/MessagingApp.Api        ASP.NET Core 8 Web API + SignalR hub
│   ├── Controllers             REST endpoints (Auth, Users, Conversations, Messages,
│   │                           Groups, Channels, Invite, Media, Gifs, Stickers, Notifications)
│   ├── Hubs                    ChatHub (SignalR realtime gateway)
│   ├── Services                Application services + interfaces
│   ├── Validators              FluentValidation validators (auth DTOs)
│   ├── Middleware              GlobalExceptionHandler (RFC 7807 ProblemDetails)
│   ├── HealthChecks            SQL/Mongo/Redis readiness checks
│   ├── Models                  SQL (EF Core) + MongoDB models
│   ├── Data                    MessagingDbContext (EF/SQL), MongoDbContext, settings
│   ├── Migrations              EF Core migrations + StickerSeeder
│   └── Program.cs              Composition root / middleware pipeline
├── web                         React 19 + TypeScript + Vite frontend
│   ├── src/components          Presentational + shared UI components (36 files)
│   ├── src/contexts            AuthContext, ChatContext (thin providers)
│   ├── src/hooks               useSignalRChatEvents, useChatActions, useOfflineSync
│   ├── src/stores              Zustand stores (uiStore, stickerUiStore)
│   ├── src/services            api (axios), signalr, indexedDB, offlineQueue, browserNotifications
│   ├── src/pages               Route-level pages (ChatPage, Login, Register, Profile, Settings, InviteJoin)
│   ├── src/config.ts           VITE_SERVER_URL-driven runtime config (API/hub/media origins)
│   └── src/types               Shared TS contracts
├── tests/MessagingApp.Tests    xUnit unit + integration tests (targets net10.0)
├── docs                        Assessment, this status doc, phase docs, GIF setup
├── scripts                     mongo-init.js
├── .github/workflows/ci.yml    GitHub Actions CI
├── .gitlab-ci.yml              GitLab CI
├── docker-compose.yml          Local SQL, MongoDB, Redis, MinIO, optional ClamAV
├── src/MessagingApp.Api/Dockerfile   Multi-stage API image
├── web/Dockerfile              Multi-stage web image (Vite build -> nginx)
├── LICENSE                     MIT
└── MessagingApp.sln            Solution (API + test project)
```

### 1.2 Data stores & their roles

- **SQL Server (EF Core)** — identities/users, conversations, group & channel metadata, memberships/roles, invite links, pinned messages, refresh tokens, sticker packs, Web Push subscriptions. Migrations applied automatically at startup (skipped under the `Testing` environment).
- **MongoDB (MongoDB.Driver 3.0)** — message documents (content, media metadata, replies, reactions, mentions, pinned status, system-message metadata, channel view counts, read-receipt user IDs). Indexes created at startup.
- **Redis** — (a) SignalR backplane for horizontal fan-out, (b) OTP distributed cache (`IDistributedCache`), (c) readiness health check target. All optional: if `RedisConnection` is unset, SignalR runs single-instance and OTP uses an in-memory distributed cache.

### 1.3 Runtime / target framework note (IMPORTANT)

- The API targets **net8.0** with `<RollForward>Major</RollForward>`. On this machine only the **.NET 10 runtime/SDK** is installed, so the API actually runs on .NET 10 at runtime.
- The **test project targets net10.0** and uses **`Microsoft.AspNetCore.Mvc.Testing` 10.0.0** so `TestHost` matches the loaded runtime. This avoids the `System.Text.Json` `UnflushedBytes` TestHost incompatibility that occurs when a net8 TestHost is paired with the net10 runtime. **Do not downgrade the test project to net8** unless a real .NET 8 runtime is guaranteed. See §16.

---

## 2. Completed Backend Work

### 2.1 Authentication (email OTP via Brevo)

- **Email is the account identifier.** `User.Email` (nullable, filtered-unique index); `PhoneNumber` kept as optional profile data with a filtered-unique index (`<> ''`). Migration: `AddEmailAuthentication`.
- **OTP flow:** `POST /api/auth/send-otp` generates a crypto-random 6-digit code, stores it in `IDistributedCache` (Redis when configured, else in-memory) with a 5-minute TTL, and delivers it via **Brevo transactional email**. The OTP is **never returned in the response and never logged** (except a Development-only fallback that logs it when no Brevo key is configured, so local dev/tests work).
- `OtpService`: crypto-random codes, constant-time compare (`CryptographicOperations.FixedTimeEquals`), single-use, case-insensitive identifier.
- `IEmailSender` → `BrevoEmailSender`: `SendOtpEmailAsync` + `SendNotificationEmailAsync`; posts to `https://api.brevo.com/v3/smtp/email` with an `api-key` header; HTML-encoded bodies; Development logs instead of sending when no key.
- **JWT + HttpOnly refresh cookie:** access token in the response body (short-lived), refresh token issued as an **HttpOnly cookie** (`Secure` + `SameSite=None` over HTTPS, `Lax` over local HTTP), removed from the body. `refresh-token` and `logout` read the cookie; refresh rotates it; logout clears it.
- **Production configuration guard:** before migrations or external connections,
  the app rejects HTTP/loopback public origins and CORS origins, wildcard hosts,
  placeholder database/Brevo values, and weak/default JWT settings.
  `appsettings.Production.json` clears inherited development endpoints first.
  See `../guides/DEPLOYMENT_CONFIGURATION.md`.

### 2.2 Security hardening (P0 complete)

- OTP leak removed (see above).
- Secrets: JWT secret / connection strings / Brevo key are read from configuration/environment; `appsettings.json` holds dev-only defaults and empty placeholders; `appsettings.Example.json` and `.env.example` document env overrides. `appsettings.Development.json` is gitignored.
- Distributed OTP store (Redis) — see above.
- Upload hardening: uploads use explicit extension whitelists plus image
  decoding or format/container signatures. New assets are streamed through
  ClamAV before persistence, then stored as private filesystem or S3-compatible
  objects with SQL ownership records, stable range-capable API routes,
  `nosniff`, and forced document download. Legacy `/media/...` links remain
  compatible but have not been retroactively scanned.
- IP rate limiting (`AspNetCoreRateLimit`) per-endpoint, stricter on OTP/login/register; `/health` and `/health/ready` are whitelisted; disabled entirely under the `Testing` environment.

### 2.3 Production-readiness (P1 complete)

- **Global exception handling:** `Middleware/GlobalExceptionHandler` (`IExceptionHandler`) + `AddProblemDetails()` → uniform **RFC 7807** responses with a `traceId`; exception detail only outside Production. Wired with `app.UseExceptionHandler()` at the front of the pipeline.
- **Dockerfiles:** multi-stage API (`src/MessagingApp.Api/Dockerfile`, SDK build → aspnet runtime, listens on 8080) and web (`web/Dockerfile`, Vite build → nginx with SPA fallback `web/nginx.conf`; `VITE_SERVER_URL` build arg). `.dockerignore` at root and `web/.dockerignore`.
- **Deployment origins:** generated media URLs use
  `Deployment:PublicBaseUrl`; credentialed CORS uses the configured
  semicolon-separated `Deployment:CorsAllowedOrigins` value. Static media no
  longer appends a conflicting wildcard origin.

### 2.4 Observability + validation (P2)

- **Serilog** structured console logging + `UseSerilogRequestLogging()`; `Microsoft.AspNetCore` noise dropped to Warning.
- **Health checks:** `GET /health` (liveness, no dependency checks) and
  `GET /health/ready` (readiness: SQL, Mongo, configured media storage, malware
  scanner, and Redis when enabled).
- **FluentValidation** for the auth DTOs (single source of truth; data-annotations removed from those DTOs). `AddFluentValidationAutoValidation()` populates ModelState so `[ApiController]` still returns automatic 400 ProblemDetails.

### 2.5 Notifications

- `AggregatingPushNotificationService` keeps a five-second per-user/conversation
  burst window. Offline delivery uses real VAPID Web Push subscriptions; expired
  endpoints (`404`/`410`) are removed, and Brevo email is used only when no
  browser delivery succeeds. Online users receive SignalR and are not sent a
  duplicate server notification.
- Subscription endpoints validate HTTPS, P-256/auth keys, and an explicit
  browser push-service host allowlist. A unique endpoint hash prevents duplicate
  rows and safely transfers a browser when the authenticated account changes.
- Production startup requires a valid VAPID subject/key pair and TTL.
  `--generate-vapid-keys` creates environment-ready keys without starting the
  application. See `../guides/WEB_PUSH_CONFIGURATION.md`.

### 2.6 Backend decomposition (extracted, test-backed)

- `IConnectionRegistry` / `ConnectionRegistry` — connection/presence registry extracted from `ChatHub` (singleton; used by the hub, the notifier, and the Channels/Groups/Invite controllers). Removed all static hub state.
- `GroupPermissions` (static) — pure group role rules (`IsElevated`, `CanRemoveMember`, `CanManageGroupInfo`, `CanAddMembers`) extracted from `GroupService`. 17 unit tests.
- `MessagePreview` (static) — pure notification/preview text builder extracted from `MessageService`. 8 unit tests.

### 2.7 Per-user conversation archiving

- `DELETE /api/conversations/{id}` hides a conversation only for the
  authenticated user. It preserves the other participants, shared message
  history, and group/channel membership, and repeated requests are idempotent.
- Archived memberships are omitted from the conversation list and have their
  unread count cleared. A new incoming message or reopening an existing
  one-to-one chat restores the membership automatically.
- The former sidebar placeholder is now a touch swipe action plus an accessible
  desktop archive button. Unit, authenticated HTTP integration, and real
  SignalR browser tests cover authorization, isolation, reopening, and
  restore-on-message behavior.

### 2.8 Sticker-pack membership lifecycle

- Default packs are universal and ordered before explicitly installed optional
  packs. Membership mutations reject default, missing, and duplicate packs.
- Hand Gestures is now optional. Migration `MakeHandGesturesOptional` first
  appends explicit membership for every existing user, preserving their
  current pack access and existing membership order before changing the pack.
- Service and authenticated HTTP tests cover catalog ordering plus the complete
  add/remove lifecycle and its invalid cases.

### 2.9 Web Push subscription lifecycle

- Migration `ReplaceDeviceTokensWithWebPushSubscriptions` replaces
  undeliverable `web_<UUID>` rows with real endpoint/key triples. There is no
  possible data conversion because the old values were never provider tokens.
- Registration, re-registration, account transfer, current-user-only removal,
  metadata-only listing, stale cleanup, and email fallback are directly tested.
- Server payloads contain only same-origin relative chat links; subscription
  endpoints are never returned by the listing API.

---

## 3. Completed Frontend Work

### 3.1 Auth flow

- Email-based Login/Register pages (send-otp → OTP → login/register); dev "OTP is …" banner removed; `sendOtp` response no longer carries the OTP.
- `AuthContext`: keeps the short-lived access token in memory; the refresh token
  is an HttpOnly cookie (never touched by JS). On reload, the cookie restores the
  session and rotates through `/auth/refresh-token`. `axios` uses
  `withCredentials: true`, coalesces concurrent refresh attempts, and does a
  single silent cookie-based refresh on 401.
- Profile page shows email (the account identifier).

### 3.2 Configurable server origin

- `web/src/config.ts` derives `API_BASE_URL`, `HUB_URL`, and `SERVER_URL` (media/avatars) from **`VITE_SERVER_URL`** (default `http://localhost:5071`). No hardcoded `localhost` remains in `api.ts`, `signalr.ts`, `Avatar.tsx`, `AvatarUpload.tsx`. Template: `web/.env.example`. `vite-env.d.ts` types the env var.

### 3.3 ChatContext decomposition (1094 → 216 lines)

`ChatContext` is now a thin provider that composes hooks/stores:
- `useAuth()` — auth state.
- `useUiStore` (Zustand) — error/toast state (`error`, `setError`, `clearError`).
- `useOfflineSync(isAuthenticated)` — online/offline listeners + 30s periodic offline-queue flush.
- `useChatActions({...})` — message-mutation actions (send/media/image/edit/delete/react/typing/markAsRead/create/search/reply/cancel/forward + setCurrentConversation + loaders). Returns the action set; the provider spreads it into the context value.
- `useSignalRChatEvents({...})` — all realtime SignalR event handlers (receive/sent/typing/status/read/edit/delete/reaction/conversation/group/channel-post/mention/viewers). Bound after the loaders it depends on.

### 3.4 ChatPage decomposition (2218 → 1291 lines)

All four large view blocks extracted into presentational components (state stays owned by ChatPage). See §6 for the full list. ChatPage now holds the page container: state declarations, effects/handlers, and composition of the extracted components. It still contains ~33 `apiService.` calls (group/channel management data flows) — see §12.

### 3.5 Auth interceptor recursion fix (PR #4)

Found by the PR #3 Playwright suite — the first real production bug the E2E harness surfaced.

- **Bug:** a failed login left the UI stuck on "Verifying…" and never showed the existing "Invalid OTP or user not found." error.
- **Root cause:** the axios response interceptor in `web/src/services/api.ts` performed a silent token refresh on **any** 401. A rejected login returns 401, which triggered `refreshToken()` on the **same** axios instance; that call hit `/auth/refresh-token`, which also returns 401 and re-entered the interceptor. Because each refresh call carried a fresh config with `_retry` unset, the `!_retry` guard never stopped it → unbounded recursion, so the login promise never settled.
- **Fix (least-risky, single condition):** an `isAuthEndpoint(url)` guard (`url.startsWith('/auth/')`) added to the refresh condition. 401s from auth endpoints (login/register/refresh-token/logout/send-otp) now reject straight to the caller instead of refreshing. This simultaneously (a) lets login/register errors surface and (b) makes `/auth/refresh-token` unable to recurse into itself. **Behavior for non-auth endpoints is unchanged** — an expired access token on a protected endpoint still triggers exactly one silent refresh + retry (session restoration preserved).
- **Verification:** the negative-login E2E tests now assert the visible "Invalid OTP or user not found." error **and** that no session is established; success/session/logout flows unchanged. 12/12 E2E green, stable across repeated parallel and single-worker runs.

### 3.6 Sticker-pack catalog

- `StickerPicker` now opens a real catalog from its management button and shows
  whether each pack is included, installed, or available to add.
- Adding an optional pack selects it immediately; removing one clears stale
  persisted selection and returns to a valid available pack.
- Query invalidation keeps the picker and catalog synchronized, while explicit
  loading, retry, empty, and accessible-label states cover the full lifecycle.
- Playwright exercises adding and removing the optional Hand Gestures pack
  against the real API and SQL Server.

### 3.7 Browser notification settings

- The Settings page now has a functional Web Push status and enable/disable
  control instead of listing notifications as a future placeholder.
- Permission is requested only from the explicit enable action. Existing
  approved subscriptions synchronize after login without prompting, key
  rotation replaces mismatched subscriptions, and logout unsubscribes before
  revoking authorization.
- `web/public/service-worker.js` renders closed-tab notifications and safely
  opens `/chat?conversationId=...`; ChatPage consumes and clears that deep link.

---

## 4. CI/CD Pipeline

Files: `.github/workflows/ci.yml` and `.gitlab-ci.yml`.

GitHub Actions triggers on pushes to `develop`, `feature/**`, and `fix/**`, and
on pull requests to `develop`/`main`. GitLab CI runs for branch and
merge-request pipelines. Both platforms enforce backend build/tests, frontend
lint/typecheck/build, and the full-stack Playwright suite against SQL Server,
MongoDB, and Redis.

- **Backend job** (`ubuntu-latest`): `actions/setup-dotnet@v4` installing **both `8.0.x` and `10.0.x`** (8.0 targeting pack for the API, 10.0 SDK/runtime for the net10 test project) → `dotnet restore` → `dotnet build --configuration Release --no-restore` → `dotnet test tests/MessagingApp.Tests/... --configuration Release --no-build`.
- **Frontend job** (`ubuntu-latest`, working-directory `web`): `actions/setup-node@v4` (node 20, npm cache) → `npm ci` → `npm run lint` → `npx tsc -b` → `npm run build` (real Vite production build).

There is also an **`e2e` job** ("E2E (Playwright)", PR #34, renamed in PR #7): SQL/Mongo/Redis service containers → build web → API (`dotnet run`, Development, loopback IP whitelisted) → `vite preview` on `:5173` → `npx playwright test`. Health-gated (no arbitrary sleeps); Playwright report + logs uploaded as artifacts on failure. Actions are on the Node 24 majors (`checkout@v7`, `setup-node@v6`, `setup-dotnet@v5`).

Notes:
- CI passes on **warnings** (eslint exits 0 on warnings); build/test failures are the gate. The project keeps lint at 0 warnings (intentional `exhaustive-deps` effects have explicit `eslint-disable-next-line`).
- The "Node.js 20 is deprecated" runner annotation was **cleared in PR #33** by bumping the action majors.
- On 2026-07-27, obsolete SignalR 1.1 was removed and the .NET 8/MongoDB
  dependencies were patched. `dotnet list MessagingApp.sln package --vulnerable
  --include-transitive` now reports no vulnerable packages.
- **Merge discipline:** every change goes through a PR; merge only after CI is green.

---

## 5. Test Strategy

Test project: `tests/MessagingApp.Tests` (**net10.0**, xUnit). **175 tests
total**, all green. (Browser E2E lives separately in `web/e2e` — see §5.4.)

### 5.1 Unit tests

- `OtpServiceTests` — generate/validate, wrong code, single-use, unknown identifier, case-insensitivity.
- `AuthServiceTests` — register/login via EF InMemory + a `FakeDistributedCache`; email normalization; duplicate/invalid-OTP/unknown-user paths.
- `AuthControllerTests` — **regression: send-otp never leaks the OTP**; email normalization; 502 on email-delivery failure; register sets the HttpOnly refresh cookie and omits the token from the body.
- `AuthValidatorTests` — FluentValidation rules for the auth DTOs.
- `BrevoEmailSenderTests` — Development dev-fallback returns true; Production fails without a key; both for OTP and notification emails.
- `GlobalExceptionHandlerTests` — 500 ProblemDetails + traceId; no message leak in Production; detail present in Development.
- `GroupPermissionsTests` (17) — role hierarchy, edit/add settings, banned/non-member cases.
- `MessagePreviewTests` (8) — media labels, file name, text fallback, 120-char truncation.
- `ConnectionRegistryTests` — set/overwrite/remove/presence.
- Media tests cover extension and signature validation, durable ownership,
  filesystem containment/ranges, S3 request behavior, deletion-outage safety,
  ClamAV protocol and fail-closed behavior, and legacy deletion/traversal
  boundaries.
- `MessageReferenceRulesTests` — scheduled-message visibility and same-conversation
  reply-reference rules.
- `StartupConfigurationValidatorTests` — exact-origin parsing, HTTPS Production
  requirements, VAPID integrity, and rejection of
  development/placeholder deployment values.
- Web Push tests cover endpoint/key validation, duplicate/account-transfer
  behavior, current-user isolation, online suppression, expired-subscription
  cleanup, email fallback, and authenticated HTTP subscription management.

### 5.2 Integration tests (`Integration/`)

- `ApiWebApplicationFactory` — boots the real API pipeline in-memory (`WebApplicationFactory<Program>`) under the `Testing` environment (skips DB migrate / Mongo index init / rate limiting). Overrides `MessagingDbContext` → EF InMemory, `IDistributedCache` → in-memory, `IEmailSender` → `FakeEmailSender` (captures OTPs).
- `AuthFlowIntegrationTests` — full auth flow over real HTTP (send-otp → register → call a JWT-protected endpoint → cookie-based refresh), 401 without token, 401 refresh without cookie, 400 ProblemDetails on invalid input, `/health` liveness.
- `CorsConfigurationIntegrationTests` — configured credentialed preflight and
  unknown-origin rejection through the real middleware pipeline.
- `WebPushFlowIntegrationTests` — authenticated configuration discovery,
  endpoint/key validation, idempotent registration, redacted listing,
  cross-user deletion isolation, and removal.

### 5.3 Manual smoke tests performed during development

- Backend E2E against the real docker-compose stack: migration applies; register/login; HttpOnly cookie login→refresh→logout; upload rejection + headers; `/health` + `/health/ready` (incl. Redis-down → 503); a real `@microsoft/signalr` client connect/disconnect (exercises the hub + `ConnectionRegistry`).
- Frontend **mount-render smoke**: build the web image, serve `dist` on port **5173** (a CORS-allowed origin) via `python3 -m http.server`, use the Claude Preview MCP to load the app and confirm the login page renders with `ChatProvider` + all hooks mounted and **zero console errors**. See §15 for why this only covers the unauthenticated/mount path.

### 5.4 Playwright E2E (implemented — auth, messaging, groups, channels, media, notifications, and stickers)

- **`web/e2e`** Playwright suite (`@playwright/test`, chromium). 20 tests:
  - **Authentication (12):** register (valid + invalid OTP), login (valid + invalid OTP + unknown user, asserting the inline error), session persistence across reload, HttpOnly refresh-cookie set/cleared, logout blocks protected routes, anonymous access-control redirects, plus a self-contained harness smoke test.
  - **Realtime messaging (1, PR #5):** two isolated browser contexts (two users), a 1:1 conversation seeded via the API, one user sends a text message and both sender and receiver display it live over SignalR.
  - **Group management (2, PR #6):** a group seeded via `POST /api/groups` (creator = Owner, listed members = Member). (a) The management modal renders members with their roles; (b) the Owner promotes a Member to Admin from the modal and the affected member's client observes the new role live (`GroupUpdated` fan-out → conversations reload → header role flips) with no action on their side.
  - **Scheduled channel posts (1):** an unpublished future post is absent from
    channel history, message search, and the conversation's last-message preview.
  - **Durable media (1):** an authenticated upload produces a stable asset URL;
    anonymous byte-range and HEAD delivery work; spoofed document content is
    rejected; owner deletion makes the asset inaccessible.
  - **Conversation archiving (1):** per-user archive followed by restoration on
    realtime activity.
  - **Browser notifications (1):** Settings reports server readiness and a
    notification-style conversation deep link selects the target then clears
    the query parameter.
  - **Sticker catalog (1):** an optional pack is added and removed through the
    real picker/API lifecycle.
  - Reusable helpers live in `web/e2e/support/chat.ts` (`createDirectConversation`, `createGroupViaApi`, `openConversationWith`, `openGroupManagement`, `memberCard`, `sendMessage`, `messageInThread`).
- Run by a CI `e2e` job (SQL/Mongo/Redis service containers + API in Development + `vite preview` + Playwright). See §14 for the full wiring and §16 for the invariants that keep it deterministic.
- **Not yet covered:** negative group/channel authorization paths (see §13).
  Expired-OTP is intentionally not E2E-tested (5-min TTL; covered by backend
  unit/integration tests).

---

## 6. Extracted Components / Hooks / Services

### 6.1 Frontend components (`web/src/components`, 36 files)

Extracted during modernization (presentational; state owned by parent unless noted):
- `TypingIndicator`, `ScrollToBottomButton`, `NoConversationSelected`, `PinnedMessagesBanner`, `Toast`
- `ForwardMessageModal`, `CreateChannelModal`, `ExploreChannelsModal`, `CreateGroupModal`, `ReadReceiptsModal`, `GroupManagementModal`
- `ConversationSidebar` (left sidebar: header, user info, search, conversation/search-result list)
- `MessageComposer` (reply/edit indicators, voice/media/gif/sticker buttons, textarea + mention suggestions, send)
- `MessageList` (date separators, message bubbles with media/reactions/status/read-receipts, swipeable reply/delete, typing indicator)
- `NotificationSettings` (Web Push readiness plus explicit enable/disable
  lifecycle)

Pre-existing components (kept): `Avatar`, `AvatarUpload`, `DateSeparator`, `ErrorBoundary`, `ErrorToast`, `GifPicker` (TanStack Query), `ImageViewer`, `LazyEmojiPicker`, `LoadingSkeleton`, `MediaMessageBubble`, `MediaPicker`, `MessageContextMenu`, `MessageSearch`, `PrivacySettings`, `ReactionPicker`, `StickerPicker` (TanStack Query + Zustand), `SwipeableConversation`, `SwipeableMessage`, `VideoPlayer`, `VoicePlayer`, `VoiceRecorder`.

All exported via `web/src/components/index.ts` (barrel).

### 6.2 Frontend hooks (`web/src/hooks`)

- `useSignalRChatEvents.ts` — realtime SignalR event binding (extracted from ChatContext).
- `useChatActions.ts` — message-mutation actions (extracted from ChatContext).
- `useOfflineSync.ts` — offline-queue sync effect.

### 6.3 Frontend stores (`web/src/stores`, Zustand)

- `uiStore.ts` — global error/toast (`error`, `setError`, `clearError`).
- `stickerUiStore.ts` — persisted `lastPackId` for the sticker picker.

### 6.4 Backend services extracted

- `Services/ConnectionRegistry.cs` (`IConnectionRegistry`) — presence/connection registry.
- `Services/GroupPermissions.cs` — pure group role rules.
- `Services/MessagePreview.cs` — pure preview-text builder.
- `Services/EmailSender.cs` (`IEmailSender` / `BrevoEmailSender`) + `Services/BrevoSettings.cs`.
- `Middleware/GlobalExceptionHandler.cs`, `HealthChecks/*`, `Validators/AuthRequestValidators.cs`.

---

## 7. TanStack Query & Zustand Migration Status

**Adopted incrementally; the realtime chat core is intentionally NOT on TanStack Query yet.**

- `QueryClientProvider` is installed at the app root (`web/src/App.tsx`) with defaults: `staleTime: 60_000`, `retry: 1`, `refetchOnWindowFocus: false`.
- **On TanStack Query:** `StickerPicker` (pack catalog/membership mutations +
  stickers) and `GifPicker` (trending + debounced search). These are
  self-contained.
- **On Zustand:** app-level error/toast (`uiStore`), sticker last-pack UI (`stickerUiStore`).
- **NOT migrated (still Context/SignalR-driven):** conversations, messages, typing, and all realtime chat server-state. These flow through `ChatContext` + `useSignalRChatEvents` + `useChatActions` with optimistic updates and the IndexedDB offline queue. Migrating them to TanStack Query (with SignalR pushing into the query cache) is future work and is **higher risk** — do it in small slices with runtime E2E in place.

---

## 8. Current Project Metrics

| Metric | Value |
| --- | --- |
| Backend build | Release, **0 warnings, 0 errors** |
| Backend tests | **175 passed / 0 failed** (unit + integration) |
| Playwright E2E | **20 passed / 0 failed** (chromium; CI `e2e` job) |
| Frontend lint | eslint **0 problems** |
| Frontend typecheck | `tsc -b` **0 errors** |
| Frontend build | Vite production build passes (~1889 modules) |
| `web/src/contexts/ChatContext.tsx` | **216 lines** (was 1094) |
| `web/src/pages/ChatPage.tsx` | **1291 lines** (was 2218; ~33 `apiService.` calls remain) |
| Frontend components | 36 |
| Frontend hooks | 3 |
| Zustand stores | 2 |
| Backend `MessageService.cs` | ~903 lines (still large — see §12) |
| Backend `GroupService.cs` | ~879 lines |
| Backend `ChatHub.cs` | ~891 lines |
| Total PRs merged | 34 (auth→modernization 29, docs #30, E2E #31–#34) |

---

## 9. Repository Conventions

- **Branching:** feature branches off `develop` (`feature/descriptive-name`); PR into `develop`; `main` is release-only. Never commit directly to `develop` for feature work.
- **Commits:** Conventional Commits (`feat:`, `fix:`, `refactor:`, `chore:`, `docs:`, `test:`). **NO Claude attribution** and author must be the owner (see §16).
- **PRs:** one focused, single-responsibility change per PR; merge only after CI is green. Body describes the change + verification.
- **Frontend component extraction pattern (proven, use this):** to extract a large JSX block, move it **verbatim** into a new component whose props are **named identically** to the original in-scope identifiers (zero substitution inside the moved JSX). Import shared services/utils/icons into the new component. Run `tsc` and let it report missing names / type mismatches; add those as props. Use `React.ComponentProps<typeof X>['onY']` to derive tricky callback types exactly. This preserves behavior and lets the compiler verify wiring.
- **Secrets:** never commit real secrets. Dev defaults live in `appsettings.json`; real values go in `appsettings.Development.json` (gitignored) or env vars (`JwtSettings__Secret`, `BrevoSettings__ApiKey`, `ConnectionStrings__*`).
- **No emoji in backend code/comments/strings** per `.github/copilot-instructions.md` (frontend uses some emoji in UI strings/log lines — pre-existing).

---

## 10. Important Build / Test Commands

Local toolchain quirks (this machine):
- **node/npm** are not on the default non-interactive PATH: `export PATH="$HOME/.nvm/versions/node/v24.18.0/bin:$PATH"`.
- **Docker is podman**: `systemctl --user start podman.socket` then `export DOCKER_HOST="unix:///run/user/1000/podman/podman.sock"`. For `docker build`, podman needs unqualified-registry resolution — set `CONTAINERS_REGISTRIES_CONF` to a file containing `unqualified-search-registries = ["docker.io"]`.
- **npm install** may warn that esbuild's postinstall is blocked by the sandbox; `npm run lint` and `tsc -b` work, but the local `vite build`/`vite dev` need esbuild — use the **Docker web build** to produce `dist` when a real build is needed.
- **dotnet-ef** not preinstalled: `dotnet tool install --global dotnet-ef` (then on `~/.dotnet/tools`).

Commands:
```bash
# Backend
dotnet build MessagingApp.sln --configuration Release
dotnet test MessagingApp.sln                       # 175 tests
dotnet run --project src/MessagingApp.Api/MessagingApp.Api.csproj --launch-profile http   # http://localhost:5071

# Frontend (after PATH export)
cd web && npm ci
npm run lint
npx tsc -b
npm run build            # needs esbuild; use Docker if blocked locally

# Infra
docker compose up -d     # SQL Server, MongoDB, Redis, and MinIO
docker compose --profile media-security up -d clamav  # optional scanner on 3310

# EF migrations
cd src/MessagingApp.Api && dotnet ef migrations add <Name>

# Web production image (verifies the real Vite build)
docker build -f web/Dockerfile -t messaging-web --build-arg VITE_SERVER_URL=http://localhost:5071 web

# API image (build from repo root)
docker build -f src/MessagingApp.Api/Dockerfile -t messaging-api .
```

Frontend mount-render smoke (unauthenticated path): build the web image, `docker cp` its `/usr/share/nginx/html` to a temp dir, serve on **port 5173** (`python3 -m http.server 5173 --directory <dir>`; 5173 is a CORS-allowed origin), then use the Claude Preview MCP (`preview_start` via `.claude/launch.json`, `preview_snapshot`, `preview_console_logs`). Remove the temp `.claude/launch.json` afterward.

---

## 11. Current Branch / Develop Status

- GitHub remains the source review repository and GitLab is the CI/CD
  counterpart. `main` and `develop` have matching hashes on both remotes.
- Open review stack: PR #39 (GitLab/security baseline), PR #40 (message/media
  authorization boundaries), PR #41 (Production configuration), PR #42
  (durable media), followed by the malware-scanning branch documented here.
- Merge and retarget that stack in order; do not merge independent versions on
  GitHub and GitLab.
- `main` remains the release branch and is not promoted automatically from
  `develop`.

---

## 12. Remaining Technical Debt

1. **ChatPage still ~1291 lines** with ~33 `apiService.` calls — the group/channel **management data flows** (member load/pagination, roles, ban/mute, invite links, settings, pinned messages, mentions, channel explore/subscribe) and the page's effects/handlers remain inline. Candidates: extract a `useGroupManagement` hook and/or move those data reads to TanStack Query. Do it in small slices.
2. **Backend god-services remain large:** `MessageService` (~903), `GroupService` (~879), `ChatHub` (~891). Only pure helpers have been extracted so far. Further decomposition should be **test-first** (these have limited direct unit coverage; integration tests cover auth, not messaging/groups deeply).
3. **Realtime chat state is not on TanStack Query** (see §7) — still Context + manual optimistic updates + IndexedDB offline queue.
4. **Legacy media is not retroactively scanned.** New uploads fail closed
   through ClamAV before persistence, but existing filename-owned `/media/...`
   files still need a migration/rescan or expiry policy. High-risk documents
   may also warrant content disarm beyond antivirus scanning.
5. **Native mobile push is not implemented.** The web application now uses
   standards-based Web Push; future native iOS/Android clients would still need
   APNs/FCM device registration and delivery.
6. **`ffprobe`** is an optional runtime dependency for media duration (degrades to 0 if absent) — not bundled in the API image.
7. **No structured correlation IDs across services** beyond Serilog request logging.
8. **Frontend dependency audit:** the production-facing Axios, Vite, PostCSS,
   Rollup, and older React Router advisories were patched on 2026-07-27. npm
   still reports build-tool-only ESLint transitives and a React Router RSC
   advisory; the application is an SPA and does not enable RSC, but these should
   be rechecked when upstream patches are released.

---

## 13. Remaining Roadmap

E2E roadmap (current focus, same PR discipline):
- **PR #4 — Authentication robustness & interceptor fix** ✅ *(done)* — fixed the axios refresh recursion found by the auth E2E suite; negative-login tests now assert the visible error. See §3.5.
- **PR #5 — Messaging / Realtime E2E** ✅ *(done)* — two-context send/receive of a text message over SignalR, with an API-seeded 1:1 conversation. Reusable chat helpers added (`web/e2e/support/chat.ts`).
- **PR #6 — Group management E2E** ✅ *(done)* — seeded group via API (`createGroupViaApi`), management modal renders members/roles, Owner promotes a Member to Admin, and the affected client observes the role change live via `GroupUpdated`. Lessons: (a) role words collide with counter text ("2 members · …") — always scope role assertions to the member card; (b) `NotifyGroupAsync` fans out per-member connections, so the affected client updates even without joining the SignalR conversation group; (c) the header-subtitle click is the stable way to open the modal (unique text, sidebar rows never render it).
- **PR #7 — Full E2E hardening & CI promotion** ✅ *(done)* — infrastructure audit: renamed the CI job to **"E2E (Playwright)"** (its final, promotable name), replaced the one styling-coupled locator with `data-testid="group-member-card"` (the app's only test id — added solely because no user-facing handle exists for the member-card container), deduplicated the sidebar-reveal logic into `revealSidebar`. Audit verdict: everything else already production-quality; no further changes made deliberately. **Required-check promotion:** the `e2e` job is ready (10+ consecutive green CI runs, 0 flakes across 90+ local executions); protect `develop` with required checks `Backend (build + test)`, `Frontend (lint + typecheck + build)`, `E2E (Playwright)`.

**E2E architecture (final, as of PR #7):** specs by domain (`web/e2e/{auth,messaging,groups}`) + shared helpers (`support/auth.ts`, `support/chat.ts`); deterministic API seeding (users via `/api/auth` + the env-guarded `last-otp` endpoint, conversations/groups via REST); two isolated browser contexts with receiver-first sequencing for realtime; user-facing locators everywhere except two stable contracts (`[id^="message-"]` — a functional app contract used by jump-to-message, and the single `group-member-card` test id); web-first assertions only, no fixed sleeps; chromium with `--host-resolver-rules=MAP localhost 127.0.0.1`. Key lessons: rejected-credential 401s must not enter refresh flows (§3.5); scope text assertions to owning containers; sequence realtime receivers before senders; keep orchestration outside Playwright (CI job / local scripts) so the config stays environment-agnostic.

Parallel/after E2E (unchanged from before):
- Extract remaining ChatPage management logic into `useGroupManagement` / smaller hooks; consider TanStack Query for read-heavy group/channel data — now safe behind the E2E net.
- Continue backend decomposition of `MessageService`/`GroupService`/`ChatHub`, **test-first**.
- Migrate conversations/messages server-state to TanStack Query with SignalR pushing into the query cache (small slices, behind the E2E net).
- Native mobile APNs/FCM when native clients exist; bundle/verify `ffprobe`;
  Clean Architecture/CQRS alignment; Sentry/App Insights + deploy manifests.

---

## 14. Playwright Implementation Plan (auth done; messaging/groups pending)

> **Status:** the authentication slice is **implemented and merged** (PRs #31–#34 + #4). The plan below is retained as the reference for the remaining slices (§13 PRs #5–#7). Two findings from the real implementation update the original assumptions:
> - **§15's "browser cannot reach the API" was specific to the Claude Preview MCP browser.** Playwright's own chromium reaches the API once `localhost` is pinned to IPv4 via `--host-resolver-rules=MAP localhost 127.0.0.1` (published ports are IPv4-only); the `Origin` header stays `localhost`, so CORS and the same-site refresh cookie work.
> - **Rate limiting** is neutralized for E2E by whitelisting the loopback IP via the `IpRateLimiting__IpWhitelist__*` env vars **at run time only** — the committed production limits are unchanged.
>
> As built: OTP retrieval uses the env-guarded `GET /api/testing/last-otp` (option (b) below); services are orchestrated by the CI job (not Playwright's `webServer`); the web is served with `vite preview` on the CORS-allowed `:5173`; the API runs in Development.

Goal: a reliable authenticated browser E2E suite that can verify send/receive, cookie auth, and the ChatPage flows the sandbox cannot currently runtime-test.

Prerequisites / environment:
- An environment where the **browser can reach the API** (the current sandbox's preview browser cannot — see §15). Locally this means serving the web app on an origin listed in `Deployment:CorsAllowedOrigins` (the defaults are `http://localhost:5173` and `:3000`) and running the API on `:5071` with the full docker-compose stack up.
- The API's default Development CORS policy allows `http://localhost:3000` and
  `http://localhost:5173` with credentials. Production must supply its HTTPS
  origins explicitly.

Suggested setup:
1. Add a `web/e2e` Playwright project (`@playwright/test`), `playwright.config.ts` with `baseURL` = the served web origin and `webServer` entries (or external services) that start: docker-compose infra → API (`dotnet run`, Development so the OTP dev-fallback logs the code) → web (`vite preview` or the nginx image).
2. **OTP retrieval in tests:** in Development the OTP is logged (`[DEV ONLY] … OTP for {email} is …`). Options: (a) parse the API log, or (b) add a **Testing/Development-only** endpoint or test hook that returns the last OTP for an email (guard it strictly by environment), or (c) use the `FakeEmailSender` capture via a test-only server build. Prefer (b) or (c) for determinism; never expose it in Production.
3. Happy-path specs: register → land on chat; login → chat; send a text message and see it appear; open a picker; open the group Management modal on a seeded group; logout clears the cookie. Add read-receipt / reaction / edit / delete as coverage grows.
4. **CI job:** a separate `e2e` job that spins up the full stack (GitHub Actions service containers for SQL/Mongo/Redis, or Testcontainers) + API + web, then runs Playwright. Keep it robust (health-gated waits) or mark it non-blocking initially to avoid flaky red CI — but the goal is a green gate.
5. Once E2E exists, resume the higher-risk frontend work (management-logic extraction, realtime TanStack migration) behind it.

Do not add a flaky full-stack browser job that leaves CI red; that is worse than no E2E. Introduce it deliberately.

---

## 15. Known Limitations

- **Sandbox browser cannot reach the host API.** The Claude Preview MCP browser loads the served SPA but its `fetch`/XHR to `http://localhost:5071` does not complete (observed: no request leaves the browser). Therefore only the **unauthenticated mount/render path** can be smoke-tested here; authenticated ChatPage flows (actually sending/receiving, opening the management modal on a real group) cannot. This is an **environment** limitation, not a code one — Playwright would hit the same wall in this exact sandbox and needs a networked env (§14).
- **IPv6 gotcha:** `curl localhost:PORT` may resolve to `::1` and fail against podman-published ports; use `127.0.0.1`.
- **Local `vite build`/`dev`** need esbuild's native binary, whose postinstall the sandbox blocks; use the Docker web build for a real production build. `lint` + `tsc -b` work locally.
- **git author** may be recorded as `viettel <viettel@linux.net>` by the sandbox; always pass `--author="tduo1404pty1802 <135544218+tduo1404pty1802@users.noreply.github.com>"` (see §16).
- **Notification credentials:** OTP and fallback email require a configured,
  verified Brevo sender. Closed-tab browser delivery additionally requires the
  VAPID settings documented in `../guides/WEB_PUSH_CONFIGURATION.md`; Development
  reports Web Push as unavailable when they are omitted, while Production
  refuses to start.

---

## 16. Decisions That MUST NOT Be Reverted

1. **No Claude attribution on commits.** Commits must be authored by the owner (`tduo1404pty1802 <135544218+tduo1404pty1802@users.noreply.github.com>`) with **no `Co-Authored-By: Claude` trailer**. The sandbox mis-sets the author to `viettel`, so **always** pass `--author="tduo1404pty1802 <135544218+tduo1404pty1802@users.noreply.github.com>"`. This overrides any default "add Claude co-author" behavior. (Owner's explicit, repeated instruction; personal project.)
2. **Email OTP via Brevo — NOT SMS.** Authentication is email-based; do not reintroduce SMS/phone OTP. Email is the account identifier.
3. **OTP is never returned or logged** (except the Development-only, no-key fallback log). Do not add the OTP back to any response.
4. **Secrets stay out of source control.** The committed
   `BrevoSettings:ApiKey`, `JwtSettings:Secret`, and `WebPush:PrivateKey`
   placeholders must remain empty/dev-only. Real keys go in gitignored
   `appsettings.Development.json` or environment variables. Production
   configuration guards must stay.
5. **Refresh token is an HttpOnly cookie**, not in the response body / localStorage. Keep `withCredentials` on the axios client and the cookie read on refresh/logout.
6. **Test project targets net10.0 with `Microsoft.AspNetCore.Mvc.Testing` 10.x**, and **CI installs both .NET 8 and 10.** Do not downgrade — it fixes the TestHost/System.Text.Json `UnflushedBytes` incompatibility under the net10 runtime.
7. **`Program.cs` `Testing`-environment guards** (skip DB migrate / Mongo index init / IP rate limiting) and `public partial class Program {}` must stay — the integration tests depend on them.
8. **Behavior-preserving verbatim extraction pattern** (§9) is the required approach for large decomposition; do not do speculative "large-scale rewrites."
9. **CI must stay green before merge**; every change is a focused PR into `develop`.
10. **`PROJECT_ASSESSMENT.md`** (the original impartial assessment + P0/P1/P2 roadmap) is a historical record — keep it; this status doc supersedes it for current state.

### Action item carried over (owner)
- **Rotate the Brevo API key** that was briefly committed to `appsettings.json` earlier and scrubbed from `develop` via squash. It must be considered compromised until rotated.

---

## 17. Key Files Index (fast navigation)

- Composition root / pipeline: `src/MessagingApp.Api/Program.cs`
- Auth: `Controllers/AuthController.cs`, `Services/AuthService.cs`, `Services/OtpService.cs`, `Services/EmailSender.cs`, `Services/JwtService.cs`, `Validators/AuthRequestValidators.cs`
- Realtime: `Hubs/ChatHub.cs`, `Services/ConnectionRegistry.cs`
- Data: `Data/MessagingDbContext.cs`, `Data/MongoDbContext.cs`, `Migrations/`
- Config templates: `src/MessagingApp.Api/appsettings.json`, `appsettings.Example.json`, root `.env.example`
- Web Push: `Configuration/WebPushSettings.cs`,
  `Services/WebPushSubscriptionService.cs`,
  `Services/PushNotificationService.cs`, `web/public/service-worker.js`,
  `web/src/services/browserNotifications.ts`,
  `../guides/WEB_PUSH_CONFIGURATION.md`
- Frontend config: `web/src/config.ts`, `web/.env.example`, `web/src/vite-env.d.ts`
- Frontend state: `web/src/contexts/ChatContext.tsx`, `web/src/hooks/*`, `web/src/stores/*`
- Frontend entry: `web/src/App.tsx` (QueryClientProvider + providers + routes)
- CI: `.github/workflows/ci.yml`
- Assessment/roadmap history: `PROJECT_ASSESSMENT.md`
