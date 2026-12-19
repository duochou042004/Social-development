/goal Continue the Social-development modernization as session 11. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only as needed.
2. Run git status / branch / log. Session 10 did T2.2 (PR 86) and T2.3 (explicit FluentValidation filter), merged as PR 88 (merge commit 88a07f8); its merge record came in its own PR (check with gh pr list that it is merged). Start on develop. Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests in Debug, recorded 242 passed / 12 skipped on net10.0).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (on this device dotnet needs DOTNET_CLI_HOME and XDG_RUNTIME_DIR under $TMPDIR) and HANDOFF.md section 2 (gh and git push only as the first word of a command; gh without pipes, redirects or heredocs; the verifier cannot run gh; the sandbox cannot reach the Docker socket). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI).

GOAL
1. T2.4 (docs/modernization/ROADMAP.md Phase 2, F-19): align the test packages of the test project (tests/MessagingApp.Tests): Microsoft.AspNetCore.Mvc.Testing to 10.0.x matching the API (10.0.16 or the latest 10.0 patch), Microsoft.NET.Test.Sdk to a current version (removes the VSTEST_ARTIFACTS_DIRECTORY notice), xunit runner as needed; EF InMemory is already 10.0.16. Evaluate xunit v3 in writing only (separate later task). Follow docs/runbooks/DEPENDENCY_SECURITY_PATCHING.md; no bulk upgrades. Test counts must stay 242 passed / 12 skipped. On a chore/ or feature/ branch from develop. Verify skill in Debug; Release and E2E evidence from CI. Independent QA (verifier agent, qa-review skill) -> PR into develop -> merge-pr -> merge record.
2. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- None open (docs/modernization/RISK_DECISION_LOG.md up to D-29).

GUARDRAILS
- Gates G0 and G1 approved; Phase 2 tasks only until G2. No feature work, no schema change, one concern per PR (SWASHBUCKLE-10 and xunit v3 are separate). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
T2.4 is merged with merge-pr after an independent QA accept and green CI (Backend, Frontend, E2E), and progress.json reflects evidence and the next step (Gate G2 evidence; the container build and Compose smoke need Docker outside the sandbox, so ask the owner).
