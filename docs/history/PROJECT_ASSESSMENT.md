# Project Assessment and Development Roadmap

- Repository: `tduo1404pty1802/Social-development`
- Branch reviewed: `develop`
- Date: 2026-07-03
- Reviewer: Independent code review (full-repository pass)

This document is an impartial, evidence-based assessment of the current state of the
Social Development messaging platform and a prioritized list of the work required before
the codebase can be considered production-ready and promoted from `develop` to `main`.

---

## 1. Executive Summary

The project is a feature-rich, real-time messaging platform (ASP.NET Core 8 + SignalR
backend, React 19 + TypeScript frontend, SQL Server + MongoDB + Redis). The implemented
feature surface is broad and largely functional: 1-to-1 chat, media messaging, groups
with roles/invites/moderation, channels, reactions, read receipts, offline queueing, and
a Redis SignalR backplane.

Verification performed during this review:

| Check | Result |
| --- | --- |
| `dotnet build MessagingApp.sln` | Pass, 0 warnings, 0 errors |
| `npm run lint` (web) | Pass, no findings |
| `npx tsc -b` (web type-check) | Pass, no type errors |
| `vite build` (web bundle) | Not run to completion (esbuild native postinstall blocked in review sandbox) |
| Automated tests | None exist |

**Overall judgment:** Solid, working MVP/feature-complete prototype with clean builds.
It is **not yet ready for `main`** primarily because of (a) authentication security
defects, (b) hardcoded secrets, (c) a non-scalable OTP store that contradicts the stated
horizontal-scaling design, (d) complete absence of automated tests, and (e) missing
deployment/CI infrastructure. These are all addressable; none require an architectural
rewrite.

---

## 2. What the Project Does Well

- **Broad, coherent feature set** delivered across three phases (auth, media/interactions,
  groups/channels) that matches the README and phase docs.
- **Clean compilation.** Backend builds with zero warnings; frontend passes ESLint and
  strict TypeScript type-checking. This reflects real discipline.
- **Reasonable layering.** Controllers delegate to service interfaces
  (`IAuthService`, `IMessageService`, `IGroupService`, etc.), which keeps HTTP concerns
  separate from business logic even though the solution is a single project.
- **Authorization is applied consistently.** Every controller except `AuthController`
  carries `[Authorize]`, the SignalR `ChatHub` is `[Authorize]`, and membership checks
  exist in the message/group/channel services (not just at the controller boundary).
- **Data layer is thoughtfully indexed.** `MongoDbContext.CreateIndexesAsync` defines
  compound indexes for conversation/time, group/time, pins, mentions, type, and a text
  index for search. EF Core migrations are applied automatically at startup with
  retry-on-failure configured.
- **Realtime scale intent.** SignalR is wired to a Redis backplane so multiple API
  instances can fan out events.
- **Rate limiting** is configured per-endpoint (stricter on OTP/login/register).
- **Local infra is turnkey** via `docker-compose.yml` (SQL Server, MongoDB, Redis) with
  health checks, and the README documents setup and smoke tests clearly.

---

## 3. Critical Issues (Must Fix Before `main`)

### 3.1 OTP is returned to the client and logged in plaintext — authentication bypass
- `AuthController.SendOtp` returns the OTP in the HTTP response body
  (`return Ok(new { message = ..., otp = otp })`, `AuthController.cs:38`, commented
  "Remove otp in production").
- `OtpService.GenerateOtpAsync` logs the OTP at `Information` level
  (`OtpService.cs:30`).
- The frontend `sendOtp` even types the response as `{ message, otp }` and consumes it.

**Impact:** Anyone who can call `send-otp` can immediately read the code and register or
log in as any account. This is a complete authentication bypass. **Blocker.**

**Fix:** Never return or log the OTP. Deliver it only through a real out-of-band channel.
Remove the `otp` field from the response DTO and the frontend type.

