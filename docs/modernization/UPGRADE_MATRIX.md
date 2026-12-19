# Upgrade and Compatibility Matrix

> Researched 2026-11-30. Sources are official vendor pages or the GitHub Advisory Database,
> read on that date. Re-verify before executing any upgrade; versions move monthly.

## 1. Platform decision: .NET 10 LTS vs .NET 11 STS

| Criterion | .NET 8 (current) | .NET 10 LTS | .NET 11 STS |
| --- | --- | --- | --- |
| Released | 2023-11-14 | 2025-11-11 | 2026-11-10 |
| Latest patch | 8.0.34 (final) | 10.0.15 | 11.0.0 |
| End of support | 2026-11-10 (passed) | 2028-11-14 | 2028-11-14 |
| Support runway from today | 0 | ~24 months | ~24 months |
| Maturity | n/a | 15 servicing releases | GA three weeks ago, no servicing yet |
| EF Core line | 8.0.x | 10.0.x (net10.0 only) | 11.0.x (net11.0 only) |
| Already used in repo | API, images, GitHub E2E | Test project, GitLab backend, local SDK | None |
| Ecosystem readiness | n/a | Broad (Swashbuckle 10/11, Serilog 10, AWS SDK, Mongo driver, WebPush declare or resolve) | Most packages resolve; fewer released against it |
| Next forced upgrade | now | .NET 12 LTS (expected Nov 2027) before 2028-11-14 | Same deadline as .NET 10, so no runway advantage |

**Recommendation: .NET 10 LTS.** .NET 11 STS ends on the same date as .NET 10, so it buys no
extra support time while adding churn and less field exposure. The tests already run on
.NET 10, which lowers migration risk. Re-evaluate .NET 12 LTS when it ships. Recorded in
[ADR-0002](../adr/0002-target-dotnet-10-lts.md).

## 2. Compatibility matrix (target: .NET 10 LTS)

| Component | Current | Target | Compatible with .NET 10 | Migration risk | Notes |
| --- | --- | --- | --- | --- | --- |
| ASP.NET Core (controllers, JWT bearer, CORS, health checks) | 8.0.29 | 10.0.15+ | Yes | Low-Medium | Re-run the full suite; the ASP.NET Core 10 breaking-change page could not be fetched today, so review it before the change (see notes) |
| SignalR server | 8.0.29 | 10.0.15+ | Yes | Low | 10.0.15 fixes CVE-2026-114147; hub protocol unchanged |
| SignalR Redis backplane | 8.0.29 | 10.0.15+ | Yes | Low | Same package line as the framework |
| SignalR JS client | 9.0.6 | 9.0.19 now; 10.x with server | Yes | Low | JSON hub protocol is cross-version compatible; upgrade client after the server |
| EF Core SQL Server | 8.0.29 | 10.0.15 | Yes (net10.0 only) | Medium | No high-impact SQL Server breaking changes; parameterized-collection translation and SQL text changes need query tests. Generate a no-op migration to confirm the model snapshot is stable |
| EF Core tools / Design | 8.0.29 | 10.0.15 | Yes | Low | |
| Microsoft.Data.SqlClient (transitive) | via EF 8 | via EF 10 | Yes | Low | EF 10 adds an Application Name to connection strings when absent |
| SQL Server | 2022 | 2022 | Yes | None | Supported to 2033 |
| MongoDB.Driver | 3.10.0 | 3.14.x | Yes (netstandard2.1) | Low | Minor update; keep GUID serializer registration |
| MongoDB server | 7.0 | 8.0 (plan) | Driver 3.x supports both | Medium | 7.0 EOL 2027-08-31; separate, data-bearing upgrade with backup |
| StackExchange.Redis / caching | via 8.0.29 | via 10.0.x | Yes | Low | |
| Redis server | 7.2 | to be decided | | Unknown | Lifecycle not verified; also check licensing (Redis vs. Valkey) before choosing |
| Serilog.AspNetCore | 8.0.3 | 10.x | Yes | Low | Package major follows .NET |
| Swashbuckle.AspNetCore | 6.9.0 | 10.x or 11.x | 11.x targets net10/net11 only | Low | Dev-only; or switch to built-in `Microsoft.AspNetCore.OpenApi` + a UI. Decide in the migration task |
| FluentValidation.AspNetCore | 11.3.1 | removed (T2.3, 2026-12-19) | Works but deprecated | Low | Keep `FluentValidation` core; call validators explicitly or via filter |
| AspNetCoreRateLimit | 5.0.0 | replace | Resolves, unmaintained | Medium | Built-in `Microsoft.AspNetCore.RateLimiting` plus Redis-backed counters for auth (F-03) |
| SixLabors.ImageSharp | 3.1.12 | 3.2.1 | Yes | Low | Fixes all six advisories; 4.x not needed. Confirm license terms |
| AWSSDK.S3 | 4.0.101.4 | 4.1.x | Yes (net8.0 build) | Low | |
| WebPush | 1.0.13 | 1.0.13 | Declares net10.0 | Low | |
| xunit / runner | 2.9.2 / 2.8.2 | kept (T2.4, 2026-12-19); v3 later | Yes | Medium for v3 | Defer v3 to its own task; see the T2.4 note below |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.10 | 10.0.16 (T2.4, 2026-12-19) | Yes | Low | Same patch as the API Microsoft.* packages |
| Microsoft.NET.Test.Sdk | 17.11.1 | 17.14.2 (T2.4, 2026-12-19) | Yes | Low | Latest 17.x; 18.x is a major, not needed (see the T2.4 note) |
| EF InMemory (tests) | 8.0.29 | 10.0.16 (T2.2) | Yes | Low | Add a SQL Server container path for relational behavior |
| Docker images | sdk/aspnet 8.0 | sdk/aspnet 10.0 | | Low | .NET 8+ images ship a non-root `app` user but run as root unless the Dockerfile sets `USER $APP_UID`; set it explicitly and test write paths |
| Node | 20 / 24 | 24 LTS (pin) | n/a | Low | Node 20 EOL; 24 LTS to 2028-04-30 |
| React | 19.2.0 | 19.3.x | n/a | Low | Minor |
| React Router | 7.18.1 | 7.18.7 | n/a | Low | Patch |
| Vite / plugin-react | 7.3.6 / 5.1.1 | 7.3.8 now; 8.x later | n/a | Low / Medium | Vite 8 major later, separate task |
| TypeScript | 5.9.3 | 5.9.x | n/a | n/a | 7.x is a major (native compiler); defer |
| Tailwind | 3.4.18 | 3.4.19 | n/a | High for v4 | v4 changes configuration model; not justified now |
| axios | 1.18.1 | 1.21.x | n/a | Low | |
| nginx | 1.27-alpine | 1.30-alpine (stable) | n/a | Low | Add security headers in the same change only if tested |
| Playwright | 1.61.1 | 1.65.x | n/a | Low | Update GitLab image tag in lockstep |

