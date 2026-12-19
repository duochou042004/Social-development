/goal Continue the Social-development modernization as session 10. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only as needed.
2. Run git status / branch / log. Session 9 did T2.1: docs/modernization/NET10_BREAKING_CHANGES.md, merged as PR 84 (merge commit fdf234f); its merge record came in its own PR (check with gh pr list that it is merged). Start on develop. Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests in Debug, recorded 232 passed / 12 skipped).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (on this device dotnet needs DOTNET_CLI_HOME and XDG_RUNTIME_DIR under $TMPDIR) and HANDOFF.md section 2 (gh and git push only as the first word of a command; gh without pipes, redirects or heredocs; the verifier cannot run gh). This device has Docker, not Podman. Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI).

GOAL
1. T2.2 (docs/modernization/ROADMAP.md Phase 2): apply the required edits in docs/modernization/NET10_BREAKING_CHANGES.md section 3 on a feature/ branch from develop: API net10.0 without RollForward, Microsoft.* 10.0.x, EF Core 10 (run dotnet ef migrations add Noop, confirm it is empty, discard it), Serilog 10, Swashbuckle decision recorded (option C1 recommended), Bcl.Cryptography pin, Dockerfile sdk/aspnet:10.0 with USER $APP_UID and a writable App_Data, both CIs on SDK 10 only, README badge. Spike reference: branch chore/t2-1-net10-spike (e9ad6a2; never merge it). Verify skill in Debug; Release, container and E2E evidence from CI. Independent QA (verifier agent, qa-review skill) -> PR into develop -> merge-pr -> merge record.
2. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- None open (docs/modernization/RISK_DECISION_LOG.md up to D-28). Record the Swashbuckle choice as a decision in that log.

GUARDRAILS
- Gates G0 and G1 approved; Phase 2 tasks only until G2. No feature work, no schema change, one concern per PR (T2.3 and T2.4 are separate). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
T2.2 is merged with merge-pr after an independent QA accept and green CI (Backend, Frontend, E2E on .NET 10), and progress.json reflects evidence and the next task (T2.3).