**Delivery channel decision (Email OTP via Brevo).** SMS providers have no viable free
tier for this personal project, so the P0 fix also migrates authentication from phone-SMS
OTP to **email OTP delivered through the Brevo transactional email API**
(https://www.brevo.com/). Concretely this P0 will:
- Add an `Email` field as the authentication identifier for send-otp / register / login
  (kept alongside the existing profile data; changes done via EF migration without
  dropping existing tables).
- Introduce an email delivery service that calls Brevo's transactional email API. The
  Brevo API key is supplied by the project owner and read from configuration/environment
  only (never hardcoded or committed) — a placeholder goes in `appsettings.json` plus an
  example config file.
- Keep the OTP itself entirely server-side (delivered by email, never returned or logged).

### 3.2 Hardcoded secrets committed to the repository
- `appsettings.json` contains the JWT signing secret, SQL Server `sa` password, and
  MongoDB credentials in plaintext; the same passwords appear in `docker-compose.yml`.
- The JWT secret (`"YourSuperSecretKeyForJwtTokenGeneration123456789"`) is weak and public.

**Impact:** Any token can be forged by anyone with repo access. **Blocker for production.**

**Fix:** Move all secrets to environment variables / .NET user-secrets / a secret manager.
Commit an `appsettings.Example.json` and a `.env.example` (currently neither exists;
`appsettings.Development.json` is gitignored but no template is provided). Rotate the JWT
secret and DB credentials.

### 3.3 OTP store is in-memory and not horizontally scalable
- `OtpService` keeps OTPs in a plain `Dictionary<string,...>` and is registered as a
  `Singleton` (`Program.cs:96`).

**Impact:** (1) Not thread-safe — concurrent access to `Dictionary` can throw or corrupt
state under load. (2) OTPs are lost on restart. (3) With more than one API instance
behind the Redis backplane, an OTP generated on instance A cannot be validated on
instance B, so login/registration fails intermittently. This directly contradicts the
README's horizontal-scaling claim.

**Fix:** Back the OTP store with Redis / `IDistributedCache` (with TTL), or at minimum use
`ConcurrentDictionary` if single-instance is an accepted constraint.

### 3.4 Token storage and refresh-token transport are XSS-exposed
- The frontend stores `accessToken` and `refreshToken` in `localStorage`
  (`api.ts:78,93,97-98`).
- The backend returns the refresh token in the JSON body rather than an `HttpOnly`,
  `Secure`, `SameSite` cookie.

**Impact:** Any XSS in the SPA can exfiltrate long-lived refresh tokens. This contradicts
the project's own `.github/copilot-instructions.md`, which mandates
"JWT + HttpOnly Refresh Token".

**Fix:** Issue the refresh token as an `HttpOnly` cookie and rotate on use; keep only the
short-lived access token in memory (not `localStorage`).

### 3.5 Unrestricted file upload + permissive static serving
- `MediaService.UploadFileAsync` accepts **any** extension (only size is checked), and
  content type is never validated against actual file bytes (`MediaService.cs:251-288`).
- Static files are served with `Access-Control-Allow-Origin: *` and no
  `Content-Disposition`/`X-Content-Type-Options` hardening (`Program.cs:155-163`).

**Impact:** A crafted SVG/HTML upload served inline from the API origin can enable stored
XSS; arbitrary file types can be hosted. Moderate-to-high risk.

**Fix:** Whitelist document extensions, validate magic bytes, force
`Content-Disposition: attachment` for non-media, add `X-Content-Type-Options: nosniff`,
and consider serving user media from a separate origin/CDN.

---

## 4. Testing (Largest Structural Gap)

- **There are zero automated tests** anywhere in the repository — no xUnit backend tests,
  no integration tests (no Testcontainers), no frontend unit/component tests. The only
  verification is the manual smoke-test checklist in the README.
- The project's own `copilot-instructions.md` explicitly requires
  "xUnit + Moq + Testcontainers for integration tests".

**Why this matters:** With ~8k lines of backend and ~9k lines of frontend and complex
realtime/permission logic, the absence of a regression net makes promotion to `main`
risky and every change expensive to verify.

**Recommended minimum before `main`:**
- xUnit test project for services (`AuthService`, `MessageService`, `GroupService`,
  permission/membership logic) with Moq.
- A handful of integration tests using Testcontainers for SQL Server + MongoDB covering
  the auth flow and message send/read receipts.
- Frontend: Vitest + React Testing Library for the auth flow and `ChatContext` reducers,
  plus a SignalR service mock.

---

## 5. Architecture and Standards Alignment

The code works, but it diverges from the standards the repo sets for itself in
`.github/copilot-instructions.md`. These are not blockers but should be tracked
deliberately (adopt the standard, or amend the standard to match reality).

### Backend
- **No Clean Architecture / CQRS / MediatR.** The solution is a single flat project with a
  Controller-Service-Data layering. This is pragmatic and fine for the current size, but
  it contradicts the mandated "Clean Architecture (Domain, Application, Infrastructure,
  Presentation)".
- **No global exception handling / ProblemDetails (RFC 7807).** Each controller wraps
  logic in `try/catch` and returns ad-hoc `{ message }` objects with inconsistent shapes.
  Add a global exception middleware and a uniform error contract.
- **No FluentValidation.** Validation relies on `ModelState`/DataAnnotations only.
- **No structured logging (Serilog).** Default logging; no correlation IDs, no request
  logging. Recommended before production for observability.
- **God-class services.** `MessageService` (915 lines), `GroupService` (902 lines) and
  `ChatHub` (895 lines) are large and would benefit from decomposition.

