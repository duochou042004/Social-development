# Session log (archive)

> Moved unchanged from `docs/modernization/HANDOFF.md` in session 23 (audit section 5.2). Do not
> load it unless a question needs it. Paths and section numbers are those of the time of writing;
> `evidence.session<N>` is now `docs/history/evidence/session-<N>.json`. Append new entries at the end.

## 3. Backlog (owner requests from 2026-11-30)

All four items are done (H-1..H-4, session 2-3); kept for the record. Next task: T1.3 (section 4).
They were to be done before any roadmap Phase 1 product-code task. Each item follows the task loop in
`AGENTS.md` (plan, implement, independent QA, record).

### H-1 Environment and baseline update

Status: **done** (session 2). Independent QA: reject pending listed factual corrections; all
corrections applied by the author, not re-reviewed (documentation rule 5 in
`docs/harness/README.md`). Evidence:
`progress.json` `evidence.session2`; findings F-29..F-33.

- Record Podman (not Docker) and the scanners in `docs/modernization/BASELINE_2026-11-30.md`
  (add a dated "Environment update" section; do not rewrite the original results) and in
  `docs/runbooks/LOCAL_VERIFICATION.md` (Podman equivalents of the Compose/E2E steps).
- Run the checks that were "not run" in session 1, read-only: gitleaks (tree and history),
  trivy (filesystem and, if images can be built with Podman, images), semgrep (C# and
  TypeScript), osv-scanner (lockfiles), Playwright E2E against Podman Compose services.
- Never print secret values found by scanners; record type, file and line only.
- Use `gh`/`glab` read-only to collect CI status, open issues/PRs and pipeline history for the
  baseline. Do not create issues, PRs, comments or pipelines without the owner's explicit OK.
- Acceptance: baseline doc has a new dated section with commands, results and limits; new
  findings added to `AUDIT_FINDINGS.md` with evidence; `progress.json` evidence updated.

### H-2 Harness framework with a harness-to-harness (HoH) pattern

Status: **done** (session 2). ADR-0006 accepted by the owner; built: `.claude/agents/verifier.md`,
`.claude/skills/qa-review/`, `.claude/skills/verify/`, `.claude/hooks/guard_bash.py` with
`.claude/hooks/test_guard_bash.py` (245/245), HoH section in `AGENTS.md`. The hook went through
three QA rejects; the owner then accepted it with the documented limits, set the acceptance rule
for guard tasks (`docs/harness/README.md` section 6), aligned it with `docs/git-governance.md`
and had it registered (D-11). Final independent QA: accept, with non-blocking corrections
applied. Evidence: `progress.json` `evidence.session2`.

Owner intent: a structured, process-driven workflow (harness, agents, hooks, plugins, skills)
that prevents junk systems and low-quality code, with a harness-to-harness pattern for maximum
quality.

- Design first, as a short doc `docs/harness/README.md` plus an ADR (next number 0006):
  - Harness = a bounded unit of work with fixed inputs (goal prompt, task spec, `progress.json`)
    and required outputs (diff, evidence, handoff record).
  - Harness-to-harness = an executing harness hands its outputs to a separate verifying
    harness (independent QA session or agent that did not write the change) which accepts or
    rejects against the task's acceptance criteria; handovers between sessions use the same
    contract.
  - Map each concept to concrete Claude Code mechanisms: `CLAUDE.md`/`AGENTS.md` for guidance,
    project skills for repeatable procedures (verification, handover, dependency patching),
    hooks only where a hard block is needed (for example deny pushes to `main`/`develop`, deny
    volume removal), subagents for independent review. The owner's guidance in
    `claude-setting-setup/*.md` prefers `CLAUDE.md` over hooks for reminders.
- Implement only after the design is reviewed by the owner. Keep it small; no speculative
  framework.
- Acceptance: design doc and ADR exist; owner decision recorded in `RISK_DECISION_LOG.md`.

### H-3 Robust session handover

Status: **done** (`.claude/skills/handover/`; dry run passed; see `progress.json`).

- Turn section 1 of this file into a project skill (for example `.claude/skills/handover/`)
  that performs the checklist, including prompt generation and length check.
- Acceptance: a dry run produces a valid `NEXT_SESSION_GOAL.md` under 4,000 characters.

### H-4 Claude Code settings from `claude-setting-setup/`

Status: **owner decisions complete (session 3, D-10)**: section 3 widening approved, applied by the owner
and verified in session 3 (see `docs/runbooks/LOCAL_VERIFICATION.md` sandbox notes); user-tier diff not applied; folder deleted. See `docs/harness/CLAUDE_CODE_SETTINGS.md`, D-10 and D-11.

- Read `claude-setting-setup/settings.json` and the Markdown guide in that folder.
- Owner rules: keep `permissions.deny` and `permissions.ask` exactly as given; adapt `sandbox`
  to this project.
