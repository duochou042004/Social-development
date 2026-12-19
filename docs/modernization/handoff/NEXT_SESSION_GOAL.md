/goal Continue the Social-development modernization as session 13. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only as needed.
2. Run git status / branch / log. Session 12 did T3.1 (PR 93, d0562e6) and wrote this handover in PRs 94 and 95 (check with gh pr list that it is merged). Start on develop. Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests in Debug with -m:1 -p:EnableSourceControlManagerQueries=false, recorded 271 passed / 9 skipped on net10.0).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (on this device dotnet needs DOTNET_CLI_HOME and XDG_RUNTIME_DIR under $TMPDIR) and HANDOFF.md section 2 (gh and git push only as the first word of a command; gh without pipes, redirects or heredocs; the verifier cannot run gh; the sandbox cannot reach the Docker socket). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI).

GOAL
1. Record the merges of PRs 94 (T3.1 merge record, 8df1b77), 95 (Docker or Podman runbooks, c76b078), 96 (goal prompt fix, 830cda3) and the Docker sandbox exemption PR in progress.json (skip if already there). Container steps use Docker or Podman, whichever is installed (LOCAL_VERIFICATION.md "Container engine").
2. T3.2 (docs/modernization/ROADMAP.md Phase 3, F-08), user/group routing and distributed presence (DEVELOPMENT_PLAN S4, ADR-0004). Plan first, tests first, smallest change, verify skill in Debug, independent QA, PR into develop, merge-pr, merge record. If the plan would not fit under 250K context, split it and say so in the plan.
3. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- K-17 (media volume or S3) needs an owner choice before the first .NET 10 deployment; not blocking T3.2.

GUARDRAILS
- Gates G0, G1 and G2 approved; Phase 3 tasks only until G3. No feature work, no schema change, one concern per PR (SWASHBUCKLE-10, xunit v3 and Test SDK 18 are separate). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
T3.2 is merged with merge-pr after an independent QA accept and green CI, and progress.json names the next task.
