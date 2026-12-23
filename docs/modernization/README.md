# Modernization Assessment (2026-11-30)

> Baseline: `develop@8c6fe40`. Status: **Phase 0 complete; Gate G0 approved by the owner 2026-11-30 (ADR-0001..0005, D-06).**
> **Phase 1 complete; Gate G1 approved 2026-12-03 under the owner's pre-approval D-24 (D-27). Next: Phase 2, T2.1.**
> Phase 1 history: T1.1 (patch-level dependency update) merged 2026-12-01 as PR 49, with the
> ImageSharp bump split to T1.7 (D-20, E-01); T1.2 (image decoder restriction) merged 2026-12-01
> as PR 51. Later tasks: `docs/history/progress-archive.json`.

## 1. Summary

Social Development is a working, feature-rich messaging application: email-OTP auth, 1:1 and
group chat over SignalR, channels with scheduled posts, media with malware scanning, reactions,
forwarding, receipts, offline queue and Web Push. It builds cleanly, and 175/175 backend tests
pass. The 2026-08-15 review (`docs/PROJECT_REVIEW.md`) is still largely accurate: no product
code has changed since then.

What changed is the environment around the code:

1. **.NET 8 left support on 2026-11-10.** The API, its container image and GitHub E2E still use
   it, while the tests run on .NET 10. (F-02)
2. **New High advisories** now affect pinned packages: ImageSharp 3.1.12 (reachable from any
   authenticated image upload because decoding sniffs content and accepts TIFF), the ASP.NET
   Core SignalR Redis backplane (CVE-2026-114147), and the npm production tree. (F-01, F-12)
3. Node 20 (GitHub CI, web image) reached end of life on 2026-04-30. (F-18)

The revalidation also found defects the earlier review missed. The most important are:
removed or banned members keep receiving group broadcasts while connected (F-05); avatar
and message image uploads both reach the vulnerable decoder (F-01); OTP has no
per-email attempt limit (F-03); SignalR hub calls are unthrottled and skip validation
(F-13, fixed in T3.6 part (b));
three forward paths behaved differently (F-14, fixed in T3.10); and concurrent reactions were lost (F-15, fixed in T3.10).

Recommendation: **targeted fixes now, then a staged refactor. No rewrite.** The defects are
local and testable; the stores, framework and structure do not block the product.

## 2. System map

```text
Browser SPA (React 19, Vite 7, TS 5.9)
  |-- REST /api/* (JWT bearer in memory; refresh = HttpOnly cookie) --> ASP.NET Core 8 API (single deployable)
  |-- SignalR /hubs/chat (JWT in query) -------------------------------> ChatHub (14 methods, 27 events)
  |-- Service worker <-- Web Push (VAPID)                                  |
                                                                           |-- SQL Server 2022 (EF Core 8, 11 migrations): users, memberships, tokens, media ownership, push subscriptions
                                                                           |-- MongoDB 7 (driver 3.10): message documents
                                                                           |-- Redis 7.2 (optional): OTP cache, SignalR backplane
                                                                           |-- Filesystem / S3: media objects; ClamAV scan; ImageSharp thumbnails
                                                                           |-- Brevo (email OTP + fallback), Giphy, browser push services
CI: GitHub Actions + GitLab CI (build, tests, lint, typecheck, Playwright E2E); no deploy pipeline
```

Details: [FEATURE_MAP_AND_CONTRACTS.md](FEATURE_MAP_AND_CONTRACTS.md), [INVENTORY.md](INVENTORY.md),
`docs/ARCHITECTURE.md`.

## 3. Documentation versus code

Main gaps (full table in FEATURE_MAP section 5): README claimed ".NET SDK 8 or newer" (the test
project needs SDK 10); "scalable realtime delivery" overstates process-local presence;
the hub contract list was incomplete; `web/README.md` was the Vite template; the Phase 3
requirement for channel-post push was not met for subscribers (F-17, fixed in T3.10); the Copilot instructions
prescribe Clean Architecture/CQRS that the code does not use (accepted in ADR-0001). The
README, web README and older review docs were updated with corrections or "superseded by" notes.

