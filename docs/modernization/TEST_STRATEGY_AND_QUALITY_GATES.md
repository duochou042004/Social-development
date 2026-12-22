# Test Strategy and Quality Gates

> Created 2026-11-30. Complements `docs/DEVELOPMENT_PLAN.md` M1/M2 and ADR-0005.

## 1. Current coverage (facts)

| Layer | Tooling | Count | Gaps |
| --- | --- | --- | --- |
| Backend unit | xUnit, Moq, FakeDistributedCache | 108 `[Fact]`/`[Theory]` methods in 23 top-level files | No `MessageService`, `ChatHub`, `GroupService`, `ChannelService`, `UserService` test files |
| Backend integration | WebApplicationFactory, `Testing` environment, EF InMemory, fake storage/email | 17 methods in 10 files under `Integration/` (175 executed cases in total including theory rows) | No SQL Server, Mongo, Redis, S3, ClamAV; no SignalR hub tests; no migration test |
| Frontend unit/component | Node test runner (`npm test`, since T3.5) | 16 tests / 2 files | Auth refresh, realtime reducers, receipts untested below E2E; no component tests |
| E2E | Playwright (Chromium), full stack in CI | 23 tests / 13 files | Mostly happy paths; reconnect and lost acknowledgement covered since T3.5; no negative authz, multi-device, privacy |
| Static | ESLint, `tsc -b` strict, C# nullable | | No .NET analyzers configured beyond defaults; format not gated |
| Security | none in CI | | No audit, secret scan, SAST, container scan, SBOM |

## 2. Target test pyramid

1. **Characterization tests first** (T1.3): pin current behavior of risky code before changing it.
   Known defects are written as tests marked `Skip = "F-xx"` so fixing a finding means removing
   the skip.
2. **Unit tests at module seams**: send command validation, receipt policy, membership policy,
   forward command, reaction atomicity (with a Mongo container), token rotation.
3. **Hub tests**: in-process `TestServer` + `HubConnection` client(s); two connections per user;
   removal while connected; ack/idempotency fault injection (drop ack, retry).
4. **Provider-real integration** (M1): Testcontainers or CI services for SQL Server, MongoDB,
   Redis, MinIO; migrations applied from zero; Mongo index assertions; Redis rate-limit and
   presence behavior across two app instances.
5. **Frontend unit/component** (M2): Vitest + React Testing Library + MSW + fake-indexeddb for
   `authToken`/interceptors, offline queue state machine, SignalR event reducers.
6. **E2E**: keep the 20 flows; add negative authorization, privacy-off receipts, two-tab
   delivery, reconnect with queued messages, removed-member stops receiving.
7. **Non-functional**: k6 or similar load test for send/fan-out and channel posts (Phase 4);
   axe accessibility checks in Playwright for main pages (F-24).

## 3. Quality gates

| Gate | Check | Mode now | Blocking from |
| --- | --- | --- | --- |
| Build | `dotnet build -c Release`, `npm run build` | Blocking | now |
| Tests | xUnit suite, Playwright E2E | Blocking | now |
| Lint/types | `npm run lint`, `npx tsc -b` | Blocking | now |
| Format | `dotnet format --verify-no-changes` | Report | after a mechanical format PR |
| Dependencies | `dotnet list package --vulnerable --include-transitive`, `npm audit --omit=dev` | Report | G1 (no High/Critical in prod trees without an expiring exception) |
| Secrets | gitleaks or equivalent on diff and history | Report | G1 |
| SAST | CodeQL or equivalent for C# and TypeScript | Report | G3 |
| Containers | image scan + SBOM | Report | G2 |
| Coverage | Coverlet (backend), Vitest (frontend) | Report | ratchet from G3 (must not decrease) |
| Toolchain | SDK from `global.json`, Node from `.nvmrc` in both CIs | n/a | T1.4 |

## 4. Independent QA step

Every task PR is verified by someone (or an agent session) other than the author:
re-run [runbooks/LOCAL_VERIFICATION.md](../runbooks/LOCAL_VERIFICATION.md), read the diff
against the task scope, confirm the acceptance criteria and that no unrelated change slipped
in, and record the result in `progress.json` `evidence`.
