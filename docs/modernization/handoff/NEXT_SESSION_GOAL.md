/goal Continue the Social-development modernization as session 4. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only when a task needs them.
2. Run git status / branch / log. Session 1-3 work is merged into develop (PR 47, merge commit 190d8b1). Session 3 ended on branch chore/record-pr-47-merge (merge report and this handover); check with gh pr list whether its PR is merged. If it is still open, finish it with the merge-pr skill first. Do not reset, clean, stash-drop or overwrite anything. Commit and push topic branches per D-19 (docs/git-governance.md); push with an explicit remote and branch (git push origin <branch>).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (python3 -I .claude/hooks/test_guard_bash.py, recorded 307/307).
4. Sandbox: dotnet needs -m:1 and -p:EnableSourceControlManagerQueries=false, list --vulnerable runs per project, glab is blocked (docs/runbooks/LOCAL_VERIFICATION.md "Inside the Claude Code sandbox"). Masked hidden files (.env.example, .bashrc, .idea and similar) are not edits.

GOAL
Roadmap T1.1 (docs/modernization/ROADMAP.md "First safe task") as the harness pilot: patch-level dependency security update on the .NET 8 line, on a new topic branch from develop. Follow docs/runbooks/DEPENDENCY_SECURITY_PATCHING.md; plan in progress.json currentTask.plan -> implement -> verify skill -> independent QA (verifier agent, qa-review skill; code changes need a second pass after corrections) -> PR into develop -> merge-pr skill -> record in progress.json. Before that, read back branch protection and GitHub security features with gh (D-15, D-17) and close K-13/K-15/K-16 only if they are on.

OPEN OWNER DECISIONS (ask; do not decide)
- D-15/D-17: the owner enables branch protection with required checks on main and develop, disables squash/rebase merges, and enables Dependabot security updates and secret scanning. All were still off on 2026-11-30.
- D-07 (keep SQL Server, MongoDB, Redis) is still Proposed in docs/modernization/RISK_DECISION_LOG.md; ask only when a task depends on it.

GUARDRAILS
- Gate G0 approved: T1.1 scope only (ROADMAP "First safe task"); no .NET 10, no major bumps, no formatter run, no feature work. Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; report type and location only. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Watch context use. At 300K tokens stop starting new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md).

DONE WHEN
T1.1 meets its acceptance in docs/modernization/ROADMAP.md "First safe task": build, 175 tests, lint, type-check, web build green; dotnet list package --vulnerable (per project in the sandbox) shows no ImageSharp/SignalR advisories; npm audit --omit=dev shows no High; E2E green in CI; lockfile diff reviewed by a second agent. It has an independent QA accept on the PR head, is merged with merge-pr, and progress.json reflects evidence and the next task.