## 4. Baseline (2026-11-30)

| Check | Result |
| --- | --- |
| Backend build | Pass (0 errors, 7 NuGet audit warnings) |
| Backend tests | Pass 175/175 (on .NET 10 runtime) |
| NuGet vulnerable | 3 packages: 5 High, 3 Moderate advisories |
| `dotnet format` | Fail, 36 diagnostics |
| Frontend lint / typecheck / build | Pass |
| npm audit (prod / all) | 4 High / 10 High + 10 Moderate |
| Playwright | 20 tests listed; session 2: **20/20 pass** with Podman services and the API image on .NET 8.0.34 |
| Containers, secret scan, SAST | Session 2: gitleaks finds a Brevo key in a public GitHub PR ref (F-29); trivy images 3 Critical / 74 High (web, EOL Alpine) and 1 Critical / 38 High (API) (F-31); semgrep 9 config findings, no code findings |

Details and environment limits: [BASELINE_2026-11-30.md](BASELINE_2026-11-30.md).

## 5. Top findings

| ID | Sev | Finding |
| --- | --- | --- |
| F-01 | High | ImageSharp advisories reachable through image upload (TIFF disguised as image) |
| F-02 | High | .NET 8 unsupported; runtime CVE; test/Production runtime mismatch |
| F-03 | High | OTP brute force bounded only by spoofable, per-instance IP limits |
| F-04 | High | Clients can forge system messages, mentions, media URLs; suppress push |
| F-05 | High | Removed/banned members keep receiving group broadcasts (fixed: T3.3) |
| F-06 | High | Read-receipt privacy bypass; global group read status (fixed: T3.4) |
| F-07 | High | Messages can be lost or duplicated around disconnects (fixed: T3.5) |
| F-08 | High | One connection per user, process-local presence |
| F-09 | High | Email enumeration via 2-character user search; phone/email exposed (fixed: T3.8) |
| F-10 | High | Raw refresh tokens; concurrent rotation succeeds twice (fixed: T3.7) |
| F-11 | High | No forwarded-header handling for cookies behind TLS (fixed: T3.9) |
| F-34 | High | Members waiting for approval can already read the group (session 15; fixed: PENDING-MEMBER-ACCESS) |
| F-35 | High | Banned channel subscribers can still read the channel (session 16; fixed: CHANNEL-BAN-SUBSCRIPTION) |
| F-29 | High | Brevo API key still downloadable from a public GitHub pull-request ref (session 2) |
| F-31 | High | Web image on end-of-support Alpine with Critical/High OS advisories (session 2) |

All 35 findings (F-29..F-33 added in session 2, F-34 in session 15, F-35 in session 20) with evidence, impact and fixes: [AUDIT_FINDINGS.md](AUDIT_FINDINGS.md).

## 6. Upgrade matrix (short form)

| Component | Now | Target | Risk |
| --- | --- | --- | --- |
| .NET / ASP.NET Core / SignalR | 8.0.29 | **10.0.x LTS** (not 11 STS: same 2028-11-14 end date) | Low-Medium |
| EF Core SQL Server | 8.0.29 | 10.0.x | Medium (verify empty model diff) |
| MongoDB driver / server | 3.10 / 7.0 | 3.14 / 8.0 later | Low / Medium |
| ImageSharp | 3.1.12 | 3.2.1 | Low |
| AspNetCoreRateLimit, FluentValidation.AspNetCore | 5.0.0, 11.3.1 | replace | Medium / Low |
| Node | 20 / 24 | 24 LTS pinned | Low |
| React / Router / axios | 19.2 / 7.18.1 / 1.18.1 | 19.3 / 7.18.7 / 1.21.x | Low |

Full matrix with sources: [UPGRADE_MATRIX.md](UPGRADE_MATRIX.md).

