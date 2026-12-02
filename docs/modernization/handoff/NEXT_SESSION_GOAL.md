/goal Continue the Social-development modernization as session 7. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only when a task needs them.
2. Run git status / branch / log. Session 6 merged D-21 in staged form (PR 58) and T1.4 (PR 69), then wrote this handover on branch chore/handover-session-6 (from develop@b968681; all committed, branch.uncommitted empty). Check with gh pr list whether its PR is merged; if still open, finish it with the merge-pr skill first (independent QA on its head). Do not reset, clean, stash-drop or overwrite anything. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests, recorded 232 passed / 12 skipped).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md "Inside the Claude Code sandbox" and HANDOFF.md section 2 (gh and git push only as the first word of a command, gh without pipes, redirects or heredocs, CI wait with gh run watch in the background, verifier cannot run gh). Masked hidden files (.env.example, .bashrc, .idea and similar) are not edits.

GOAL
1. Roadmap T1.5 (docs/modernization/ROADMAP.md Phase 1 table; F-22 in docs/modernization/AUDIT_FINDINGS.md): bind Compose ports to loopback. Loop: plan in progress.json -> implement -> verify skill -> independent QA (verifier agent, qa-review skill; second pass after corrections) -> PR into develop -> merge-pr -> merge record.
2. D-21-APPLY once the owner says the files in docs/harness/d21-staging/ are copied into .claude/ (README there): run the copied hook tests (test_handover_stop_check.py in .claude/hooks/), check git diff against the README table, commit the five targets, remove the staging folder, PR, QA, merge-pr. Never write .claude/ yourself.

OPEN OWNER DECISIONS
- D-21-APPLY: the owner copies the staged files (command in docs/harness/d21-staging/README.md).
- ws High advisory GHSA-37g9-w4hg-h9qr (progress.json backlog NPM-WS-2026-12) and Dependabot PRs 59-68, which target main, not develop: the owner decides (retarget, close, or a lockfile patch task into develop). G1 needs zero High or a documented exception.
- T1.7 (D-22): the owner obtains a Six Labors license key and adds it as a CI secret; agents never handle the value. E-01 expires 2027-03-01.
- D-07 (keep SQL Server, MongoDB, Redis) still Proposed; ask only if a task depends on it.

GUARDRAILS
- Gate G0 approved; Phase 1 tasks only. T1.5 changes Compose and its docs only: no product code, no dependency bump, no schema change. Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands (never compose down -v). Never print secret values; report type and location only. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval; do not merge or edit the Dependabot PRs.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md).

DONE WHEN
T1.5 meets its ROADMAP row with existing checks green (build, 232 tests, lint, type-check, web build, E2E and report job in CI), has an independent QA accept on its PR head, is merged with merge-pr, and progress.json reflects evidence and the next task. D-21-APPLY is merged if the owner has copied the files.
