# Session Handover

> The next session must work only from files in this repository, not from chat history or session
> memory. Older entries: `docs/history/SESSION_LOG.md`; open backlog: `progress.json` `backlog`.

## 1. Handover protocol (applies to every session)

The thresholds (250K, 300K, 400K), the triggers and the checklist are only in
`.claude/skills/handover/SKILL.md` (D-37). Agents without skill support read that file directly.

## 2. Session log (last two sessions)

At handover, append the new entry; if more than two remain, move the oldest unchanged to the end of
`docs/history/SESSION_LOG.md`.

- Session 33 (2026-12-26): handover record verified (checker PASS, 531 / 22). BANNED-LEGACY-ROWS with PENDING-LEGACY-ROWS merged
  through PR 129 (merge commit `e2beff2`; D-57): a group or channel conversation row counts only for an approved member or
  subscriber who is not banned. QA rejected once (a rejected pending member got access back), then accepted at `093f3fa`.
  CI green; 544 / 23 locally, SQL Server tests also run in Docker. New backlog: REJOIN-AFTER-REJECT.
  At the owner's request axios 1.22.0 was merged through Dependabot PR 128 (merge commit `8a5812d`).
  Context 220.9K after the merge, about 100K for the loop, so the session handed over.
  Next: CHANNEL-MEMBER-UNSUBSCRIBE on `fix/channel-member-unsubscribe`.
- Session 34 (2026-12-26): handover record verified (checker PASS, 544 / 23). CHANNEL-MEMBER-UNSUBSCRIBE merged through PR 130
  (merge commit `433ba74`; D-58): an approved channel member who unsubscribes keeps the conversation, live events and access, and
  push stops through the member's own notification level. QA rejected once (the controller still sent `GroupRemoved`, on which the
  web client drops the conversation), then accepted at `08a4bd2` and at the merged head. CI green, 579 backend tests; 551 / 23
  locally. New backlog: CHANNEL-MEMBER-LEAVE. Context 200.0K after the merge, so another loop could pass 300K.
  After the handover the owner answered the deployment questions (D-59; new backlog item R2-UPLOAD-SETTINGS).
  Next: USER-SEARCH-POLISH on `fix/user-search-polish`.
- Session 35 (2026-12-26): handover record verified (checker PASS, 551 / 23). USER-SEARCH-POLISH merged through PR 131 (merge
  commit `79a5955`): user search ignores spaces around the query, and the one-to-one chat header has no empty `<p>`.
  NPM-SEMVER-2026-12 merged through PR 132 (merge commit `4a36558`): semver 6.3.2, `npm audit` reports 0. QA accepted both the
  first time; CI green; 553 / 23 locally. The order of D-48 is finished. `fix/t3-4-read-receipts` holds nothing that is not in
  `develop`. Context 196.0K after the second merge; no new task because the owner changes devices.
  Next: a fresh clone (`docs/runbooks/NEW_DEVICE_SETUP.md`), then REJOIN-AFTER-REJECT on `fix/rejoin-after-reject`.

## 3. Environment facts and working notes

Only what still holds; correct or remove a note when it stops being true. Sandbox variants of the
build, test and scan commands are in `docs/runbooks/LOCAL_VERIFICATION.md`.

**Old device** (Debian, until session 35, 2026-12-26; check the new one again): .NET SDK 10.0.405, Node 26.15.1, Python 3.13.5,
Docker, gitleaks, trivy, semgrep, osv-scanner and glab installed; no Podman.

**Outside the sandbox**

- `gh`, `git push` and `docker` (also `podman`, `podman-compose` where installed) run outside the sandbox
  only as the first word of a one-line command: no `cd ... &&`, pipe or heredoc. For `gh` use `--jq`,
  `--input <file>` and `--body-file <file>`. Push with an explicit remote and branch.
- `glab` fails in the sandbox (it reads its token from the keyring over D-Bus).
- The verifier subagent cannot run `gh`; CI facts rest on the author's evidence.
- Bash cannot write `.claude/skills`, `.claude/hooks` or `.claude/agents`; the Edit tool can. Agents edit only
  skill and documentation text there (D-26); the owner applies hooks and scripts.

- Wait for CI with `gh event listen --resource <PR url> --event com.github.pull_request.check_suite.status.changed.v1
  --count 2 --timeout 40m` in the background (a `fix/` branch with a pull request has two runs), then read `gh pr checks` once.
- `gh api .../actions/jobs/<id>/logs` needs `--allow-escape-sequences` and no `--jq`; run it in the
  background and search its output file. Only 2 characterization tests are skipped in CI.

**Backend tests**

- `~/.dotnet` and `~/.nuget` do not exist on this device: use the fresh-device variant of the runbook.
- After one build, run two `--no-build` runs in parallel (about 8 s): `--filter` with
  `FullyQualifiedName~MessagingApp.Tests.Integration` and with `!~`.
- `Integration/HubSocket.cs` is a small SignalR client for tests over a real hub connection.
- `web/tests/session.test.ts` shows how to test a web module that reads `import.meta.env`: `vite.ssrLoadModule` with a fake axios
  adapter, no browser needed. A module that loads `offlineQueue.ts` opens a `BroadcastChannel`, which keeps the test process
  running: hide it as `web/tests/hubCommands.test.ts` does.
- zsh does not split a command stored in a variable into words; use a function or `bash script`.
- EF migrations: `dotnet tool install --tool-path "$TMPDIR/tools" dotnet-ef`, then run `$TMPDIR/tools/dotnet-ef` with
  `DOTNET_ROOT` set and `--no-build`. EF InMemory has no transactions: a failed SaveChanges can leave rows behind.
- Many source files have CRLF or mixed line endings: Python's text mode rewrites them (open with `newline=''`); check `git diff --stat`.
- `IpRateLimiting:EnableInTesting` turns the IP limits on in a test host (`IpRateLimitTests`).
- `GET /health/ready` in a test host is slow: it asks dependencies that do not exist. Clear the registered checks.

**Live check in Docker** (used in session 28; plain one-line `docker` commands, services as in the runbook)

- The sandbox cannot reach the containers, but other containers with `--network host` and the built-in browser can. The skipped
  tests run in `mcr.microsoft.com/dotnet/sdk:10.0` with `MESSAGING_TEST_*` from an env file and `dotnet vstest <test dll>`.
- A Debug build has absolute paths in it: mount a scratch copy (with `obj/Debug/net10.0/compressed`) at the repository path, with
  `--user 1000:1000`. Bind everything to 127.0.0.1.
- For a few `curl` probes only, mount `src/MessagingApp.Api` read-only at its own path, set
  `MediaStorage__FileSystemRoot=/tmp/media` and `HOME=/tmp`, and start the built DLL from that folder (session 29).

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
  CI backend job has the MongoDB service. `SqlFact` tests: the same with SQL Server.
- E2E: Chromium cannot start in the sandbox. A push to a `fix/` branch starts it without a pull request; push the test alone
  first to see it fail (session 35).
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

- Deployment items wait in `docs/runbooks/RELEASE_AND_ROLLBACK.md` until a deployment is planned (D-59); do not raise them each
  session.
- `.env.example` lacks the optional `Deployment__TrustedProxies` (masked in the sandbox); the owner can add it.
- The configuration binder silently drops an array element with a value it cannot convert; bind such values as
  text and parse them (T3.6 part (c)).
