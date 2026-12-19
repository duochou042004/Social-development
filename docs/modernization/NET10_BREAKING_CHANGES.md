# .NET 9 and .NET 10 breaking changes: applicability and required edits (T2.1)

> Written 2026-12-19 (session 9) as the output of roadmap task T2.1 and the input of T2.2.
> Scope: the API (`src/MessagingApp.Api`), its test project, its Dockerfile and both CIs.
> The spike branch `chore/t2-1-net10-spike` (commit `e9ad6a2`) is evidence only and is never
> merged; T2.2 redoes the edits in its own task loop.

## 1. Sources read

| List | URL |
| --- | --- |
| .NET 9 breaking changes (index, ASP.NET Core overview) | https://learn.microsoft.com/en-us/dotnet/core/compatibility/9.0 |
| .NET 10 breaking changes (index, ASP.NET Core overview) | https://learn.microsoft.com/en-us/dotnet/core/compatibility/10.0 |
| EF Core 9 breaking changes | https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-9.0/breaking-changes |
| EF Core 10 breaking changes | https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/breaking-changes |
| Advisory GHSA-jhxf-6qff-p2jg (CVE-2026-128145, .NET DoS) | `gh api /advisories/GHSA-jhxf-6qff-p2jg` |

Read on 2026-12-19. The .NET 10 index calls itself a work in progress. Most entries were judged
from their titles plus a grep of the code. These entry pages were opened in full: .NET 9
HttpClientFactory primary handler, header redaction, X509 constructors and container zlib;
.NET 10 Ubuntu default images, transitive NuGet audit, BackgroundService.ExecuteAsync and
System.Text.Json property-name validation; both EF Core pages.

## 2. Spike result

Environment: SDK 10.0.405, runtimes Microsoft.NETCore.App and Microsoft.AspNetCore.App 10.0.16,
Debug only (Release needs `SIXLABORS_LICENSE_KEY`, which agents never have). Sandbox flags from
`docs/runbooks/LOCAL_VERIFICATION.md` plus `DOTNET_CLI_HOME` and `XDG_RUNTIME_DIR` under
`$TMPDIR` (new-device effect, see there).

| Step | Change on the spike branch | Build | Tests (MessagingApp.Tests, Debug) |
| --- | --- | --- | --- |
| A | API `net8.0` to `net10.0`, `RollForward` removed; packages unchanged (8.0.34) | 0 errors, no new warnings | not run separately |
| B | plus Microsoft.* 8.0.34 to 10.0.16 (API and EF InMemory in tests), Serilog.AspNetCore 8.0.3 to 10.0.0 | 0 errors; NU1903 High for transitive Microsoft.Bcl.Cryptography 10.0.2 | 215 passed / 17 failed / 12 skipped: every integration test fails with `TypeLoadException` in `SwaggerGenerator` at `Program.cs:79` |
| C1 | B minus the unused `Microsoft.AspNetCore.OpenApi` reference (Microsoft.OpenApi falls back to 1.6.14) | 0 errors | 232 passed / 0 failed / 12 skipped |
| C2 | B with Swashbuckle.AspNetCore 6.9.0 to 10.3.1 (Microsoft.OpenApi 2.13.0) | 0 errors | 232 passed / 0 failed / 12 skipped |
| C1 + pin | C1 plus a direct `Microsoft.Bcl.Cryptography` 10.0.16 reference | 0 errors; NU1903 gone; `--no-incremental` rebuild: only the Six Labors license notice | 233 passed / 0 failed / 12 skipped (232 plus the spike Swagger test) |

Further spike checks:

- `SpikeSwaggerTests` (spike branch only) resolves `ISwaggerProvider` and generates `v1`:
  66 paths under both C1 and C2, so Swagger generation works on net10.0 with either choice.
- `dotnet-ef 10.0.16 migrations has-pending-model-changes` (Testing environment, no database
  touched): "No changes have been made to the model since the last migration." EF Core 10 adds
  no migration for the current model, which also clears the EF 9 pending-model-changes
  exception at startup `MigrateAsync`. T2.2 still runs the roadmap's
  `dotnet ef migrations add Noop` check and discards it.
- Not run: Release build, container build and start, E2E, MongoDB/Redis/SQL Server runtime
  paths (the Testing environment skips migrations, Mongo indexes and rate limiting). These
  come from CI and the Compose smoke at Gate G2.

## 3. Required code edits for T2.2

Each item lists the file, the edit and the reason. Items 1 to 8a are needed. Item 9 is a
decision T2.2 must record.

