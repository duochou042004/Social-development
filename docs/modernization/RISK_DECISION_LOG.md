# Risk and Decision Log

> Append-only. Newest entries at the bottom of each table. Dates are absolute.

## Decisions

| ID | Date | Decision | Status | Owner | Reference |
| --- | --- | --- | --- | --- | --- |
| D-01 | 2026-11-30 | Modernize incrementally (targeted fixes, then staged refactor); no rewrite | Accepted by the owner 2026-11-30 (session 3, Gate G0) | Repository owner | ADR-0001 |
| D-02 | 2026-11-30 | Target .NET 10 LTS; skip .NET 9 and .NET 11 STS | Accepted by the owner 2026-11-30 (session 3, Gate G0) | Repository owner | ADR-0002 |
| D-03 | 2026-11-30 | Acknowledged idempotent message sends using `TempId` as the key | Accepted by the owner 2026-11-30 (session 3, Gate G0) | Repository owner | ADR-0003 |
| D-04 | 2026-11-30 | User/group routing with Redis-backed presence | Accepted by the owner 2026-11-30 (session 3, Gate G0) | Repository owner | ADR-0004 |
| D-05 | 2026-11-30 | CI gates introduced in report mode, then blocking | Accepted by the owner 2026-11-30 (session 3, Gate G0) | Repository owner | ADR-0005 |
| D-06 | 2026-11-30 | First implementation task is T1.1 (patch-level security update on .NET 8) before the .NET 10 migration | Accepted by the owner 2026-11-30 (session 3, Gate G0) | Repository owner | ROADMAP |
| D-07 | 2026-11-30 | Keep SQL Server + MongoDB + Redis; no data store consolidation | Proposed | Repository owner | STRATEGY |
| D-08 | 2026-11-30 | Assessment artifacts committed on branch `docs/modernization-assessment`, merged via PR to `develop` (existing workflow); no change to branching/release model is imposed | Accepted by the owner 2026-11-30 (session 3): commit the branch; each push and the PR into `develop` ask the owner separately | Repository owner | AGENTS.md |
| D-09 | 2026-11-30 | Harness-to-harness quality workflow: fixed harness contract, read-only independent verifier, handover as HoH, hooks only for hard blocks | Accepted by the owner 2026-11-30 (session 2); built (H-2); hook accepted by the owner with documented limits and registered 2026-11-30 (D-11) | Repository owner | ADR-0006, docs/harness/README.md |
| D-10 | 2026-11-30 | Claude Code settings: project `.claude/settings.json` with template deny/ask verbatim and a stricter sandbox (no `docker *` exclusion; GitHub/npm domains only); user-tier template, project widening list and project-specific denies left to the owner; `claude-setting-setup/` deleted only after owner confirmation | Project file applied; project denies, push ask, hook registration and gh/podman sandbox exclusions decided 2026-11-30 (D-11). Session 3 (2026-11-30): owner approved all of CLAUDE_CODE_SETTINGS.md section 3 and applied it to `.claude/settings.json` verbatim; verified with real commands (sandbox variants in LOCAL_VERIFICATION.md; glab still blocked by the D-Bus keyring); user-tier diff (section 4) not applied by owner decision; owner confirmed the settings and `claude-setting-setup/` was deleted | Repository owner | docs/harness/CLAUDE_CODE_SETTINGS.md |
| D-11 | 2026-11-30 | Git governance aligned with the owner's eng-lms reference: agents push only to topic branches, never to `main`/`master`/`develop` or tags; no `git merge`; every push asks the owner; GitLab mirror exception for exact `origin/<branch>`; guard hook accepted with documented limits and registered; hook tasks accepted on a realistic command suite rather than full shell parsing; GitHub branch protection is the server-side guarantee once the owner enables it (not enabled on `main`/`develop` when checked 2026-11-30) | Accepted by the owner 2026-11-30 | Repository owner | docs/git-governance.md, docs/harness/README.md sections 5, 6, 8 |
| D-12 | 2026-11-30 | Agents merge verified pull requests and clean up: merge with `gh pr merge --merge --delete-branch --match-head-commit` only when all gates hold (green CI, fresh independent QA accept for the reviewed head, up to date, records updated, roadmap gate allows, `main` only for release/hotfix with recorded owner approval); then switch to the base, `git pull --ff-only`, `git branch -d`, and report to the owner. `gh pr merge` stays allowed; replaces the manual owner merge | Accepted by the owner 2026-11-30 | Repository owner | docs/git-governance.md section 3, .claude/skills/merge-pr/SKILL.md |
| D-13 | 2026-11-30 | The guard hook refuses approvals by agents, because agents run `gh` as the owner's account (`duochou042004`): `gh pr review --approve`, approving reviews through `gh api`, and `RELEASE-APPROVED` in anything a `gh` write command sends (arguments, field values, body or input files, stdin; unreadable files refused) | Accepted by the owner 2026-11-30 | Repository owner | docs/git-governance.md section 4, docs/harness/README.md sections 5 and 8 |
| D-14 | 2026-11-30 | The guard hook refuses commands that print the owner's GitHub token (`gh auth token`, `gh auth status --show-token`, `gh auth git-credential`, `gh config get` of a token, `git credential fill`), because `gh` runs outside the sandbox | Accepted by the owner 2026-11-30 | Repository owner | docs/harness/README.md sections 5 and 8 |
| D-15 | 2026-11-30 | GitHub branch protection on `main` and `develop` with required status checks, and squash and rebase merges disabled so only merge commits remain (matches D-12) | Accepted by the owner 2026-11-30 (session 3); the owner enables it in GitHub settings; agents re-check with `gh` and close K-13/K-15 only after reading it back | Repository owner | docs/git-governance.md section 7 |
| D-16 | 2026-11-30 | Remote branch `preventive` (same commit as `develop` when compared 2026-11-30: 0 ahead, 0 behind) stays where it is; agents take no action on it | Accepted by the owner 2026-11-30 (session 3) | Repository owner | docs/git-governance.md |
| D-17 | 2026-11-30 | Enable Dependabot alerts and security updates, secret scanning and push protection on the public repository (F-30) | Accepted by the owner 2026-11-30 (session 3); the owner enables them; agents re-check with `gh` | Repository owner | AUDIT_FINDINGS.md F-30 |
| D-18 | 2026-11-30 | Leaked Brevo key (F-29, K-07): the owner reports the key was deleted earlier and the Brevo dashboard has zero active API keys; no Brevo log review and no GitHub Support purge of `refs/pull/2/head` will be done; residual exposure of a revoked value is accepted | Accepted by the owner 2026-11-30 (session 3); owner statement, not verifiable by agents | Repository owner | K-07, K-12, T1.6 |

