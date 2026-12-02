/goal Continue the Social-development modernization as session 8. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only as needed.
2. Run git status / branch / log. Session 7 merged T1.5 (PR 72, ed94ef8); its merge record and handover are on branch chore/record-pr-72-merge-handover-7. Start on develop; check with gh pr list that this PR is merged; if still open, finish it with the merge-pr skill first (independent QA on its head). Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests, recorded 232 passed / 12 skipped).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md and HANDOFF.md section 2 (gh, git push, podman-compose only as the first word of a command; gh without pipes or heredocs; verifier cannot run gh or podman). Masked hidden files (.env.example, .bashrc, .idea) are not edits.

GOAL
1. Ask the owner first: has the Six Labors license key been stored as a CI secret (name only)? If yes: roadmap T1.7 (docs/modernization/ROADMAP.md Phase 1 table; D-20, D-22, E-01 in docs/modernization/RISK_DECISION_LOG.md): ImageSharp 3.2.x with the key wired into local, CI and image builds. Loop: plan in progress.json -> implement -> verify skill -> independent QA (verifier agent, qa-review skill; second pass after corrections) -> PR into develop -> merge-pr -> merge record.
2. If not, ask the owner to decide on the ws advisory (progress.json backlog NPM-WS-2026-12) and Dependabot PRs 59-68; do only what they decide, otherwise hand over without product work.
3. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record. Never write .claude/ yourself.

OPEN OWNER DECISIONS
- T1.7 (D-22): the owner obtains a Six Labors license key and adds it as a CI secret; agents never handle the value. E-01 expires 2027-03-01.
- ws High advisory GHSA-37g9-w4hg-h9qr (NPM-WS-2026-12) and Dependabot PRs 59-68 targeting main: retarget, close, or a lockfile patch task into develop. G1 needs zero High or a documented exception.
- D-07 (keep SQL Server, MongoDB, Redis) still Proposed; ask only if a task depends on it.

GUARDRAILS
- Gate G0 approved; Phase 1 tasks only. No unrelated product code, no bulk dependency upgrade, no schema change. Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands (never compose down -v). Never print secret values; report type and location only. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval; do not merge or edit the Dependabot PRs unless the owner says so.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
T1.7 meets its ROADMAP row (ImageSharp 3.2.x, no ImageSharp High advisory in dotnet list --vulnerable, Release build with the key in CI) with all existing checks green (local and CI), has an independent QA accept on its PR head, is merged with merge-pr, and progress.json reflects evidence and the next task. Without the key: done when owner decisions are recorded and the session handed over.