## 7. Retain / refactor / replace

Retain: data stores, auth design, media pipeline, notifications, SPA shell. Refactor: ChatHub,
MessageService, group/channel side effects, ChatPage, validation, CI. Replace (small, bounded):
connection registry, rate limiting package, offline send queue. Rewrite of the system: rejected.
See [STRATEGY_AND_TARGET_ARCHITECTURE.md](STRATEGY_AND_TARGET_ARCHITECTURE.md) and
[ADR-0001](../adr/0001-incremental-modernization-not-rewrite.md).

## 8. Target architecture

ASP.NET Core 10 modular monolith (Identity, Messaging, Groups & Channels, Media, Notifications)
with a thin hub adapter, typed send acknowledgements, idempotent sends, user/group routing with
Redis presence, an outbox for side effects, and a release-time migration job. Diagram in
STRATEGY section 3; decisions in [ADR-0002..0005](../adr/README.md).

## 9. Roadmap and gates

| Phase | Content | Exit gate |
| --- | --- | --- |
| P0 | This assessment | G0: owner approval |
| P1 | Security patches, decoder restriction, characterization tests, CI report gates, loopback ports | G1: zero High prod advisories, all gates green |
| P2 | .NET 10 LTS migration | G2: green on .NET 10, smoke + rollback rehearsal |
| P3 | Trust boundary, routing/presence, receipts, ack/idempotency, OTP/rate limits, tokens, PII, proxy | G3 (= plan Gate A) |
| P4 | Provider-real tests, frontend tests, batching, modules, outbox, staging, observability, data lifecycle, Mongo 8 | Gates B and C |

Tasks, dependencies and rollback per task: [ROADMAP.md](ROADMAP.md). Plans:
[UPGRADE_AND_ROLLBACK_PLAN.md](UPGRADE_AND_ROLLBACK_PLAN.md),
[TEST_STRATEGY_AND_QUALITY_GATES.md](TEST_STRATEGY_AND_QUALITY_GATES.md).
Phase 2 input (T2.1): [NET10_BREAKING_CHANGES.md](NET10_BREAKING_CHANGES.md), the .NET 9/10 and
EF Core 9/10 breaking changes that apply and the required T2.2 edits.

## 10. Risks

Open risks and proposed decisions: [RISK_DECISION_LOG.md](RISK_DECISION_LOG.md). Highest:
unsupported runtime (K-01), image-upload exploit (K-02), OTP brute force (K-03), removed-member
reads (K-04), unconfirmed rotation of a historically committed Brevo key (K-07).

## 11. First safe task

**T1.1: patch-level dependency security update on the current .NET 8 line.** ImageSharp 3.2.1,
Microsoft packages 8.0.34, MessagePack fix if needed, axios 1.21.x, react-router 7.18.7. No
majors, no framework change, revert-only rollback. Spec in ROADMAP "First safe task". It reduces
exposure while the .NET 10 migration (Phase 2) is prepared; it does not replace that migration.

## 12. Governance files

- `progress.json` (repo root): phase, open tasks and backlog, evidence of the last two sessions, blockers,
  decisions, open risks, next task.
- `docs/history/`: closed records moved out of it unchanged (`evidence/session-<n>.json`,
  `progress-archive.json`) and the session log (`SESSION_LOG.md`).
- `AGENTS.md` (and `CLAUDE.md`, which imports it): agent rules and handoff procedure.
- Runbooks: [local verification](../runbooks/LOCAL_VERIFICATION.md),
  [dependency patching](../runbooks/DEPENDENCY_SECURITY_PATCHING.md),
  [release and rollback (draft)](../runbooks/RELEASE_AND_ROLLBACK.md).

Branching: this work sits on `docs/modernization-assessment` (from `develop`), following the
existing Git flow. No change to the branching or release model is proposed beyond adopting the
`release/*` and tagging steps already written in `.github/copilot-instructions.md`, which the
history shows are not yet used (no tags exist).
