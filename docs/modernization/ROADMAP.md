# Modernization Roadmap and Gated Tasks

> Created 2026-11-30. Ordering supersedes the "Do first" list in `docs/DEVELOPMENT_PLAN.md`
> only by inserting Phase 1 (dependency security) and Phase 2 (.NET 10) ahead of it; the
> S/M/L items in that plan remain the detailed specifications and are referenced by ID.
> Task status is tracked in `/progress.json`.

## Working rules for every task

1. Branch from `develop` using the existing convention (`fix/*`, `feature/*`, `chore/*`,
   `docs/*`); Conventional Commits; PR into `develop`.
2. Loop: plan (scope, files, tests, rollback) -> implement -> independent QA (a reviewer or a
   separate agent session that did not write the change re-runs the gates and reviews the diff)
   -> record evidence in `progress.json` and the PR.
3. One concern per PR. No dependency major bump, schema change and behavior change in the same PR.
4. A task may start only when its entry gate is met and the owner has approved its phase.

## Phase 0 - Assessment and governance (this change)

| ID | Task | Status |
| --- | --- | --- |
| T0.1 | Baseline, audit, upgrade matrix, strategy, ADRs, runbooks, progress tracking | Done; approved at G0 2026-11-30 |

**Gate G0 (exit)**: owner reviews `docs/modernization/README.md`, accepts or amends
ADR-0001..0005, and approves Phase 1. No product code changes before G0.
Status: **approved by the owner 2026-11-30 (session 3)**: ADR-0001..0005 and D-06 accepted
unchanged; Phase 1 may start with T1.1.

## Phase 0b - Harness, environment and handover setup (owner request, 2026-11-30)

Backlog H-1..H-4 in [SESSION_LOG.md](../history/SESSION_LOG.md): record Podman and scanners and run the
previously skipped checks; design a harness-to-harness quality framework; build a handover
skill; configure Claude Code settings. Documentation and read-only checks only, plus agent
configuration; no product code.

## Phase 1 - Security patch and safety net (about 1-2 weeks)

| ID | Task | Findings | Effort | Depends on | Rollback |
| --- | --- | --- | --- | --- | --- |
| T1.1 | **Patch-level dependency security update on the current .NET 8 line** (see "First safe task") | F-01 (part), F-02 (CVE only), F-12 | S | G0 | Revert PR |
| T1.2 | Restrict ImageSharp decoders to allowed formats and verify detected format matches extension; TIFF-as-PNG regression test | F-01 | S | T1.1 | Revert PR |
| T1.3 | Characterization tests (test-only) for `MessageService`, `ChatHub` send/read/forward, `GroupService` remove/ban, using fakes; known defects captured as skipped tests with finding IDs | F-21 | M | G0 | Delete tests |
| T1.4 | CI gates in report mode; pin toolchains (`global.json` SDK 10.0.1xx, `.nvmrc` 24, `engines`); GitHub Node 20 -> 24 | F-18, F-25, ADR-0005 | S | G0 | Revert PR |
| T1.5 | Bind Compose ports to `127.0.0.1` | F-22 | S | G0 | Revert PR |
| T1.6 | Owner confirms Brevo key rotation status (historical exposure) | F-29, K-07 | S | none | n/a |
| T1.7 | ImageSharp advisories (E-01, D-20): obtain a Six Labors license key and wire it into local, CI and image builds, or replace the library; then ImageSharp 3.2.x | F-01, K-02 | S-M | T1.2, owner | Revert PR |

**Gate G1**: build, 175+ tests, lint, type-check, web build green; zero High/Critical advisories
in production dependency trees (NuGet and npm) or documented exceptions; full E2E green in CI;
evidence recorded.

## Phase 2 - Platform upgrade to .NET 10 LTS (about 1-2 weeks)

| ID | Task | Findings | Effort | Depends on | Rollback |
| --- | --- | --- | --- | --- | --- |
| T2.1 | Read .NET 9 and 10 breaking-change lists (ASP.NET Core, EF Core, runtime); spike build on a branch; list required code edits | F-02 | S | G1 | Discard branch |
| T2.2 | Retarget API to `net10.0`, packages to 10.0.x, remove `RollForward`, EF Core 10 (verify `dotnet ef migrations add Noop` produces an empty migration, then discard it), Serilog 10, Swashbuckle decision, Dockerfiles `sdk/aspnet:10.0` with `USER $APP_UID`, both CIs on SDK 10 only | F-02, F-18 | M | T2.1 | Revert PR; redeploy previous image; no schema change in this release |
| T2.3 | Replace `FluentValidation.AspNetCore` auto-validation with explicit validation (same rules, same 400 shape) | F-19 | S | T2.2 | Revert PR |
| T2.4 | Align test packages (Mvc.Testing, EF InMemory 10.0.x, Test SDK); evaluate xunit v3 separately | F-19 | S | T2.2 | Revert PR |

