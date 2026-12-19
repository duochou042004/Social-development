/goal Continue the Social-development modernization as session 14 on a NEW DEVICE (the owner reinstalled Debian). Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Device setup first: docs/runbooks/NEW_DEVICE_SETUP.md (fresh clone of develop; the owner recreates .env, gh login and git identity; confirm toolchain and container engine). Then read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md.
2. Run git status / branch / log. Session 13 did T3.2 (PR 98, 9527d71) and wrote this handover in the PR from chore/record-pr-98-merge (check with gh pr list that it is merged). Start on develop. Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): python3 -I .claude/skills/handover/scripts/check_handover.py, git status matches progress.json, spot re-run dotnet test of tests/MessagingApp.Tests in Debug with -m:1 -p:EnableSourceControlManagerQueries=false (recorded 279 passed / 9 skipped on net10.0). Record new-device sandbox differences in HANDOFF.md section 2.
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (dotnet needs DOTNET_CLI_HOME and XDG_RUNTIME_DIR under $TMPDIR) and HANDOFF.md section 2 (gh and git push only as the first word of a command; gh without pipes, redirects or heredocs; the verifier cannot run gh). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI). Keep mixed CRLF/LF files byte-identical outside the edit.

GOAL
1. T3.2b (docs/modernization/ROADMAP.md, F-08, D-31): Redis presence set with heartbeat TTL and stale cleanup behind IConnectionRegistry (in-memory stays the single-node default), so two API nodes give the same presence and push decision (DEVELOPMENT_PLAN S4, ADR-0004). Includes a Redis service in the CI backend job for a two-node test. Plan first, tests first, smallest change, verify skill in Debug, independent QA, PR into develop, merge-pr, merge record.
2. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- D-31: confirm the T3.2/T3.2b split (agent judgment for testability, recorded in RISK_DECISION_LOG.md).
- K-17 (media volume or S3) needs an owner choice before the first .NET 10 deployment; not blocking T3.2b.

GUARDRAILS
- Gates G0, G1 and G2 approved; Phase 3 tasks only until G3. No feature work, no schema change, one concern per PR (SWASHBUCKLE-10, xunit v3 and Test SDK 18 are separate). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
T3.2b is merged with merge-pr after an independent QA accept and green CI, and progress.json names the next task.