- Safety rule for agents: an agent must not loosen its own sandbox or permissions. Write
  `.claude/settings.json` (project level) that is at least as strict as the template. Any
  widening this project needs (for example `excludedCommands` for `podman *`, extra
  `allowedDomains` such as api.nuget.org, mcr.microsoft.com, gitlab.com, playwright CDN, image
  registries) must be listed for the owner, who approves or applies it.
- Decide user-level (`~/.claude/settings.json`) versus project-level placement following the
  guide's three-tier model; do not overwrite an existing user settings file without showing
  the diff to the owner.
- After the settings are in place and the owner confirms, delete `claude-setting-setup/`
  (owner instruction; the folder is untracked, so deletion is permanent; preserve any useful
  guidance in `docs/harness/` first).
- Acceptance: settings file present and valid JSON; deny/ask identical to the template;
  folder removed; decision logged.

## 4. After the backlog

Gate G0 approved (session 3). Done: T1.1 (PR 49), T1.2 (PR 51), T1.3 (PR 55), D-15/D-17
(2026-12-02), D-21 staged (PR 58), T1.4 (PR 69). Next roadmap task: T1.5 (bind Compose ports to
loopback, F-22). D-21 applied (handover PR 70). Open owner items: the
`ws` High advisory and the Dependabot PRs 59-68 that target `main` (owner decides retarget,
close, or a lockfile patch task into `develop`; G1 needs zero High or a documented exception);
T1.7 key (D-22) before E-01 expires on 2027-03-01. Handover rules:
`.claude/skills/handover/SKILL.md`.

## Sessions 1 to 21

- Session 1-3 work merged into `develop` through PR 47 (merge commit `190d8b1`, 2026-11-30);
  branch `docs/modernization-assessment` deleted. Topic-branch pushes need no owner confirmation
  by D-19 (settings edit applied 2026-11-30); push with an explicit remote and branch. Edits after
  the last commit are listed in `progress.json` `branch.uncommitted`.
- Gate G0 approved by the owner on 2026-11-30 (session 3): ADR-0001..0005 and D-06 accepted. ADR-0006 (harness) accepted by the
  owner on 2026-11-30, built, accepted and active (see H-2). Git rules: `docs/git-governance.md`
  (agents push only to topic branches, no `git merge`, topic-branch pushes, PRs into `develop` and Auto-fix without asking (D-19); agents merge
  verified pull requests and clean up branches with the `merge-pr` skill, D-12).
- T1.1 merged into `develop` through PR 49 (merge commit `02d06d5`, 2026-12-01): Microsoft.* 8.0.34 and
  npm advisory fixes (lockfile only). ImageSharp stays 3.1.12 because 3.2.x needs a Six Labors
  license key for Release builds (D-20, exception E-01 until 2027-03-01, task T1.7). No product
  code, schema or CI file changed.
- T1.2 merged through PR 51 (merge commit `cb166e6`, 2026-12-01): image uploads decode only
  JPEG/PNG/GIF/WebP/BMP and must match their extension (interim mitigation for E-01).
- T1.3 merged through PR 55 (merge commit `44ecf05`, 2026-12-01): characterization tests in
  `tests/MessagingApp.Tests/Characterization/` (in-memory Mongo fake, recording SignalR fakes).
  12 skipped tests name their findings; the two F-05 tests must be rewired to the T3.3 SignalR
  seam before un-skipping. 232 passed / 12 skipped. Next: T1.4.
- Session 6 (2026-12-02): D-21 merged in staged form through PR 58 (merge commit `0b5876a`):
  the files were staged because `.claude/` is read-only inside the sandbox. D-21-APPLY: after
  several copies that did not reach this checkout, the owner had the agent type the exact `cp` into
  the owner's Terminal panel tab (owner's choice, outside the sandbox); the five `.claude/` targets
  match the staged files, hook tests 21/21 and guard tests 307/307 from `.claude/hooks`; committed
  with the handover PR 70 and the staging folder removed. The hook is active from the next session.
  T1.4 merged through PR 69 (merge commit `b968681`): `global.json` (10.0.100, latestFeature),
  `.nvmrc` 24, `engines`, GitHub Node 24, upload-artifact v6, new job "Report gates
  (non-blocking)", GitLab E2E SDK 10; choices in D-23. Context reached 249.6K after PR 69, so
  the session handed over (D-21 250K rule).
- Session 7 (2026-12-02): handover record verified (232 passed / 12 skipped). T1.5 merged
  through PR 72 (merge commit `ed94ef8`): Compose ports for SQL Server, MongoDB, Redis and MinIO
  bound to `127.0.0.1` (F-22); independent QA accept pass 2 at `f6d9665`; CI green. Context
  139.6K after the merge. All remaining Phase 1 work waits on the owner (T1.7 license key secret;
  ws advisory NPM-WS-2026-12 and Dependabot PRs 59-68), so the session handed over (D-21).
  Working note: `podman-compose` runs outside the sandbox as the first word of a command; the
  verifier sandbox has no podman (it parsed the Compose file with PyYAML instead).