### Frontend
- **State management deviates from the standard.** The app uses React Context + manual
  `useState`, not the mandated TanStack Query (server cache) + Zustand (client state).
- **God components.** `ChatPage.tsx` is **2,218 lines with 77 hook calls**, and
  `ChatContext.tsx` is 1,094 lines. These are the top maintainability risks in the
  frontend and should be split into feature modules/hooks.
- **Hardcoded API base URL.** `const API_BASE_URL = 'http://localhost:5071/api'`
  (`api.ts:26`) and the SignalR URL are hardcoded — the app cannot be deployed without a
  code change. Move to Vite env variables (`import.meta.env`).

---

## 6. Deployment and Operations Readiness

- **No application Dockerfiles.** `docker-compose.yml` only provisions the three
  databases; there is no multi-stage Dockerfile for the API and no container/build image
  for the web app. The "docker & deployment ready" claim is not yet met.
- **No CI/CD.** `.github/` contains only `copilot-instructions.md`; there are no GitHub
  Actions workflows enforcing build, lint, type-check, or tests on PRs to `develop`.
- **Stub integrations.** SMS sending is mocked (`OtpService.SendOtpAsync`) and push
  notifications use `ConsolePushNotificationService` (`Program.cs:105`). The SMS OTP path
  is being replaced by email OTP via Brevo (see 3.1); push notifications must still be
  replaced (FCM/APNs/Web Push) before real use.
- **No health checks / readiness endpoints** and no metrics/tracing for production
  monitoring (the instructions mention Sentry/Application Insights).
- **HTTPS mismatch.** `UseHttpsRedirection()` is enabled while media URLs and the compose
  stack are HTTP-only; align these for a real environment behind TLS termination.
- **No LICENSE file** (the README itself flags this).

---

## 7. Minor Issues and Housekeeping

- Dead code: `MediaService.GenerateFakeWaveform` is unused (`MediaService.cs:322`).
- CORS origins are hardcoded to `localhost:3000/5173`; parameterize per environment.
- `docs/` mixes deliverable docs with Vietnamese process notes
  (`quatrinhtruocdo*.md`, `others/log.md`); consider separating internal notes from
  project documentation.
- Optional runtime dependency on `ffprobe` for media duration (degrades gracefully to 0 if
  absent) — document it or bundle it in the API image.

---

## 8. Prioritized Action Plan

### P0 — Security blockers (before any shared/staging deployment)
1. Remove OTP from API responses and logs, and migrate auth from phone-SMS OTP to
   **email OTP delivered via the Brevo transactional email API** (3.1). This is the
   first P0 item being implemented; SMS is deferred until there is budget for a paid
   provider.
2. Move all secrets out of source control; rotate them; add example config files (3.2).
3. Replace the in-memory OTP store with Redis/`IDistributedCache` (3.3).
4. Move refresh tokens to `HttpOnly` cookies; stop storing tokens in `localStorage` (3.4).
5. Restrict file uploads (extension whitelist + magic-byte check) and harden static
   file serving headers (3.5).

### P1 — Required for a credible `main` promotion
6. Establish an automated test baseline: xUnit + Moq services, Testcontainers integration
   tests for auth/messaging, and frontend Vitest coverage of auth + chat state (Section 4).
7. Add a global exception middleware with ProblemDetails and a consistent error contract
   (Section 5).
8. Add multi-stage Dockerfiles for API and web, plus a GitHub Actions CI pipeline that
   runs build + lint + type-check + tests on PRs to `develop` (Section 6).
9. Parameterize frontend API/SignalR URLs via Vite env variables (Section 5).

### P2 — Quality, scalability, and maintainability
10. Introduce structured logging (Serilog) with correlation IDs and add health-check
    endpoints (Section 6).
11. Replace SMS and push-notification stubs with real providers (Section 6).
12. Decompose the god components/services: `ChatPage.tsx`, `ChatContext.tsx`,
    `MessageService`, `GroupService`, `ChatHub` (Section 5).
13. Add FluentValidation; consider migrating frontend server state to TanStack Query
    (Section 5).
14. Add a LICENSE file and clean up the `docs/` structure (Section 7).

### P3 — Optional / nice to have
15. Evaluate adopting Clean Architecture/CQRS if the team intends to keep the stated
    standard; otherwise amend `copilot-instructions.md` to reflect the actual layered
    approach so the standard and the code agree.

---

## 9. Conclusion

`develop` holds a working, feature-complete messaging platform with clean builds and a
sensible structure — a strong base. The gap to `main` is not about missing features; it is
about **security hardening (P0), an automated test safety net (P1), and deployment/CI
plumbing (P1)**. Completing the P0 and P1 items above is the recommended definition of
done for promoting this project to `main`.
