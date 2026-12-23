# Runbook: Local Verification

Reproduces the CI gates plus the non-blocking audits. Read-only: no command here changes code,
data or remote state. Run from the repository root.

## Prerequisites

- .NET SDK 10.0.x (required by the test project even while the API targets .NET 8), pinned
  by `global.json`: 10.0.100 or any later 10.0 feature band (`rollForward: latestFeature`), so
  an SDK 8 or 9 alone fails with "A compatible .NET SDK was not found". The .NET 8 runtime is
  still needed to run the API.
- Node.js 24 (`.nvmrc`; `web/package.json` `engines.node` is `>=24`, so older Node only warns
  with EBADENGINE). GitHub CI and the GitLab frontend job use Node 24; GitLab E2E uses the
  Node bundled in the `mcr.microsoft.com/playwright` image, which this pin does not control.
- A container engine for E2E, image builds and provider-backed checks: Docker (with BuildKit,
  Engine 23 or later) or Podman 5.x (rootless). Either one is enough; a device does not need
  both, and an agent must not stop to ask for the missing one. See "Container engine" below.
- A Six Labors license key for Release builds (ImageSharp 3.2+, D-22): export it as
  `SIXLABORS_LICENSE_KEY` (never commit it, nor a `sixlabors.lic` file). Without it a Release
  build fails with "No Six Labors license found"; a Debug build only warns, so without the key
  run the backend steps below with `--configuration Debug`. CI reads the GitHub Actions secret
  or GitLab CI variable of the same name; image builds take it as a build secret (see the
  comment at the top of `src/MessagingApp.Api/Dockerfile`). On GitLab, a variable marked
  Protected reaches only protected branches and tags, so topic-branch and merge request
  pipelines would fail the Release build; keep it masked but not protected, or protect the
  topic branches.
- Optional scanners: gitleaks, trivy, semgrep, osv-scanner (versions in
  `docs/modernization/BASELINE_2026-11-30.md`, "Environment update").

The non-blocking report gates of ADR-0005 (format drift, NuGet and npm advisories, gitleaks,
coverage) run in the GitHub job "Report gates (non-blocking)"; its job summary lists each exit
code and the `report-gates` artifact holds the outputs. No finding fails that job. Coverage
uses the Code Coverage collector bundled with Microsoft.NET.Test.Sdk (cobertura), not the
Coverlet named in ADR-0005, so no package is added; revisit with blocking mode.

## Backend

```bash
dotnet restore MessagingApp.sln
```

```bash
dotnet build MessagingApp.sln --configuration Release --no-restore
```

```bash
dotnet test tests/MessagingApp.Tests/MessagingApp.Tests.csproj --configuration Release --no-build
```

The two-node presence tests (`RedisConnectionRegistryTwoNodeTests`, T3.2b) need a real Redis and are
reported as skipped unless `MESSAGING_TEST_REDIS` names one (`host:port`). The GitHub backend job
sets it to its Redis service; locally, start `e2e-redis` (section "Full-stack E2E") and export
`MESSAGING_TEST_REDIS=127.0.0.1:6379`. Sandboxed commands cannot reach that container, so agents
record these tests as `not-run` locally and cite the CI backend job.
The client message ID index tests (`ClientMessageIdIndexTests`, T3.5) work the same way with a real
MongoDB and `MESSAGING_TEST_MONGO` (connection string); each test drops only the database it created.
The refresh token tests on SQL Server (`RefreshTokenSqlTests`, T3.7) do the same with
`MESSAGING_TEST_SQL` (a connection string without a database).

```bash
dotnet list MessagingApp.sln package --vulnerable --include-transitive
```

```bash
dotnet list MessagingApp.sln package --outdated
```

```bash
dotnet format MessagingApp.sln --verify-no-changes --no-restore
```

### Inside the Claude Code sandbox (checked 2026-11-30, session 3)

With the section 3 widening of `docs/harness/CLAUDE_CODE_SETTINGS.md` applied, NuGet and the
tool caches are reachable, but the sandbox effects below change the commands above. Each
workaround changes only the command line, not project files.