- Session 7, continued: the owner stored the Six Labors key as GitHub Actions secret and GitLab
  CI variable `SIXLABORS_LICENSE_KEY` (D-22). T1.7 merged through PR 74 (merge commit
  `ac10b4a`): ImageSharp 3.2.1, E-01 closed, no NuGet advisories; key mapped to
  `SixLaborsLicenseKey` in the API csproj, passed to the backend and report jobs and as a
  Dockerfile build secret; QA accept pass 2 at `6e2f0e6`; CI Release build with the real key
  green. Agents never handle the key, so local Release builds fail; use Debug locally (owner
  proposal VERIFY-DEBUG-FALLBACK for the verify skill). Context 221.5K, so the session handed
  over. Only the `ws` advisory (NPM-WS-2026-12) blocks G1; it needs an owner decision.
- Session 7, end: the owner chose a lockfile-only patch for the `ws` advisory; NPM-WS-2026-12
  merged through PR 76 (merge commit `82567f8`): ws 7.5.14, `npm audit` 0 vulnerabilities, QA
  accept at `e926abd`, CI green. All Phase 1 tasks are done; next is the Gate G1 evidence
  check. Dependabot PRs 59-68 (target `main`) are untouched; PR 60 (ws) is now superseded on
  `develop`. Context 253.8K, so the session handed over.
- Session 8 (2026-12-03): handover record verified (232 passed / 12 skipped in Debug). Gate G1
  evidence on `develop` `22ae5df` (CI run 46925036950 plus local Debug verify) meets every
  criterion, so G1 is approved under D-24 (D-27). Dependabot PRs 59-68 closed, all covered on
  `develop` (D-28). verify skill gained the Debug fallback (VERIFY-DEBUG-FALLBACK, D-26); the
  Edit tool could write `.claude/skills/` although Bash cannot. Merged as PR 80 (merge commit
  `6472b8b`). Handed over at 169K context because the weekly plan usage reached 97%. Next:
  Phase 2, T2.1.
- Session 9 (2026-12-19, new device with Docker, not Podman): handover record verified (232 passed /
  12 skipped in Debug). On a fresh device every `dotnet` command needs `DOTNET_CLI_HOME` and
  `XDG_RUNTIME_DIR` under `$TMPDIR` in the sandbox (row in `docs/runbooks/LOCAL_VERIFICATION.md`).
  T2.1 merged through PR 84 (merge commit `fdf234f`): `docs/modernization/NET10_BREAKING_CHANGES.md`
  lists the required T2.2 edits; spike branch `chore/t2-1-net10-spike` (`e9ad6a2`) stays on origin,
  never merged. QA accept pass 2 at `40f18d1`; CI green. Handed over at 205K context because T2.2
  would cross 250K (D-21). Next: T2.2.
- Session 10 (2026-12-19): handover record verified (232 passed / 12 skipped in Debug). T2.2
  merged through PR 86 (merge commit `ff15613`): API `net10.0`, Microsoft.* 10.0.16, EF Core 10
  (Noop migration empty), Serilog 10, Swashbuckle 6.9.0 kept (D-29, follow-up SWASHBUCKLE-10),
  Bcl.Cryptography pin; Dockerfile `aspnet:10.0` as `$APP_UID` with a writable `App_Data`; both
  CIs on SDK 10 only. QA accept pass 2 at `35f4950`; CI (Release, E2E) green. The sandbox cannot
  reach the Docker socket, so the non-root container start and media upload wait for the G2
  Compose smoke. Spike branch deleted on origin. Context 168K after the merge. Next: T2.3.
- Session 10, continued (owner asked for T2.3): T2.3 merged through PR 88 (merge commit
  `88a07f8`): `Validators/FluentValidationActionFilter.cs` (global, Order -3000) runs the
  validators before `[ApiController]` builds its 400, replacing FluentValidation.AspNetCore;
  contract tests pin the auth 400 including explicit JSON nulls. QA pass 1 rejected a
  per-action version (null fields lost validator messages); pass 2 accept at `d00bd13`; CI green.
  Context 246K after the merge, so the session handed over (D-21). Next: T2.4, then G2 evidence
  (container and Compose smoke need Docker outside the sandbox).
- Session 11 (2026-12-19): handover record verified (242 passed / 12 skipped in Debug). T2.4
  merged through PR 90 (merge commit `badaa07`): Mvc.Testing 10.0.16, Test SDK 17.14.2, xunit
  kept; the `VSTEST_ARTIFACTS_DIRECTORY` notice is a sandbox effect (row in
  `docs/runbooks/LOCAL_VERIFICATION.md`), xunit v3 evaluated in `docs/modernization/UPGRADE_MATRIX.md`.
  QA accept at `c2e7ac0`; CI green. Context 157K after the merge. Next: Gate G2 evidence; its
  container build, Compose smoke and rollback rehearsal need Docker outside the sandbox, so the
  session handed over to wait for the owner (D-21).