**Gate G2**: G1 checks on .NET 10; E2E green; container builds and starts; Compose-based smoke
(register 3 users, 1:1 chat, group, channel, media upload) passes; rollback rehearsed by
redeploying the previous image against the same databases.

## Phase 3 - Security and correctness hardening (about 3-5 weeks)

Specifications: `docs/DEVELOPMENT_PLAN.md` S1-S8 plus the new findings.

| ID | Task | Findings | Spec | Depends on |
| --- | --- | --- | --- | --- |
| T3.1 | Message command boundary (no trusted fields from clients; owned media; member-only mentions) | F-04 | S1 | G2, T1.3 |
| T3.2 | User/group routing and distributed presence | F-08 | S4, ADR-0004 | G2 |
| T3.2b | Redis presence set with heartbeat TTL and stale cleanup; two-node test with Redis in CI (split from T3.2, 2026-12-19) | F-08 | S4, ADR-0004 | T3.2 |
| T3.3 | Remove connections from SignalR groups on membership loss | F-05 | new | T3.2b |
| T3.4 | Read receipts and per-user unread | F-06 | S2 | T1.3 |
| T3.5 | Acknowledged idempotent send + client queue/reconnect rewrite | F-07 | S3, ADR-0003 | T3.1 |
| T3.6 | OTP attempt budget, Redis-backed limits, trusted proxy IP, hub rate-limit filter, replace AspNetCoreRateLimit, decide `verify-otp` | F-03, F-13, F-19, F-26 | S6 | G2 |
| T3.7 | Refresh-token hashing, conditional rotation, families, cleanup | F-10 | S7 | G2 |
| T3.8 | Public/private user DTOs; exact-match search | F-09 | S5 | G2 |
| T3.9 | Forwarded headers, HSTS, cookie policy behind TLS | F-11 | S8 | G2 |
| T3.10 | Single forward command; atomic reactions; channel subscriber push (after product confirmation) | F-14, F-15, F-17 | new | T3.1 |

**Gate G3** (= DEVELOPMENT_PLAN Gate A): all T3 tasks merged with negative tests; no known
unaccepted High finding; E2E green.

## Phase 4 - Staged refactor and operability (about 1-3 months, interleaved)

DEVELOPMENT_PLAN M1 (provider-real tests), M2 (frontend unit tests), M3 (batching/pagination,
F-16), M4 (decomposition into modules per STRATEGY), M5 (outbox), M6 (staging + migration job,
F-20), M7 (observability), M8 (data lifecycle, F-28), M9 (error contracts), M10 (containers and
headers). Also: MongoDB 7.0 -> 8.0 (EOL 2027-08-31) as its own data-bearing task with backup and
restore drill; Redis lifecycle/licensing decision; Vite 8, ESLint 10, TypeScript 7, Tailwind 4,
lucide 1.x evaluated one at a time; accessibility audit with axe/Lighthouse (F-24).

**Gates G4/G5** = DEVELOPMENT_PLAN Gate B (staging) and Gate C (production).

## First safe task (recommended after G0)

**T1.1 Patch-level dependency security update on the current .NET 8 line.**

- Why first: closes the only advisories with a confirmed reachable path (ImageSharp via upload)
  and the High SignalR/runtime CVE, with no framework or major-version change.
- Scope (and nothing else):
  - `SixLabors.ImageSharp` 3.1.12 -> 3.2.1.
  - All `Microsoft.*` 8.0.29 packages -> 8.0.34 (final .NET 8 patch); Docker `aspnet:8.0` /
    `sdk:8.0` tags pick up 8.0.34 on rebuild (verify the runtime version in the image).
  - `MessagePack` transitive -> 2.5.303 only if 8.0.34 does not already resolve it (check
    `dotnet list package --include-transitive` first; add a direct pin only if needed).
  - npm: `axios` -> 1.21.x, `react-router-dom` -> 7.18.7 within existing ranges; `npm audit fix`
    without `--force` for the dev tree; review the lockfile diff.
- Out of scope: .NET 10, any major bump, code changes beyond compile fixes, formatter run.
- Acceptance: build, 175 tests, lint, type-check, web build green; `dotnet list package
  --vulnerable` shows no ImageSharp/SignalR advisories; `npm audit --omit=dev` shows no High;
  E2E green in CI; lockfile diff reviewed by a second person or agent.
- Rollback: revert the PR; no data or schema impact.
- Scope change 2026-12-01 (D-20): ImageSharp 3.2.x fails Release builds without a Six Labors
  license key, so T1.1 keeps 3.1.12 under exception E-01 (expiry 2027-03-01) and the ImageSharp
  bump moves to T1.7. The ImageSharp part of the acceptance moves with it.
- Note: even after T1.1, .NET 8 remains unsupported. T1.1 reduces exposure while Phase 2 is done;
  it does not replace it.
