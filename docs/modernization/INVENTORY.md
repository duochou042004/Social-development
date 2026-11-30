# Current Inventory

> As of 2026-11-30, `develop@8c6fe40`. "Latest" values come from `dotnet list package --outdated`,
> `npm outdated` and the official pages cited in [UPGRADE_MATRIX.md](UPGRADE_MATRIX.md).

## Solution layout

| Path | Kind | Notes |
| --- | --- | --- |
| `MessagingApp.sln` | Solution | Two projects |
| `src/MessagingApp.Api` | ASP.NET Core Web API + SignalR hub, `net8.0`, `RollForward=Major` | Single deployable; controllers, hub, services, EF + Mongo contexts, 11 EF migrations |
| `tests/MessagingApp.Tests` | xUnit, `net10.0`, `NuGetAudit=false` | 175 tests; unit + WebApplicationFactory with EF InMemory |
| `web/` | React 19 + TypeScript 5.9 + Vite 7 SPA | Lockfile v3, 340 packages; Playwright E2E (20 tests) |
| `scripts/mongo-init.js` | Mongo init for Compose | Index set differs from `MongoDbContext.CreateIndexesAsync` |
| `docker-compose.yml` | Local infrastructure only | SQL Server 2022, Mongo 7.0, Redis 7.2, MinIO, ClamAV 1.4 (profile) |
| `.github/workflows/ci.yml`, `.gitlab-ci.yml` | CI | Build/test, lint/typecheck/build, full-stack E2E; no deploy |

No `global.json`, `.nvmrc`, `engines`, `Directory.Build.props`, `Directory.Packages.props`,
NuGet lock files (`packages.lock.json`), `.editorconfig`, Dependabot/Renovate config, or
deployment manifests exist.

## Runtimes and services

| Component | Version in repo | Where pinned | Support status (2026-11-30) |
| --- | --- | --- | --- |
| .NET (API target) | net8.0, packages 8.0.29 | csproj | Out of support since 2026-11-10 (final patch 8.0.34) |
| .NET (tests) | net10.0, Mvc.Testing 10.0.10 | csproj | .NET 10 LTS supported to 2028-11-14 (current 10.0.15) |
| API base images | `mcr.microsoft.com/dotnet/sdk:8.0`, `aspnet:8.0` | `src/MessagingApp.Api/Dockerfile` | Out of support |
| Node (web image) | `node:20-alpine` | `web/Dockerfile` | EOL 2026-04-30 |
| Node (CI) | 20 (GitHub), 24 (GitLab) | CI files | 20 EOL; 24 LTS to 2028-04-30 |
| nginx | `1.27-alpine` | `web/Dockerfile` | Not listed on nginx.org (stable 1.30.x, mainline 1.31.x) |
| SQL Server | `2022-latest` (Developer) | Compose, CI | Mainstream to 2028-01-12, extended to 2033-01-12 |
| MongoDB | `7.0` | Compose, CI | EOL 2027-08-31 (8.0 EOL 2029-10-31) |
| Redis | `7.2-alpine` | Compose, CI | Not verified from an official lifecycle page; check before relying on it |
| MinIO | `RELEASE.2025-09-07T16-13-09Z.hotfix...` | Compose | Local only |
| ClamAV | `clamav/clamav:1.4` | Compose (profile) | Not verified |
| Playwright image | `mcr.microsoft.com/playwright:v1.61.1-noble` | GitLab | Matches lockfile |

## Backend packages (direct)

| Package | Current | Latest (any) | Notes |
| --- | --- | --- | --- |
| AWSSDK.S3 | 4.0.101.4 | 4.1.3 | Targets net8.0/netstandard2.0 |
| AspNetCoreRateLimit | 5.0.0 | 5.0.0 | Last published 2022-12-03, declares net6.0 only |
| FluentValidation.AspNetCore | 11.3.1 | 11.3.1 | Deprecated (legacy) |
| Microsoft.AspNetCore.Authentication.JwtBearer | 8.0.29 | 11.0.0 | Follows framework |
| Microsoft.AspNetCore.OpenApi | 8.0.29 | 11.0.0 | Appears unused (Swashbuckle provides Swagger) |
| Microsoft.AspNetCore.SignalR.StackExchangeRedis | 8.0.29 | 11.0.0 | **CVE-2026-114147** (fixed 8.0.34 / 10.0.15) |
| Microsoft.Extensions.Caching.StackExchangeRedis | 8.0.29 | 11.0.0 | |
| Microsoft.EntityFrameworkCore.SqlServer / Design | 8.0.29 | 10.0.15 (net10.0), 11.0.0 (net11.0) | EF major follows framework |
| MongoDB.Driver | 3.10.0 | 3.14.1 | netstandard2.1/net6.0; resolves on net10.0 |
| Serilog.AspNetCore | 8.0.3 | 11.0.0 (10.x for .NET 10) | |
| SixLabors.ImageSharp | 3.1.12 | 3.2.1 / 4.1.4 | **4 High + 2 Moderate advisories**, fixed in 3.2.0 |
| Swashbuckle.AspNetCore | 6.9.0 | 11.0.1 (net10/net11 only) | Dev-only UI |
| WebPush | 1.0.13 | 1.0.13 | Declares net8/9/10 |