- Session 11, continued: Gate G2 evidence (D-30). The owner built and ran `messaging-api:g2`
  (.NET 10, uid 1654) and the rollback image (.NET 8, from `9e30ba5`) outside the sandbox; the agent
  drove the Compose smoke in the built-in browser (open the SPA as `localhost:5173`, CORS refuses
  `127.0.0.1`). All G2 criteria hold; media files need a persistent volume (K-17). Context passed
  250K, so the session handed over with the evidence PR. The owner approved G2 on 2026-12-19 (D-30). Next: T3.1.
- Session 12 (2026-12-19): handover record verified (242 passed / 12 skipped in Debug; dotnet
  build needs `-p:EnableSourceControlManagerQueries=false` for the masked `.gitmodules`). PR 92
  (G2) merge recorded. T3.1 merged through PR 93 (merge commit `d0562e6`): `SendMessageRequest`
  without group/system fields and with a server-only `IsForwarded`; client message types limited;
  asset media must be owned by the sender and is stored as canonical `Deployment:PublicBaseUrl`
  URLs; gifs Giphy-only, stickers known; mentions member-only; internal
  `CreateSystemMessageAsync`; channel post 400 ProblemDetails (contract note in
  `FEATURE_MAP_AND_CONTRACTS.md` section 3). QA pass 1 rejected (foreign host through an owned
  asset path), pass 2 accept at `e257167`; CI green. Backlog AVATAR-ASSET-HOST (avatars use the
  same path-only check). Context 216K after the merge, so the session handed over (D-21). Next: T3.2.
- Session 13 (2026-12-19): handover record verified (271 passed / 9 skipped in Debug); merges of
  PRs 94-97 recorded. T3.2 merged through PR 98 (merge commit `9527d71`): multi-connection
  `ConnectionRegistry` (removal by exact connection ID), explicit `NameIdentifierUserIdProvider`,
  user-targeted events via `Clients.User`. The Redis presence store and two-node test were split
  into T3.2b (D-31, proposed for testability; approved by the owner 2026-12-19). QA accept at `5e4f8ed`,
  re-check at `27fc3a8`; CI green incl. E2E. Lessons: edit files with mixed CRLF/LF
  (`ChatHub.cs`, `Program.cs`) byte-preserving (Python `newline=''`); after a QA verdict only
  `evidence` entries in `progress.json` may change (`verdict_only.py`). Context 221K after the
  merge. The owner then reinstalls Debian: the next session is a new device
  (`docs/runbooks/NEW_DEVICE_SETUP.md`). Next: T3.2b.
- Session 14 (2026-12-22, same device after the Debian reinstall): handover record verified (279
  passed / 9 skipped in Debug). Toolchain: .NET SDK 10.0.405, Node 26.15.1, Docker 29.10.2, gh
  logged in; no Podman. Sandbox differences: a plain `git diff --stat` fails with
  `.env.example: unsupported file type` (the mask is a character device), so pass paths
  (`git diff --stat -- src tests docs`); `docker` reaches the daemon as the first word, but sandboxed
  commands cannot connect to a container's published port, so Redis tests run only in CI.
  T3.2b merged through PR 100 (merge commit `e76add0`): `RedisConnectionRegistry` shares presence
  between API nodes (90 s TTL, 30 s heartbeat); in-memory stays the default without Redis. QA
  accept at `045546d` and `7e709fe`; CI green with the 8 two-node tests on Redis (292 passed / 9
  skipped; locally 284 / 17). Backlog PRESENCE-FAILED-CONNECT (a failed `OnConnectedAsync` leaves
  the user online). Context 263K after the merge, so the session handed over (D-21). Next: T3.3.
- Session 15 (2026-12-22): handover record verified (284 / 17 in Debug). T3.3 merged
  through PR 102 (merge commit `a3ec4e1`): `ConversationGroupEvictor` takes a user's connections on
  every node out of the SignalR group when access is lost. QA reject at `ca313be`, accept at
  `d8b5f77`; CI green (317 passed / 7 skipped; locally 302 / 17). New finding F-34, High (backlog
  PENDING-MEMBER-ACCESS); backlog CHANNEL-SUBSCRIBER-JOIN. `gh pr create` needs a one-line command:
  put the body in a file and use `--body-file`. Context 273K after the merge, so the session handed
  over (D-21). Next: T3.4.