| # | File | Edit | Reason |
| --- | --- | --- | --- |
| 1 | `src/MessagingApp.Api/MessagingApp.Api.csproj` | `TargetFramework` `net8.0` to `net10.0`; delete `<RollForward>Major</RollForward>` | Roadmap T2.2; .NET 8 support ends 2026-11-10 (F-02) |
| 2 | same | `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.AspNetCore.SignalR.StackExchangeRedis`, `Microsoft.Extensions.Caching.StackExchangeRedis`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.EntityFrameworkCore.SqlServer` 8.0.34 to 10.0.16 (or the latest 10.0.x patch at T2.2 time) | Match the target framework |
| 3 | same | Delete `Microsoft.AspNetCore.OpenApi` (no code uses it: no `AddOpenApi`, `MapOpenApi` or `WithOpenApi` in `src/`) | Its 10.x pulls Microsoft.OpenApi 2.x, which breaks Swashbuckle 6.9.0 at startup (spike step B) |
| 4 | same | Add `<PackageReference Include="Microsoft.Bcl.Cryptography" Version="10.0.16" />` with a comment naming GHSA-jhxf-6qff-p2jg; remove it once Microsoft.IdentityModel.Tokens (8.19.2, via JwtBearer) brings 10.0.16 or later itself | Transitive High advisory surfaced by the .NET 10 default `NuGetAuditMode=all` |
| 5 | same | `Serilog.AspNetCore` 8.0.3 to 10.0.0 | Roadmap T2.2 (Serilog 10); built and tested in the spike |
| 6 | `tests/MessagingApp.Tests/MessagingApp.Tests.csproj` | `Microsoft.EntityFrameworkCore.InMemory` 8.0.34 to 10.0.16; update the TargetFramework comment (the API no longer rolls forward) | EF 10 in the API needs EF 10 InMemory. The other test packages (Mvc.Testing 10.0.10, Test SDK 17.11.1, which prints the VSTEST_ARTIFACTS_DIRECTORY notice) belong to T2.4 |
| 7 | `src/MessagingApp.Api/Dockerfile` | `sdk:8.0` to `sdk:10.0`, `aspnet:8.0` to `aspnet:10.0`; add `USER $APP_UID` in the final stage; keep `EXPOSE 8080` and `ASPNETCORE_URLS`. Before `USER`, create `/app/App_Data` owned by `$APP_UID` (or require S3 or a writable mounted volume in containers) | Roadmap T2.2 (F-18). .NET 10 tags are Ubuntu 24.04, not Debian; the Dockerfile installs no OS packages, so no `apt` edit is needed. `/app` is owned by root, and the default FileSystem media provider (`appsettings.json:14-15`, root `App_Data/media`) creates folders under the content root (`Services/MediaObjectStorage.cs:39-44,64,143`), which a non-root user cannot do there. `web/Dockerfile` (node and nginx images) needs no .NET edit |
| 8 | `.github/workflows/ci.yml` lines 21-27, 119-122, 199-201; `.gitlab-ci.yml` lines 93-95 | Drop `8.0.x` / `--channel 8.0`; keep SDK 10 only and update the comments | Roadmap T2.2 ("both CIs on SDK 10 only") |
| 8a | `README.md` line 3 | `.NET-8.0` badge to `.NET-10.0` | Documentation follows the platform |
| 9 | `src/MessagingApp.Api/MessagingApp.Api.csproj` | Swashbuckle decision: keep 6.9.0 (option C1, recommended for T2.2) or move to 10.x (C2) in a separate PR | Both pass. C1 keeps T2.2 to the platform change (ROADMAP rule 3: one concern per PR); 6.9.0 is the last 6.x and gets no fixes, so record a follow-up for 10.x |

No C# source edit is needed: the full rebuild of the spike shows no obsolete-API (`CS0618`,
`SYSLIB`, `ASPDEPR`) or nullable warnings, and none of the obsoleted APIs below are used.

## 4. Applicability of the listed breaking changes

### 4.1 Applies, behavior to know (no code edit)

| Version | Change | Where in this codebase | Assessment |
| --- | --- | --- | --- |
| ASP.NET Core 10 | Exception diagnostics suppressed when `TryHandleAsync` returns true | `Middleware/GlobalExceptionHandler.cs:19-44` (returns true at line 43), registered at `Program.cs:87-88` | The middleware no longer logs the exception or emits diagnostics for handled exceptions. The handler logs `LogError` itself at line 22, so the error log stays. Nothing else in the code relies on the diagnostics events |
| Extensions 10 | `BackgroundService` runs all of `ExecuteAsync` as a Task | `Services/ChannelPostSchedulerHostedService.cs:31` | Only a log line runs before the first `await`; startup order does not change |
| SDK 10 | `dotnet restore` audits transitive packages | API csproj (the test project sets `NuGetAudit=false`) | Surfaced the Bcl.Cryptography advisory (item 4). No `TreatWarningsAsErrors`, so it warns rather than fails |
| EF Core 9 | Exception when migrating with pending model changes | `Program.cs:374` (`MigrateAsync` at startup) | Spike check: no pending model changes, so no exception |
| EF Core 9 | Exception when migrating inside an explicit transaction | `Program.cs:374` | `MigrateAsync` runs outside any transaction. The transactions in `Services/ChannelService.cs:29-32` and `Services/GroupService.cs:36-39` are business code, not migrations |
| EF Core 10 | Parameterized collections use one parameter per element | `Services/ChannelService.cs:131,139` (`subscribedChannelIds.Contains`) | SQL text and plans change, results do not. No test asserts SQL text |
| EF Core 10 | SQL parameter names simplified (`@city`, not `@__city_0`) | none | No test or interceptor parses SQL text |
| EF Core 10 | `Application Name` injected into the SQL Server connection string | SQL Server connection | Separate pool name only; no `TransactionScope` or ADO.NET alongside EF |
| EF Core 10 | Microsoft.Data.SqlClient adds the `Microsoft.Identity.Client.Broker` dependency | publish output | Larger publish size; T2.2 may record the size |
| EF Core 10 | `ExecuteUpdateAsync` takes a non-expression lambda | `Services/ConversationService.cs:282` | Inline lambda, compiles unchanged (spike build) |
| Containers 10 | Default images use Ubuntu 24.04 | `src/MessagingApp.Api/Dockerfile` | See item 7; T2.2 confirms build and start in CI or Compose |
| Containers 9 | Images no longer install zlib | `src/MessagingApp.Api/Dockerfile` | The app has no direct zlib dependency; check at the container smoke |
| Runtime 10 | No default termination signal handlers | `Program.cs:378` (`app.Run()`) | The generic host registers its own SIGTERM handling, so container stop stays graceful; confirm at the G2 smoke |
| Networking 10 | `MailAddress` rejects consecutive dots | `Configuration/StartupConfiguration.cs:217`, `Configuration/WebPushSettings.cs:169` | Stricter validation of configured sender and VAPID subject addresses only |
| Networking 9 | HttpClientFactory uses `SocketsHttpHandler`; header values redacted in logs | `Program.cs:240` (`AddHttpClient()`) | No handler casts or `ConfigurePrimaryHttpMessageHandler`; logging redaction only |
| ASP.NET Core 9 | `ValidateOnBuild` and `ValidateScopes` on in Development | DI registrations in `Program.cs` | Development start could surface a scope error; tests run in Testing. Check `dotnet run` in Development during T2.2 |

### 4.2 Does not apply (feature not used)

ASP.NET Core 10: cookie login redirects for API endpoints (JWT bearer only, `Program.cs:144-148`);
`WithOpenApi` deprecation and OpenAPI analyzers; `IActionContextAccessor`; `IPNetwork` and
`KnownNetworks` (no forwarded headers configured yet, T3.9 adds them); Razor runtime
compilation; `WebHostBuilder`. ASP.NET Core 9: forwarded headers from unknown proxies (not
configured), Data Protection key resolution (no `AddDataProtection`), middleware with multiple
constructors (none custom). Cryptography: X509 constructor obsoletions and nullable key
parameters (no X509 use; `ECDsa` in `Configuration/WebPushSettings.cs:135` builds from
parameters). Serialization: `$type`/`$id`/`$ref` name conflicts, `JsonDocument`,
`BinaryFormatter` (none used). Extensions: keyed services, JSON console formatter (Serilog
writes the console). EF Core: Cosmos, SQLite, JSON columns, complex types, compiled models and
queries, `IndexOf` in LINQ (the `IndexOf` in `Services/MediaContentInspector.cs:183` is a span
call, not a query), multi-targeted `dotnet-ef`.

## 5. Risks carried into T2.2 and G2

- Runtime paths the spike did not exercise: SQL Server migrations against a real database,
  MongoDB driver 3.10.0, Redis backplane, AspNetCoreRateLimit 5.0.0 and FluentValidation
  auto-validation (T2.3) on net10.0. Covered by CI E2E and the G2 Compose smoke.
- Release build with the license key and the container image: CI evidence only. The container
  smoke must include a media upload with the FileSystem provider (non-root user, item 7).
- Hosts must run runtime 10.0.16 or later: the same advisory covers the shared runtime
  (`Microsoft.NETCore.App.Runtime.*` up to 10.0.15). The `aspnet:10.0` tag follows patches.
- Rollback stays as in the roadmap: revert the T2.2 PR and redeploy the previous image; no
  schema change.