Notes:
- The ASP.NET Core 10 breaking-changes page returned 404 to the research fetch on 2026-11-30, and
  the 9-to-10 migration page lists only TFM/package/global.json steps plus Blazor items. The
  migration task must read the current breaking-change index (including the 8-to-9 changes,
  because the project skips .NET 9) before editing code.
- Upgrading through .NET 9 is not useful: .NET 9 also left support on 2026-11-10.
- T2.4 (2026-12-19, versions read from api.nuget.org that day): Mvc.Testing 10.0.16 and Test SDK
  17.14.2; xunit 2.9.2 and xunit.runner.visualstudio 2.8.2 kept (2.9.3 and runner 3.x/4.x bring
  nothing the suite needs). The `VSTEST_ARTIFACTS_DIRECTORY ... outdated Microsoft.NET.Test.Sdk`
  notice is not caused by the package: `dotnet test` (SDK 10.0.4xx) sets that variable from a
  private folder under `~/.local/share`, which the Claude Code sandbox cannot write. Test SDK
  17.11.1, 17.14.2 and 18.13.0 all print it in the sandbox, and 17.11.1 and 17.14.2 run without it
  when `VSTEST_ARTIFACTS_BASE_DIRECTORY` points at a writable folder (runbook row). Test SDK 18.x
  built and passed (242/12) but is a major with no need here, so it waits for the xunit v3 task.
- xunit v3 evaluation (written in T2.4, not executed): `xunit` 2.9.2 is marked legacy in favor of
  `xunit.v3` (F-19). Moving means swapping `xunit` for `xunit.v3` (3.x), the runner for
  `xunit.runner.visualstudio` 3.x or later, making the test project an executable
  (`OutputType Exe`, which v3 sets), and fixing source breaks: `IAsyncLifetime` returns
  `ValueTask`, `Xunit.Abstractions` is gone (`ITestOutputHelper` moves to `Xunit`), and
  `Skip`/fixture APIs changed slightly. The 12 skipped characterization tests and the
  WebApplicationFactory fixtures are the parts to check. Optional later step: Microsoft Testing
  Platform runner instead of VSTest. Do it as its own task (one concern per PR), after G2, with
  the 242 passed / 12 skipped count as the acceptance bar.