- Session 16 (2026-12-22): handover record verified (302 / 17 in Debug). F-34 fixed before T3.4 by
  owner decision (D-32), merged through PR 104 (merge commit `f8e5076`): `IsApproved` is now
  required for group access, sending, pushes, `JoinGroup` and Admin-role actions (rows from before
  the fix: PENDING-LEGACY-ROWS); a pending join still answers 200 with a reduced group
  (`isPendingApproval`). QA accept at `2c28687` and `8b1b644`; CI green (333 passed / 7
  skipped; locally 318 / 17). New backlog: UNBAN-BY-BANNED-ADMIN (confirmed), PENDING-LEGACY-ROWS,
  APPROVAL-NOTICE. Integration tests that send realtime events need
  `ConnectionStrings:RedisConnection` set to an empty string when they run without Redis. Context 310K after the merge, so the
  session handed over (D-21). Next: T3.4.
- Session 17 (2026-12-22): handover record verified (318 / 17 in Debug). UNBAN-BY-BANNED-ADMIN fixed
  before T3.4 by owner order (D-33), merged through PR 106 (merge commit `b4db65a`). T3.4 merged
  through PR 107 (merge commit `7282912`): `ReadReceiptResult` decides whether viewer/read events
  are sent, unread state is per user; residuals under F-06 in `AUDIT_FINDINGS.md`. QA accept at
  `76840f9` and `a75660e`; CI green (368 passed / 5 skipped; locally 353 / 15). New backlog:
  CHANNEL-BAN-SUBSCRIPTION, SCHEDULED-POST-AFTER-BAN. Working notes: `git rebase` is refused in the
  sandbox (the `.env.example` mask counts as an unstaged change), so branch from the updated
  `develop` before committing; to wait for CI run `gh event listen` in the background (each pull
  request push starts two runs). Context 349K after the merge, so the session handed over (D-21).
  Next: T3.5.
- Session 18 (2026-12-22): handover record verified (353 / 15 in Debug). T3.5 goes before backlog
  CHANNEL-BAN-SUBSCRIPTION by owner order (D-34) and is split into server, client and index parts.
  Server part merged through PR 109 (merge commit `6906d86`): hub sends return a `SendAck`, a retry
  with the same `tempId` returns the stored message. QA reject at `7038c86`, accept at `7b78105`; CI
  green; locally 369 passed / 13 skipped. Client part committed on `fix/t3-5-send-queue-client`:
  lint, types, 15 unit tests (`npm test`, Node test runner) and build pass; E2E, docs and QA are
  open. The index part waits for the owner. Working note: Chromium cannot start in the sandbox, so
  E2E runs only in CI; a push to a `fix/` branch starts it without a pull request. Context 364K after
  the merge, so the session handed over (D-21). Next: finish T3.5.
- Session 19 (2026-12-22): handover record verified (369 / 13 in Debug). T3.5 client part merged
  through PR 110 (merge commit `1417afe`): every send waits in a stored queue for its own `SendAck`,
  with bounded retries and reconnects. QA reject at `d888809` (a full disk lost messages; the
  connection banner was hidden without an open conversation), accept at `5f8ff1f`; CI green, 25 E2E
  tests. New backlog SESSION-USER-MISMATCH. Working notes: run QA and push CI before opening the pull
  request; wait for CI with `gh event listen --event com.github.pull_request.check_suite.status.changed.v1
  --count 2`; `web/src/services/api.ts` has mixed CRLF/LF; the `verify` skill does not list `npm test`
  yet (the runbook does), and the sandbox cannot write `.claude/skills/`. Context 259K after the
  merge.
- Session 19, continued: the owner chose to create the T3.5 index at API startup (D-35). Merged through
  PR 111 (merge commit `8c1fe89`), so T3.5 is complete. QA reject at `402efd4` (the new test class used
  the MongoDB driver before the Guid serializer was registered), accept at `f34dc45`; CI green (387
  passed / 3 skipped; locally 369 / 16). The CI backend job now has a MongoDB service; tests marked
  `MongoFact` run only there. Context 343K after the merge, so the session handed over (D-21). Next:
  CHANNEL-BAN-SUBSCRIPTION.
- Session 20 (2026-12-22): handover record verified (369 / 16 in Debug). CHANNEL-BAN-SUBSCRIPTION merged
  through PR 112 (merge commit `4622a74`): F-35 was confirmed by failing tests; a ban now overrides,
  removes and blocks a channel subscription. QA accept at `908ae52` and `d32acee`; CI green; 375 / 16
  locally. New backlog CHANNEL-MEMBER-UNSUBSCRIBE and BANNED-LEGACY-ROWS. The owner asked why context
  fills early: measured in `progress.json` `evidence.session20.contextInvestigation`, proposal
  RECORDS-SIZE. Read `progress.json` by key with `jq`, not whole. Context 199K after the merge; T3.6
  would cross 250K, so the session handed over (D-21).