## Open risks

| ID | Date | Risk | Likelihood | Impact | Mitigation | Owner | Status |
| --- | --- | --- | --- | --- | --- | --- | --- |
| K-01 | 2026-11-30 | Running on unsupported .NET 8 after 2026-11-10 | Certain | High | T1.1 then Phase 2 | Owner | Open |
| K-02 | 2026-11-30 | Crafted image upload crashes or compromises API (ImageSharp) | Medium | High | T1.1, T1.2 | Owner | Open |
| K-03 | 2026-11-30 | OTP brute force if deployed without a header-overwriting proxy | Medium (deployment-dependent) | High | Deploy only behind a proxy that sets `X-Real-IP`; T3.6 | Owner | Open |
| K-04 | 2026-11-30 | Removed members read new group messages while connected | High | High | T3.2, T3.3 | Owner | Open |
| K-05 | 2026-11-30 | Tests run on .NET 10 while Production runs .NET 8 | Certain | Medium | Phase 2 | Owner | Open |
| K-06 | 2026-11-30 | E2E and provider behavior not re-verified in this assessment (no Docker) | n/a | Medium | Rely on CI E2E for G1; add local runbook | Owner | Closed 2026-11-30 (session 2: E2E 20/20 with Podman; provider paths MinIO/ClamAV still unexercised) |
| K-07 | 2026-11-30 | Historical Brevo key exposure; rotation unconfirmed | Unknown | High if not rotated | Owner confirms rotation (T1.6) | Owner | Closed 2026-11-30: owner reports the key deleted, zero active Brevo keys (D-18) |
| K-08 | 2026-11-30 | Redis 7.2 lifecycle and license status not verified | Unknown | Medium | Decide in Phase 4 | Owner | Open |
| K-09 | 2026-11-30 | MongoDB 7.0 EOL 2027-08-31 | Certain | Medium | Phase 4 upgrade with backup/restore drill | Owner | Open |
| K-10 | 2026-11-30 | Refactoring regressions in large files | Medium | Medium | Characterization tests first (T1.3), small slices | Owner | Open |
| K-11 | 2026-11-30 | ImageSharp license terms for this project's use not verified | Unknown | Medium | Owner reviews the license linked on NuGet | Owner | Open |
| K-12 | 2026-11-30 | Brevo key still publicly downloadable from GitHub `refs/pull/2/head` (F-29); updates K-07 from "historical" to "currently exposed" | High (public repo) | High | Owner rotates key, checks Brevo logs, asks GitHub Support to purge the PR ref; enable secret scanning + push protection | Owner | Mitigated/accepted 2026-11-30 (D-18): key deleted, zero active Brevo keys (owner statement); log review and purge declined; revoked value remains in the PR ref |
| K-13 | 2026-11-30 | No branch protection or GitHub security features on a public repo (F-30) | Medium | High | Owner enables protection on `main`/`develop`, Dependabot alerts, secret scanning; local agent hook blocks pushes (H-2) | Owner | Open: owner decided to enable (D-15, D-17); close after `gh` read-back |
| K-14 | 2026-11-30 | Web image on end-of-support Alpine 3.21 with Critical/High OS advisories (F-31) | Medium | High | Supported, digest-pinned nginx base (T1.4); `trivy image` in CI report mode | Owner | Open |
| K-15 | 2026-11-30 | An agent merges a pull request whose gate check was wrong (agent-run merge, D-12) while GitHub has no branch protection | Low | High | merge-pr gates, independent QA with `headSha`, `--match-head-commit`; owner enables branch protection with required status checks (F-30) so GitHub refuses failing merges | Owner | Open |

## Accepted exceptions (dependency gates)

None yet. Format: advisory ID, package, reason not exploitable, owner, expiry date (max 90 days).