| Command | Effect in the sandbox | Use instead |
| --- | --- | --- |
| `dotnet restore MessagingApp.sln`, `dotnet build MessagingApp.sln ...` | Exit 1 (build prints "Build FAILED" with 0 Error(s); restore prints nothing): MSBuild worker nodes fail | add `-m:1` |
| `dotnet build ...` | SourceLink (`Microsoft.Build.Tasks.Git`) fails: access to the masked `.gitmodules` is denied | add `-p:EnableSourceControlManagerQueries=false` |
| `dotnet list MessagingApp.sln package --vulnerable ...` | Exit 1, no output (solution-level evaluation) | run it per project: `src/MessagingApp.Api/MessagingApp.Api.csproj` and `tests/MessagingApp.Tests/MessagingApp.Tests.csproj` |
| `semgrep ...` | Results are printed, but exit 2: it cannot write `~/.cache/semgrep_version` | prefix `SEMGREP_ENABLE_VERSION_CHECK=0 SEMGREP_VERSION_CACHE_PATH="$TMPDIR/semgrep_version"` |
| any `dotnet` command on a fresh device (no `~/.dotnet`, `~/.nuget`) | First-run setup fails: `Read-only file system` creating `~/.dotnet`, then the NuGet-Migrations mutex under `/run/user/<uid>` (checked 2026-12-19, session 9) | prefix `DOTNET_CLI_HOME="$TMPDIR/dotnethome" XDG_RUNTIME_DIR="$TMPDIR/xdg"` (create the `xdg` folder with mode 700); packages then go to `$TMPDIR/dotnethome/.nuget/packages` |
| `dotnet test ...` | Tests run, then the notice "VSTEST_ARTIFACTS_DIRECTORY environment variable was not found ... outdated Microsoft.NET.Test.Sdk": `dotnet test` cannot create its private artifacts folder under `~/.local/share` (checked 2026-12-19, session 11; not a package problem) | harmless; to silence it prefix `VSTEST_ARTIFACTS_BASE_DIRECTORY="$TMPDIR/vstestbase"` (create the folder first) |
| `glab ...` | Fails: the token is read from the OS keyring over D-Bus, and the sandbox blocks that socket | run glab outside the sandbox (owner decision, not applied) or record "not run" |

`dotnet test ... --no-build`, trivy (database download), osv-scanner and local port binding
work unchanged inside the sandbox. Outside the sandbox the plain commands above apply.

## Frontend

```bash
cd web && npm ci && npm run lint && npx tsc -b && npm test && npm run build
```

```bash
cd web && npm audit --omit=dev
```

```bash
cd web && npx playwright test --list
```

## Container engine (Docker or Podman)

The container commands in this runbook are written as `$CE ...` and work with either engine.
Pick the engine once per shell (Podman first if both exist; Docker otherwise):

```bash
CE=$(command -v podman >/dev/null 2>&1 && echo podman || echo docker)
```

Agents: write the engine name literally as the first word (`docker run ...` or
`podman run ...`), not `$CE`. The guard hook (`.claude/hooks/guard_bash.py`) matches both
engine names. The sandbox exemption in `.claude/settings.json` (`excludedCommands`) covers `podman`,
`podman-compose`, `docker` and `docker-compose` (docker entries added by the owner on
2026-12-19); it matches only when the engine name is the first word. Agents do not edit their
own settings. Docker socket access is effectively root on the host, so keep these commands to
the runbook steps.

If neither is installed, record the container steps as `not-run` (reason: no container engine)
and continue with the other checks; do not install one without the owner. Differences:

| Topic | Docker | Podman |
| --- | --- | --- |
| Compose | `docker compose` (plugin) | `podman compose` or `podman-compose` |
| Short image names in `docker-compose.yml` (F-32) | resolved via Docker Hub | not resolved; pull fully qualified names first |
| Build secret `--secret id=...,env=...` | needs BuildKit (default since Engine 23) | supported |
| Socket and the Claude Code sandbox | `docker` runs outside the sandbox only as the first word of a command (exemption since 2026-12-19); the sandbox itself cannot reach `/var/run/docker.sock` | rootless; per-user socket; `podman` runs outside the sandbox only as the first word of a command (HANDOFF.md section 3) |
| trivy | `trivy image <name>` reads the Docker daemon directly; the archive below also works | use the archive below |

The `localhost/` image prefix below is optional for Docker (it tags the same name) and avoids
registry lookups in Podman.

## Full-stack E2E with a container engine

The Compose file binds every published port to `127.0.0.1` (F-22, fixed in T1.5), but still uses
short image names that Podman cannot resolve (F-32; Docker resolves them). Until F-32 is fixed, start the three
services the E2E suite needs directly, bound to loopback. Use the credentials from the `env`
block of the `e2e` job in `.github/workflows/ci.yml` (documented local defaults); export them as
shell variables rather than typing them into notes.

1. Pull fully qualified images:

```bash
$CE pull mcr.microsoft.com/mssql/server:2022-latest docker.io/library/mongo:7.0 docker.io/library/redis:7.2-alpine
```

