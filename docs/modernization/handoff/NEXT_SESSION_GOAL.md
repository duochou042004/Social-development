/goal Continue the Social-development modernization as session 8. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only as needed.
2. Run git status / branch / log. Session 7 merged T1.5 (PR 72) and T1.7 (PR 74, ac10b4a); its merge record and handover are on branch chore/record-pr-74-merge-handover. Start on develop; check with gh pr list that this PR is merged; if still open, finish it with the merge-pr skill first (independent QA on its head). Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests in Debug, recorded 232 passed / 12 skipped).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md and HANDOFF.md section 2 (gh, git push, podman-compose only as the first word of a command; gh without pipes or heredocs; verifier cannot run gh or podman). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: build and test in Debug locally; Release evidence comes from CI.

GOAL
1. Ask the owner to decide on NPM-WS-2026-12 (progress.json backlog; ws High advisory GHSA-37g9-w4hg-h9qr in the web production tree) and Dependabot PRs 59-68, which target main: a lockfile-only patch task into develop (same loop as T1.1, docs/runbooks/DEPENDENCY_SECURITY_PATCHING.md), retarget or close the Dependabot PRs, or a documented exception. Do only what they decide. Loop for a patch: plan in progress.json -> implement -> verify skill -> independent QA (verifier agent, qa-review skill; second pass after corrections) -> PR into develop -> merge-pr -> merge record.
2. Then check Gate G1 (docs/modernization/ROADMAP.md) and record the evidence; G1 itself is an owner approval.
3. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record. Never write .claude/ yourself.

OPEN OWNER DECISIONS
- NPM-WS-2026-12 and Dependabot PRs 59-68 (above).
- VERIFY-DEBUG-FALLBACK (progress.json backlog): Debug note in the verify skill.
- D-07 (keep SQL Server, MongoDB, Redis) still Proposed; ask only if a task depends on it.

GUARDRAILS
- Gate G0 approved; Phase 1 tasks only until G1. No product code, no bulk dependency upgrade, no schema change. Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval; do not merge or edit Dependabot PRs unless the owner says so.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
NPM-WS-2026-12 is resolved as the owner decided (patch merged with independent QA and green CI, npm audit --omit=dev 0 High; or exception recorded in docs/modernization/RISK_DECISION_LOG.md), G1 evidence is recorded, and progress.json reflects evidence and the next task.