## 3. Advisories open against the current tree

| Advisory | Package | Severity | Fixed in | Reachable here | Source |
| --- | --- | --- | --- | --- | --- |
| GHSA-v76p-62qx-wwq2 (CVE-2026-106118) | SixLabors.ImageSharp 3.1.12 | High | 3.2.0 / 4.1.1 | Yes, image upload (F-01) | github.com/advisories |
| GHSA-j3p4-wp97-rph4 (CVE-2026-106113) | ImageSharp | High | 3.2.0 / 4.1.2 | Unlikely (HistogramEqualization not used) | github.com/advisories |
| GHSA-j9gm-c75j-xc9q (CVE-2026-106110) | ImageSharp | High | 3.2.0 / 4.1.2 | Unlikely (TIFF encoder not used; output is JPEG) | github.com/advisories |
| GHSA-jjfr-hcj7-qf5w (CVE-2026-106115) | ImageSharp | High | 3.2.0 / 4.1.2 | Unlikely (TIFF re-encode not used) | github.com/advisories |
| GHSA-gwg2-r3hj-4w44 (CVE-2026-106114) | ImageSharp | Moderate | 3.2.0 / 4.1.2 | Possible (ICC parsing; metadata skipped, needs testing) | github.com/advisories |
| GHSA-wmxv-xphr-5c9g (CVE-2026-106116) | ImageSharp | Moderate | 3.2.0 / 4.1.2 | Yes (BigTIFF decode DoS) | github.com/advisories |
| GHSA-wr8v-9x5q-ggcm (CVE-2026-114147) | ASP.NET Core runtime, SignalR.StackExchangeRedis <= 8.0.33 | High | 8.0.34 / 10.0.15 / 11.0.0 | Yes when Redis backplane enabled | github.com/advisories |
| GHSA-qhrr-8q5h-9q3h (CVE-2026-92707) | MessagePack < 2.5.303 (transitive) | Moderate | 2.5.303 | Not obviously (JSON hub protocol in use); verify | github.com/advisories |
| GHSA-qwww-vcr4-c8h2 | react-router 7.12.0 to < 7.18.2 | High | 7.18.2 | No (RSC mode only) | github.com/advisories |
| axios (12 advisories, e.g. GHSA-vh66-26gq-q6x8) | axios 1.18.1 | High | 1.21.x per npm audit | Mostly Node adapter; browser exposure low | npm audit |
| follow-redirects (3) | follow-redirects 1.16.x | High | per npm audit | No (Node only, not bundled for browser) | npm audit |
| vite, source-map-js, nanoid, postcss-selector-parser, others | dev tree | High/Moderate | per npm audit | Dev server / build only | npm audit |

## 4. Sources (read 2026-11-30)

- .NET support policy: https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core
- .NET releases and support: https://learn.microsoft.com/en-us/dotnet/core/releases-and-support
- ASP.NET Core 9 to 10 migration: https://learn.microsoft.com/en-us/aspnet/core/migration/90-to-100
- EF Core 10 breaking changes: https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/breaking-changes
- GitHub advisories: https://github.com/advisories/GHSA-v76p-62qx-wwq2 (and the other IDs above)
- NuGet package pages: MongoDB.Driver, AspNetCoreRateLimit, FluentValidation.AspNetCore,
  Swashbuckle.AspNetCore, WebPush, Microsoft.EntityFrameworkCore.SqlServer, AWSSDK.S3,
  Serilog.AspNetCore, SixLabors.ImageSharp (https://www.nuget.org/packages/<name>)
- Node.js releases/EOL: https://nodejs.org/en/about/previous-releases, https://nodejs.org/en/about/eol,
  https://github.com/nodejs/release
- MongoDB lifecycle: https://www.mongodb.com/legal/support-policy/lifecycles
- SQL Server 2022 lifecycle: https://learn.microsoft.com/en-us/lifecycle/products/sql-server-2022
- nginx downloads: https://nginx.org/en/download.html
- Redis releases page (lifecycle for 7.2 not determinable): https://redis.io/about/releases/
- npm registry data via `npm outdated` / `npm audit` on 2026-11-30