Notable transitive: `MessagePack` 2.5.302 (Moderate advisory, fixed 2.5.303), `StackExchange.Redis`,
`Microsoft.Data.SqlClient`, `Azure.Identity` 1.11.4 (deprecated), `System.Text.Json` 4.7.2
(deprecated). 233 resolved package lines in `dotnet list package --include-transitive`.

## Test packages

| Package | Current | Latest | Notes |
| --- | --- | --- | --- |
| Microsoft.NET.Test.Sdk | 17.11.1 | 18.12.0 | |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.10 | 11.0.0 | Mismatched with API 8.0.29 |
| Microsoft.EntityFrameworkCore.InMemory | 8.0.29 | 11.0.0 | Not a relational provider |
| Moq | 4.20.72 | 4.21.0 | |
| xunit / runner | 2.9.2 / 2.8.2 | 2.9.3 / 4.0.1 | xunit v2 is legacy; v3 is the successor |

## Frontend packages (direct)

| Package | Current (lock) | Wanted | Latest | Notes |
| --- | --- | --- | --- | --- |
| react / react-dom | 19.2.0 | 19.3.1 | 19.3.1 | |
| react-router-dom | 7.18.1 | 7.18.7 | 7.18.7 | Advisory fixed in 7.18.2 (RSC only) |
| @microsoft/signalr | 9.0.6 | 9.0.19 | 11.0.0 | Client protocol compatible with server 8/10 |
| @tanstack/react-query | 5.101.2 | 5.108.4 | 5.108.4 | |
| axios | 1.18.1 | 1.21.1 | 1.21.1 | 12 advisories fixed by 1.21.x |
| zustand | 5.0.14 | 5.1.0 | 5.1.0 | |
| emoji-picker-react | 4.16.1 | 4.22.3 | 5.1.4 | Largest bundle chunk |
| lucide-react | 0.554.0 | 0.554.0 | 1.84.0 | Major available |
| react-swipeable | 7.0.2 | | | |
| vite | 7.3.6 | 7.3.8 | 8.4.0 | Dev-server advisories |
| typescript | 5.9.3 | 5.9.3 | 7.0.2 | Major available |
| eslint / @eslint/js | 9.39.5 | 9.39.5 | 10.x | |
| tailwindcss | 3.4.18 | 3.4.19 | 4.3.5 | v4 is a rewrite of config; defer |
| @playwright/test | 1.61.1 | 1.65.1 | 1.65.1 | GitLab image tag must match |

## Containers

| Image | Base | User | Healthcheck | Notes |
| --- | --- | --- | --- | --- |
| API | `aspnet:8.0` | default (root on these tags) | none | `EXPOSE 8080`, framework-dependent publish |
| Web | `nginx:1.27-alpine` | default | none | No security headers in `nginx.conf` |

## Tooling and CI

- GitHub Actions: `actions/checkout@v7`, `setup-dotnet@v5` (8.0.x + 10.0.x), `setup-node@v6`
  (Node 20), `upload-artifact@v4`. Triggers: push to `develop`, `feature/**`, `fix/**`; PR to
  `develop`/`main`.
- GitLab CI: `sdk:10.0` backend, `node:24-bookworm-slim` frontend, Playwright image for E2E with
  .NET 8 installed by script.
- Missing gates: format check, dependency audit, secret scan, SAST, container scan, SBOM, coverage.

## Configuration and secrets locations (values not reproduced)

| Location | Content type | Status |
| --- | --- | --- |
| `src/MessagingApp.Api/appsettings.json` | Development connection strings, development JWT secret, Giphy placeholder | Development-only defaults; Production startup rejects them |
| `src/MessagingApp.Api/appsettings.Production.json` | Empty values | Forces environment-supplied secrets |
| `src/MessagingApp.Api/appsettings.Example.json`, `.env.example`, `web/.env.example` | Placeholders | Templates |
| `docker-compose.yml`, CI files | Local/CI database passwords (defaults) | Must never be reused outside local/CI |
| `appsettings.Development.json`, `.env` | Local overrides | Gitignored |
| History | Earlier status docs say a Brevo key was once committed | Rotation not verifiable from the repo; treat as open until the owner confirms |