- Session 20, continued: the owner asked for an audit of context use and handoff
  (`docs/harness/CONTEXT_HANDOFF_AUDIT.md`, proposal, no implementation changed) and put this work before
  T3.6 (D-36). Phases 1 to 3 are approved (D-37). Context about 293K. Next: CONTEXT-HANDOFF, then T3.6. Branch
  `fix/t3-6-rate-limits` holds only the first session 20 handover record, which is also on
  `chore/context-handoff`; branch T3.6 from `develop` again.
- Session 6 findings for the owner: `npm audit --omit=dev` now reports 1 High (`ws` 7.5.13,
  GHSA-37g9-w4hg-h9qr, new since 2026-12-01; backlog NPM-WS-2026-12). Dependabot (security
  updates on since D-17) opened PRs 59-68 against `main`, not `develop`; PR 60 is the `ws` fix.
  Agents did not touch them.
- 2026-12-02 (owner instruction): D-15/D-17 applied and read back with `gh`: ruleset
  `protect-main-develop` (id 28564515) on `main` and `develop`, merge commits only, Dependabot
  alerts and security updates, secret scanning and push protection on. K-13/K-15/K-16 closed.
  Non-provider patterns and validity checks stay disabled (not available for this user-owned
  repository). merge-pr gate 5 still says protection is off; update it with D-21.
- Owner decisions 2026-12-02: D-21 accepted and the agent implements it; T1.7 path is the license
  key (D-22), which the owner obtains and stores as a CI secret.
- Session 5 working note: `gh` runs outside the sandbox only when the whole command is a plain
  `gh ...` call; with a heredoc (`--input -`) or a pipe (`| head`) it ran inside the sandbox and
  failed reading `~/.config/gh/hosts.yml` (2026-12-02). Use `-f`/`--input <file>` and `--jq`.
- Session 5 working note: `git push origin <branch>` runs outside the sandbox only as the first
  word of the command (a `cd ... &&` prefix makes it fail on the gh credential config).
