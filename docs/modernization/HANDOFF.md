# Session Handover

> The next session must work only from files in this repository, not from chat history or session
> memory. Older entries: `docs/history/SESSION_LOG.md`; open backlog: `progress.json` `backlog`.

## 1. Handover protocol (applies to every session)

The thresholds (250K, 300K, 400K), the triggers and the checklist are only in
`.claude/skills/handover/SKILL.md` (D-37). Agents without skill support read that file directly.

## 2. Session log (last two sessions)

At handover, append the new entry; if more than two remain, move the oldest unchanged to the end of
`docs/history/SESSION_LOG.md`.

- Session 24 (2026-12-22): handover record verified (checker PASS, 375 / 16). T3.6 split into four parts
  (D-39). Part (a) merged through PR 116 (merge commit `44a6d77`): five OTP attempts per email, 60 s
  resend cooldown, client IP only from `Deployment:TrustedProxies`. QA reject at `bd20c1f` (a failed
  delivery allowed unlimited budgets), accept at `4441533`; CI green (run 51101008660); 404 / 18 locally.
  The owner decided to remove `verify-otp` (D-40). Context 266.9K after the merge, so the session handed
  over. Next: T3.6 part (d) on `fix/t3-6-remove-verify-otp`.
- Session 25 (2026-12-22): handover record verified (checker PASS, 404 / 18). T3.6 part (d) merged through
  PR 117 (merge commit `9e4783a`): `verify-otp` and `RefreshTokenRequest` removed, and a throwing email sender
  leaves no usable code; QA accept at `886b2f3`. Part (b) merged through PR 118 (merge commit `d435713`):
  `HubGuardFilter` limits every hub call per user and validates its arguments (D-41, not yet confirmed by the
  owner). QA reject at `fbf0141` (the web client's repeated `JoinGroup` calls shared the limit of edits), accept
  at `361ee76`; CI green on both heads; 453 / 17 locally. New backlog HUB-ERRORS-IN-WEB. Context 277.6K after
  the merge, so the session handed over. Next: T3.6 part (c) on `fix/t3-6-redis-ip-limits`.

## 3. Environment facts and working notes

Only what still holds; correct or remove a note when it stops being true. Sandbox variants of the
build, test and scan commands are in `docs/runbooks/LOCAL_VERIFICATION.md`.

**Device** (Debian, checked in session 23, 2026-12-22): .NET SDK 10.0.405, Node 26.15.1, Python 3.13.5,
Docker, gitleaks, trivy, semgrep, osv-scanner and glab installed; no Podman.

**Outside the sandbox**

- `gh`, `git push` and `docker` (also `podman`, `podman-compose` where installed) run outside the sandbox
  only as the first word of a one-line command: no `cd ... &&`, pipe or heredoc. For `gh` use `--jq`,
  `--input <file>` and `--body-file <file>`. Push with an explicit remote and branch.
- `glab` fails in the sandbox (it reads its token from the keyring over D-Bus).
- The verifier subagent cannot run `gh`; CI facts rest on the author's evidence.
- Bash cannot write `.claude/skills`, `.claude/hooks` or `.claude/agents`; the Edit tool can. Agents edit only
  skill and documentation text there (D-26); the owner applies hooks and scripts.

- `gh api .../actions/jobs/<id>/logs` needs `--allow-escape-sequences` and no `--jq`; run it in the
  background and search its output file. Only 2 characterization tests are skipped in CI.

**Backend tests**

- `~/.dotnet` and `~/.nuget` do not exist on this device: use the fresh-device variant of the runbook.
- After one build, run two `--no-build` runs in parallel (about 8 s): `--filter` with
  `FullyQualifiedName~MessagingApp.Tests.Integration` and with `!~`.
- `Integration/HubSocket.cs` is a small SignalR client for tests over a real hub connection.
- zsh does not split a command stored in a variable into words; use a function or `bash script`.
- `IpRateLimiting:EnableInTesting` turns the IP limits on in a test host (`ClientIpRateLimitTests`).

**Git in the sandbox**

- `git status` shows phantom entries (`.env.example` as modified; `.bashrc`, `.idea`, `.mcp.json` and other
  dotfiles as untracked). They are the sandbox's masks (a character device or an empty read-only file), not
  changes.
- Because of the `.env.example` mask a plain `git diff --stat` fails (pass paths, for example
  `git diff --stat -- src tests docs`) and `git rebase` is refused (branch from the updated `develop` before
  committing).
- `src/MessagingApp.Api/Hubs/ChatHub.cs` has CRLF line ends, `src/MessagingApp.Api/Program.cs` and
  `web/src/services/api.ts` have mixed CRLF/LF; edit them byte-preserving (Python `newline=''`).

**Tests that run only in CI**

- Redis tests: sandboxed commands cannot connect to a container's published port. `MongoFact` tests: the
  CI backend job has the MongoDB service.
- E2E: Chromium cannot start in the sandbox. A push to a `fix/` branch starts it without a pull request.
- Release build: agents never handle the Six Labors key (D-22); build Debug locally.
- Integration tests that send realtime events need `ConnectionStrings:RedisConnection` set to an empty string
  when they run without Redis.
- `dotnet format` crashes in the sandbox when it opens the MSBuild workspace.
- Compose smoke in a browser: open the SPA as `localhost:5173`; CORS refuses `127.0.0.1`.

**Pull requests**

- Run QA and push for CI before opening the pull request. Each push to a pull request starts two runs; wait
  with `gh event listen --event com.github.pull_request.check_suite.status.changed.v1 --count 2` in the
  background.
- After a QA verdict only `evidence` entries in `progress.json` may change (`verdict_only.py`).
- Ruleset `protect-main-develop` (id 28564515) protects `main` and `develop` (D-15, D-17).

**Open points**

- Media files need a persistent volume or S3 before the first .NET 10 deployment (K-17, owner decision).
- `.env.example` lacks the optional `Deployment__TrustedProxies` (masked in the sandbox); the owner can add it.
- T3.6 continues on `fix/t3-6-redis-ip-limits`; `fix/t3-6-rate-limits` holds only an old handover record.
