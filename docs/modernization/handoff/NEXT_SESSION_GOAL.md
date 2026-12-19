/goal Continue the Social-development modernization as session 12. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only as needed.
2. Run git status / branch / log. Session 11 did T2.4 (PR 90, badaa07) and recorded Gate G2 evidence (D-30) in the chore/g2-evidence PR (check with gh pr list that it is merged). Start on develop. Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests in Debug, recorded 242 passed / 12 skipped on net10.0; the VSTEST_ARTIFACTS_DIRECTORY notice is a sandbox effect, see the runbook row).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (on this device dotnet needs DOTNET_CLI_HOME and XDG_RUNTIME_DIR under $TMPDIR) and HANDOFF.md section 2 (gh and git push only as the first word of a command; gh without pipes, redirects or heredocs; the verifier cannot run gh; the sandbox cannot reach the Docker socket). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI).

GOAL
1. Record the merge of the G2 evidence PR (merge-pr evidence in progress.json; skip if absent) and ask the owner to approve Gate G2 (D-30 in docs/modernization/RISK_DECISION_LOG.md). No Phase 3 work before the approval.
2. After approval: T3.1 (docs/modernization/ROADMAP.md Phase 3, F-04), message command boundary. Plan first (tests first, the characterization tests under tests/MessagingApp.Tests (Characterization folder) name F-04), smallest change, verify skill in Debug, independent QA, PR into develop, merge-pr, merge record.
3. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- Gate G2 approval (D-30). K-17 (media volume) needs an owner choice before the first .NET 10 deployment.

GUARDRAILS
- Gates G0 and G1 approved; Phase 3 only after the owner approves G2. No feature work, no schema change, one concern per PR (SWASHBUCKLE-10, xunit v3 and Test SDK 18 are separate). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
The owner has answered the G2 request (approval recorded in RISK_DECISION_LOG and progress.json); if approved, T3.1 is merged with merge-pr after an independent QA accept and green CI, and progress.json names the next task.