- Session 4 working notes: `gh` runs outside the sandbox only as the first word of its own
  command (in a compound command it fails reading `~/.config/gh/hosts.yml`). GitHub event
  subscriptions (`gh event listen`) are not enabled for this account (HTTP 403); wait for CI with
  `gh run watch <run-id> --exit-status` in the background. The verifier subagent cannot run `gh`
  (CI facts rest on the author's evidence). `dotnet format` crashes opening the MSBuild workspace
  inside the sandbox.
- `.claude/settings.json` (project) is active: template deny/ask, deny `git merge`, ask every
  `git push`, the guard hook, and a sandbox with GitHub/npm plus the section 3 domains, local binding and cache paths. The owner excluded
  `gh`, `podman` and `podman-compose` from the sandbox (run them as the first word of a command,
  without `cd ... &&`). The owner applied the section 3 widening of
  `docs/harness/CLAUDE_CODE_SETTINGS.md` on 2026-11-30 (session 3); NuGet, scanners and caches
  work, with the sandbox variants in `docs/runbooks/LOCAL_VERIFICATION.md` (`-m:1`, SourceLink
  off, per-project vulnerable listing). glab still fails in the sandbox (keyring over D-Bus).
- GitHub branch protection on `main`/`develop` (historical): not enabled when checked on 2026-11-30
  and 2026-12-01; D-15/D-17 were applied and read back on 2026-12-02 (ruleset 28564515, see the
  2026-12-02 bullet below).
- Owner-provided `claude-setting-setup/` deleted 2026-11-30 after owner confirmation (guidance kept
  in `docs/harness/CLAUDE_CODE_SETTINGS.md`). Section 3 widening approved and applied by the owner (session 3).
  User tier not changed (D-10).
- Podman images `localhost/messaging-api:h1` and `localhost/messaging-web:h1` kept locally;
  no containers or volumes from session 2 remain.
- Inside the Claude Code sandbox, `git status` shows phantom entries (`.env.example` as
  modified; `.bashrc`, `.idea`, `.mcp.json` and other dotfiles as untracked). They are the
  sandbox's masks (a character device or an empty read-only file), not changes; `git status` before the sandbox was enabled
  listed none of them.

Verified environment facts (2026-11-30, session 2; details in
`BASELINE_2026-11-30.md` "Environment update"):

| Tool | Version | Notes |
| --- | --- | --- |
| Podman / podman-compose | 5.4.2 / 1.3.0 | Rootless; Docker not installed. Short names other than `node` do not resolve (F-32) |
| gitleaks | 8.30.1 | |
| trivy | 0.76.2 | |
| semgrep | 1.187.0 | |
| osv-scanner | 2.7.1 | |
| gh | 2.106.0 | Authenticated to github.com; read-only use only |
| glab | 1.130.0 | Authenticated to gitlab.com; read-only use only |
| Playwright | 1.61.1 | Chromium headless shell installed in `~/.cache/ms-playwright` |
| .NET SDK | 10.0.404 | No .NET 8 SDK/runtime on the host; the API image provides runtime 8.0.34 |
| Node / npm | 26.13.1 / 11.20.0 | |
- Session 21 (2026-12-22): handover record verified (checker PASS, Stop hook tests 21/21). The audit's
  figures were recomputed and hold; three corrections to phases 1 and 2 are in its section 10.
  CONTEXT-HANDOFF phase 1: thresholds and checklist only in the `handover` skill, prompt template
  separates instructions from the finish condition, testing frequency rule in the `verify` skill.
  Merged through PR 113 (merge commit `1f9230f`): QA reject on pass 1 (the rule "check usage
  regularly" was lost, restored), accept on pass 2 at `65e6a77`; CI green (run 51085800964).
  Context 200.0K after the merge; one more loop would cross 250K, so the session handed over.
  Next: phase 2 (validators; the owner applies the script; plus the two text rules of D-38) on
  `chore/context-handoff-validators`.
- Session 22 (2026-12-22): handover record verified (checker PASS, Stop hook tests 21/21).
  CONTEXT-HANDOFF phase 2: `check_handover.py` compares the record with git, the prompt and the session
  (28 test cases beside it, applied by the owner); `currentTask.phase` has fixed values; the `handover`
  skill has the readings and the budget check of D-38. Merged through PR 114 (merge commit `bdff240`):
  QA accept on pass 1 at `1a5b74a` with five non-blocking corrections, now criteria of phase 3; CI
  green (run 51090526571). Context 180.4K after the merge. Next: phase 3 (records) on
  `chore/context-handoff-records`, then T3.6.
- Session 23 (2026-12-22): handover record verified (checker PASS, 28/28). CONTEXT-HANDOFF phase 3: closed
  records moved unchanged to `docs/history/`, checked by `scripts/check_records_archive.py`; the phase 2
  review corrections are applied (checker 32/32, scripts applied by the owner). Merged through PR 115
  (merge commit `39a497e`): QA accept at `8b7fadc`, and at `75ebabd` after four corrections; CI green (run
  51095811461); 375 / 16 locally. New backlog NPM-SEMVER-2026-12. Context 235.3K after the merge; one more
  loop could cross 300K, so the session handed over. Next: T3.6 on `fix/t3-6-abuse-controls`.
- Session 24 (2026-12-22): handover record verified (checker PASS, 375 / 16). T3.6 split into four parts
  (D-39). Part (a) merged through PR 116 (merge commit `44a6d77`): five OTP attempts per email, 60 s
  resend cooldown, client IP only from `Deployment:TrustedProxies`. QA reject at `bd20c1f` (a failed
  delivery allowed unlimited budgets), accept at `4441533`; CI green (run 51101008660); 404 / 18 locally.
  The owner decided to remove `verify-otp` (D-40). Context 266.9K after the merge, so the session handed
  over. Next: T3.6 part (d) on `fix/t3-6-remove-verify-otp`.
- Session 25 (2026-12-22): handover record verified (checker PASS, 404 / 18). T3.6 part (d) merged through
  PR 117 (merge commit `9e4783a`): `verify-otp` and `RefreshTokenRequest` removed, and a throwing email sender
  leaves no usable code; QA accept at `886b2f3`. Part (b) merged through PR 118 (merge commit `d435713`):
  `HubGuardFilter` limits every hub call per user and validates its arguments (D-41, accepted by the
  owner). QA reject at `fbf0141` (the web client's repeated `JoinGroup` calls shared the limit of edits), accept
  at `361ee76`; CI green on both heads; 453 / 17 locally. New backlog HUB-ERRORS-IN-WEB. Context 277.6K after
  the merge, so the session handed over. Next: T3.6 part (c) on `fix/t3-6-redis-ip-limits`.
- Session 26 (2026-12-23): handover record verified (checker PASS, 453 / 17). T3.6 part (c) merged through
  PR 119 (merge commit `6667e44`): `IpRateLimitMiddleware` shares the IP limits through Redis and
  AspNetCoreRateLimit is gone (D-42); T3.6 is done. QA reject at `4ad5a61` (a limit that is not a number
  dropped its rule silently), accept at `1a5cae8` and `5ffd5b6`; CI green; 482 / 18 locally. Context 245.5K
  after the merge; one more loop could cross 300K, so the session handed over. Next: T3.7 on
  `fix/t3-7-refresh-tokens`.
- Session 27 (2026-12-23): handover record verified (checker PASS, 482 / 18). T3.7 merged through PR 120
  (merge commit `35ebac9`): refresh tokens are stored as SHA-256 digests (the migration converted the old
  ones), one of several simultaneous refreshes wins, reuse and logout revoke the family, an hourly job
  deletes expired rows (D-44). The CI backend job now has SQL Server (`SqlFact`). QA accept at `52e42df`
  with four small corrections and at `7904de6`; 490 / 23 locally, 516 / 2 in CI. One CI run failed in an older
  timing test and passed when run again; its tolerance is fixed on the next branch. New backlog
  REVOKE-OLD-FAMILY-ON-LOGIN. Context 230.6K after the merge, so the session handed over. Next: T3.8 on
  `fix/t3-8-public-user-dtos`.
- Session 28 (2026-12-23): handover record verified (checker PASS, 490 / 23). T3.8 merged through PR 121
  (merge commit `da7685d`): `PublicUserDto` without email and phone for search, other profiles and
  conversations; search matches a display name or a whole email; `GET /api/users/{id}` hides last seen when turned
  off (D-45). QA accept at `1c4fd0c` in one pass; its two small code corrections are backlog
  USER-SEARCH-POLISH. CI green; 494 / 23 locally. Context 212.8K after the merge and about 105K per loop, so the
  session handed over. Afterwards, at the owner's request: T3.8 checked on real SQL Server, MongoDB and Redis in Docker
  (520 / 2) and in the browser, and D-46 to D-48 decided; 269.0K. Next: T3.9 on `fix/t3-9-edge-security`.
- Session 29 (2026-12-23): handover record verified (checker PASS, 494 / 23). T3.9 merged through PR 122
  (merge commit `46d5edf`): `X-Forwarded-Proto` counts only from `Deployment:TrustedProxies`, so the refresh cookie is
  Secure and SameSite=None behind TLS, and HSTS is sent outside Development (D-50). QA accept at `5f06020`, and at
  `91c7741` with its four small notes applied; checked live in Docker in Development and Staging. CI green; 505 / 23
  locally. Context 182.6K after the merge and about 72K per loop; another loop and its handover could pass 300K, so the
  session handed over. Next: REVOKE-OLD-FAMILY-ON-LOGIN on `fix/revoke-old-family-on-login`.
- Session 30 (2026-12-23): handover record verified (checker PASS, 505 / 23). REVOKE-OLD-FAMILY-ON-LOGIN merged through
  PR 123 (merge commit `805b62e`): a successful login or register revokes the session of the refresh cookie it replaces
  (D-51). SESSION-USER-MISMATCH with SIGN-IN-REFRESH-LOCK merged through PR 124 (merge commit `2c5ed4e`): a page whose session
  belongs to another user goes to `/login` at once, and sign-in takes the refresh lock (D-52). QA accepted both; its notes are
  applied. CI green; 511 / 23 and 25 web tests locally. Context 222.3K after the merge and about 55K per loop, so another loop and
  its handover could pass 300K. Next: T3.10 with HUB-ERRORS-IN-WEB on `fix/t3-10-forward-reactions`.
- Session 31 (2026-12-23): handover record verified (checker PASS, 511 / 23). T3.10 with HUB-ERRORS-IN-WEB merged through
  PR 125 (merge commit `efb9571`; D-54): one forward command and fan-out (`MessageDeliveryService`), atomic reactions, push to
  channel subscribers, and refused hub commands shown in the web client. QA rejected once (after a partial failure every target
  was reported as refused), then accepted at `eb22dc6`. CI green with 552 backend tests; locally 525 / 22 and 29 web tests.
  Context 315.8K after the merge: the loop took about 208K, much of it from reading whole files. Read by line range.
  Next: SCHEDULED-POST-AFTER-BAN on `fix/scheduled-post-after-ban`.
- Session 32 (2026-12-23): handover record verified (checker PASS, 525 / 22). SCHEDULED-POST-AFTER-BAN merged through PR 126
  (merge commit `1b69523`; D-55) and SCHEDULED-POST-AUTHOR-ROLE through PR 127 (merge commit `bbb00de`; D-56, owner): a scheduled
  post is canceled and stays hidden unless its author is an approved owner or administrator who is not banned when it is due.
  QA accepted both; its notes are applied, and one became SCHEDULED-POST-DELETED-CHANNEL in the backlog. CI green; 531 / 22 locally.
  The owner also ran the Release build and tests of PR 126 locally with the license file: 528 / 22. Context 242.6K after the
  second merge, so the session handed over. Next: BANNED-LEGACY-ROWS on `fix/legacy-member-rows`.
- Session 33 (2026-12-26): handover record verified (checker PASS, 531 / 22). BANNED-LEGACY-ROWS with PENDING-LEGACY-ROWS merged
  through PR 129 (merge commit `e2beff2`; D-57): a group or channel conversation row counts only for an approved member or
  subscriber who is not banned. QA rejected once (a rejected pending member got access back), then accepted at `093f3fa`.
  CI green; 544 / 23 locally, SQL Server tests also run in Docker. New backlog: REJOIN-AFTER-REJECT.
  At the owner's request axios 1.22.0 was merged through Dependabot PR 128 (merge commit `8a5812d`).
  Context 220.9K after the merge, about 100K for the loop, so the session handed over.
  Next: CHANNEL-MEMBER-UNSUBSCRIBE on `fix/channel-member-unsubscribe`.