2. Start the services (loopback only; anonymous volumes; container names prefixed `e2e-`):

```bash
$CE run -d --name e2e-sqlserver -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD="$E2E_SA_PASSWORD" -e MSSQL_PID=Developer -p 127.0.0.1:1433:1433 mcr.microsoft.com/mssql/server:2022-latest
```

```bash
$CE run -d --name e2e-mongodb -e MONGO_INITDB_ROOT_USERNAME=admin -e MONGO_INITDB_ROOT_PASSWORD="$E2E_MONGO_PASSWORD" -p 127.0.0.1:27017:27017 docker.io/library/mongo:7.0
```

```bash
$CE run -d --name e2e-redis -p 127.0.0.1:6379:6379 docker.io/library/redis:7.2-alpine
```

3. Run the API. Either `dotnet run --project src/MessagingApp.Api/MessagingApp.Api.csproj
   --launch-profile http` with the CI `e2e` env block (needs a .NET 8 runtime, or
   `DOTNET_ROLL_FORWARD=Major` on a .NET 10-only machine, which is not the Production runtime), or,
   preferred, build and run the API image so the tests hit the real .NET 8 runtime:

```bash
$CE build --secret id=sixlabors_license_key,env=SIXLABORS_LICENSE_KEY -f src/MessagingApp.Api/Dockerfile -t localhost/messaging-api:local .
```

```bash
$CE run -d --name e2e-api --network host --env-file "$E2E_ENV_FILE" localhost/messaging-api:local
```

   The image build needs `SIXLABORS_LICENSE_KEY` exported (Release publish, D-22); without the
   key use the `dotnet run` path above instead.

   `$E2E_ENV_FILE` is a file outside the repository holding the CI `e2e` env block as plain
   `KEY=value` lines without quotes (the CI values are quoted YAML; drop the quotes)
   (`ASPNETCORE_ENVIRONMENT=Development`, `ASPNETCORE_URLS=http://127.0.0.1:5071`, the three
   connection strings pointing at `127.0.0.1`, and the `IpRateLimiting__IpWhitelist__*` entries).
   Wait for `curl -fsS http://127.0.0.1:5071/health/ready`.

4. Build and serve the SPA (this blocks the terminal), then run Playwright from a second shell
   (first run: `npx playwright install chromium`):

```bash
cd web && VITE_SERVER_URL=http://localhost:5071 npm run build && npx vite preview --port 5173 --strictPort --host 127.0.0.1
```

```bash
cd web && E2E_BASE_URL=http://localhost:5173 E2E_API_URL=http://127.0.0.1:5071 npx playwright test
```

5. Clean up only what this run created (these containers have anonymous volumes holding test
   data only):

```bash
$CE rm -f -v e2e-api e2e-sqlserver e2e-mongodb e2e-redis
```

Do not run `$CE compose down -v`, `$CE volume rm` or `$CE volume prune` against named
Compose volumes (`sqlserver_data`, `mongodb_data`, ...) unless you intend to delete local data.

Compose equivalent: `docker compose up -d` works with Docker today (it resolves the short
names); `podman compose up -d` (podman-compose 1.3.0) works once the images are fully qualified
(F-32; ports are already loopback-bound since T1.5), so with Podman prefer the steps above.

## Images and scanners (read-only)

Web image: with Podman pull `docker.io/library/nginx:1.27-alpine` first (F-32), then
`$CE build -f web/Dockerfile -t localhost/messaging-web:local --build-arg VITE_SERVER_URL=http://localhost:5071 web`.

trivy reads images from either engine most reliably from an archive. `$SCRATCH` is any scratch directory
outside the repository; delete the archive afterwards:

```bash
$CE save -o "$SCRATCH/api.tar" localhost/messaging-api:local && trivy image --input "$SCRATCH/api.tar"
```

```bash
trivy fs --scanners vuln,secret,misconfig .
```

```bash
gitleaks dir . --redact
```

```bash
gitleaks git . --redact --log-opts=--all
```

```bash
semgrep scan --metrics=off --config p/csharp --config p/typescript --config p/react --config p/javascript --config p/dockerfile --config p/github-actions --config p/secrets
```

```bash
osv-scanner scan source -r .
```

Secret scans print only redacted matches with `--redact`; record rule, file, line and commit,
never the value. A full history check must include GitHub pull-request refs: scan a
`git clone --mirror` in a scratch directory and delete the clone afterwards (F-29).

## Recording results

Record each command, its exit status and key numbers (tests passed, advisories by severity) in
the task's PR and in `progress.json` `evidence`. Never claim a check passed that was not run;
write "not run" with the reason.
