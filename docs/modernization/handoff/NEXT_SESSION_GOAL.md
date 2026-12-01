/goal Continue the Social-development modernization as session 6. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only when a task needs them.
2. Run git status / branch / log. Session 5 merged T1.3 (PR 55, merge commit 44ecf05). It ended on branch chore/handover-session-5 (from develop@44ecf05; all work committed, branch.uncommitted empty; PR 55 merge record and this handover); check with gh pr list whether its PR is merged. If it is still open, finish it with the merge-pr skill first. Do not reset, clean, stash-drop or overwrite anything. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command.
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests, recorded 232 passed / 12 skipped).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md "Inside the Claude Code sandbox" (dotnet -m:1 and -p:EnableSourceControlManagerQueries=false, per-project vulnerable listing) and HANDOFF.md section 2 (gh and git push only as the first word of a command, CI wait with gh run watch, verifier cannot run gh). Masked hidden files (.env.example, .bashrc, .idea and similar) are not edits.

GOAL
Roadmap T1.4 (docs/modernization/ROADMAP.md Phase 1 table; F-18 and F-25 in docs/modernization/AUDIT_FINDINGS.md; docs/adr/0005-quality-and-security-gates.md; docs/modernization/TEST_STRATEGY_AND_QUALITY_GATES.md section 3): CI gates in report mode, pinned toolchains (new SDK and Node version pin files, engines), GitHub Node 20 to 24. On a new topic branch from develop: plan in progress.json currentTask.plan -> implement -> verify skill -> independent QA (verifier agent, qa-review skill; second pass after corrections) -> PR into develop -> merge-pr skill -> record the merge in progress.json. Before starting, read back branch protection and GitHub security features with gh (D-15, D-17) and close K-13/K-15/K-16 only if they are on.

OPEN OWNER DECISIONS (ask; do not decide)
- D-15/D-17: branch protection with required checks on main and develop, squash/rebase merges off, Dependabot security updates and secret scanning on. Still off on 2026-12-01 (sessions 4 and 5).
- T1.7: Six Labors license key or ImageSharp replacement; exception E-01 in docs/modernization/RISK_DECISION_LOG.md expires 2027-03-01.
- D-21: handover enforcement, docs/harness/HANDOVER_TRIGGER_PROPOSAL.md; the owner applies it.
- D-07 (keep SQL Server, MongoDB, Redis) is still Proposed; ask only when a task depends on it.

GUARDRAILS
- Gate G0 approved; Phase 1 tasks only. T1.4 changes CI and toolchain files only: no product code, no dependency bump beyond the pins it names, no schema change, no formatter run. New gates start in report mode (non-blocking). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; report type and location only. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Watch context use (get_usage after every merge). At 300K tokens stop starting new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md).

DONE WHEN
T1.4 meets its ROADMAP row: CI runs the report-mode gates and pinned toolchains on GitHub (and GitLab CI where present), existing checks stay green (build, 232 tests, lint, type-check, web build, E2E in CI). It has an independent QA accept on the PR head, is merged with merge-pr, and progress.json reflects evidence and the next task.
