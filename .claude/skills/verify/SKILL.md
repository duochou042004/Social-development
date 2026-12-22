---
name: verify
description: Run the local verification minimum for the Social-development repository (backend build and tests, frontend lint, type-check and build, both dependency audits) and record the evidence. Use before opening a PR, at the end of a code task loop, or when asked to verify, test or check the build. Read-only on code and data.
---

# Local verification

Wraps `docs/runbooks/LOCAL_VERIFICATION.md` as one repeatable step that produces evidence for
the harness contract (`docs/harness/README.md` section 3). The runbook is the source of truth
for commands; if they differ, follow the runbook and fix this file.

## How often the author runs checks (D-37)

- While working, run only the tests for what changed.
- Before review, run the full minimum below once. After corrections, run again only what the
  corrections affect.
- Risky changes (authentication and authorization, data, migrations, dependencies, CI, realtime
  delivery) keep the full checks, as often as needed.
- Unchanged: the independent review, CI on every push to a pull request, a failing test before a fix, and the
  recorded check that the next session re-runs.

## Minimum (every code change)

Run from the repository root, each as its own command, and record the exit status and key
numbers (errors, warnings, tests passed/failed/skipped, vulnerabilities by severity):

1. `dotnet restore MessagingApp.sln`
2. `dotnet build MessagingApp.sln --configuration Release --no-restore`
3. `dotnet test tests/MessagingApp.Tests/MessagingApp.Tests.csproj --configuration Release --no-build`
4. `dotnet list MessagingApp.sln package --vulnerable --include-transitive`
5. `cd web && npm ci && npm run lint && npx tsc -b && npm test && npm run build`
6. `cd web && npm audit --omit=dev`

Release builds need the Six Labors license key (`SIXLABORS_LICENSE_KEY`, D-22), which agents
never have (VERIFY-DEBUG-FALLBACK, D-26). Without it, run steps 2 and 3 with
`--configuration Debug` and record the expected "No Six Labors license found" build warning;
take Release build and test evidence from the CI backend job on the same commit, citing the
run ID. Never read, request or set the key.

Optional, when the task touches them: `dotnet format ... --verify-no-changes`, `npx playwright
test --list`, the Podman E2E section and the scanner section of the runbook. The E2E section
starts containers: only when the task or the owner asks for it, and clean up exactly as the
runbook says (never `compose down -v` or volume prune).

## Rules

- Never claim a step passed unless it ran in this session. A step that cannot run is recorded
  as `not-run` with the reason (for example "sandbox: api.nuget.org not in allowedDomains").
- Inside the Claude Code sandbox, network and cache access follow `.claude/settings.json` (section
  3 widening applied 2026-11-30). Steps 1, 2 and 4 need the sandbox variants in the runbook
  ("Inside the Claude Code sandbox": `-m:1`, `-p:EnableSourceControlManagerQueries=false`,
  per-project vulnerable listing). For any other blocked host or path, report it from the sandbox
  message; do not try to work around it.
- Do not modify code, lockfiles or configuration to make a step pass while verifying; that is a
  separate change with its own plan.
- Long steps (restore, test, `npm ci`) may run in the background; wait for completion before
  recording.

## Evidence format

Append to `progress.json` under the current task's evidence:

```json
{"cmd": "<command>", "date": "<YYYY-MM-DD>", "result": "pass | fail | not-run", "detail": "<exit code and key numbers, or reason>"}
```

Compare with the baseline in `docs/modernization/BASELINE_2026-11-30.md`; a new warning,
failure or vulnerability is a finding for the task, not something to hide.
